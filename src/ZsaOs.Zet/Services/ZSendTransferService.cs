using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ZsaOs.Zet.Services;

public sealed record SendResult(
    bool Ok,
    string Code,
    string ShareUrl,
    string FileName,
    long SizeBytes,
    bool Encrypted,
    int TtlMinutes,
    string ExpiresAtUtc,
    int FileCount,
    string? Error);

public sealed record RemoteFileInfo(
    bool Ok,
    string Code,
    string FileName,
    string ContentType,
    long SizeBytes,
    bool Encrypted,
    bool IsPro,
    string SenderStation,
    string ExpiresAtUtc,
    string? Error);

public sealed record TransferProgressEvent(
    string Phase, // "prepare" | "upload" | "download"
    long BytesTransferred,
    long TotalBytes,
    double Percent,
    double SpeedBytesPerSec,
    bool IsThrottled,
    string StatusText);

public sealed record DownloadResult(
    bool Ok,
    bool RequiresDecryption,
    string? PendingId,
    string FileName,
    string SavedPath,
    long SizeBytes,
    string? Error);

internal sealed record PendingEncryptedDownload(string FileName, string DestinationFolder, byte[] EncryptedBytes);

public sealed class ZSendTransferService : IDisposable
{
    public const long MaxFreeBytes = 10L * 1024 * 1024; // 10 MB
    public const long MaxProBytes = 24L * 1024 * 1024;  // 24 MB (Cloudflare KV relay)
    public const double FreeThrottleBytesPerSec = 150.0 * 1024.0; // 150 KB/s

    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, PendingEncryptedDownload> _pendingEncrypted = new();

    public ZSendTransferService()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ZET/9.4.1 (ZSA OS)");
    }

    private sealed class UploadContent : HttpContent
    {
        private readonly byte[] _body;
        private readonly long _fileSize;
        private readonly bool _limited;
        private readonly Action<TransferProgressEvent> _progress;
        private readonly CancellationToken _token;

        public UploadContent(byte[] body, long fileSize, bool limited, Action<TransferProgressEvent> progress, CancellationToken token)
        {
            _body = body;
            _fileSize = fileSize;
            _limited = limited;
            _progress = progress;
            _token = token;
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override bool TryComputeLength(out long length) { length = _body.Length; return true; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, _token);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token)
        {
            var clock = Stopwatch.StartNew();
            long lastReport = -200;
            for (var offset = 0; offset < _body.Length;)
            {
                var chunk = _body.AsMemory(offset, Math.Min(32 * 1024, _body.Length - offset));
                var fileBytes = (long)(offset + chunk.Length) * _fileSize / _body.Length;
                if (_limited)
                {
                    var wait = TimeSpan.FromSeconds(fileBytes / FreeThrottleBytesPerSec) - clock.Elapsed;
                    if (wait > TimeSpan.Zero) await Task.Delay(wait, token).ConfigureAwait(false);
                }
                await stream.WriteAsync(chunk, token).ConfigureAwait(false);
                offset += chunk.Length;
                if (offset == _body.Length || clock.ElapsedMilliseconds - lastReport >= 120)
                {
                    lastReport = clock.ElapsedMilliseconds;
                    _progress(new("upload", fileBytes, _fileSize, offset * 99.0 / _body.Length,
                        fileBytes / Math.Max(0.001, clock.Elapsed.TotalSeconds), _limited, "Wysyłanie pliku…"));
                }
            }
        }
    }

    public async Task<SendResult> SendFilesAsync(
        IReadOnlyList<string> filePaths,
        SubscriptionStatusSnapshot sub,
        string? encryptionPassword,
        Action<TransferProgressEvent> onProgress,
        CancellationToken ct)
    {
        if (filePaths.Count == 0)
        {
            return new SendResult(false, "", "", "", 0, false, 0, "", 0, "Nie wybrano żadnych plików do wysłania.");
        }

        var existingFiles = filePaths.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (existingFiles.Count == 0)
        {
            return new SendResult(false, "", "", "", 0, false, 0, "", 0, "Wybrane pliki nie istnieją na dysku.");
        }

        if (!sub.HasPro && existingFiles.Count > 1)
        {
            return new SendResult(
                false, "", "", "", 0, false, 0, "", existingFiles.Count,
                "W wersji darmowej możesz wysłać tylko 1 plik naraz. Odblokuj ZET PRO lub ZSA ULTRA All-in-One!");
        }

        var useEncryption = sub.HasPro && !string.IsNullOrWhiteSpace(encryptionPassword);
        byte[] payloadBytes;
        string finalFileName;
        string contentType;

        if (existingFiles.Count > 1)
        {
            onProgress(new TransferProgressEvent("prepare", 0, 100, 15, 0, false, $"Pakowanie {existingFiles.Count} plików do archiwum ZIP..."));
            (payloadBytes, finalFileName) = await Task.Run(() => CreateZipBundle(existingFiles), ct).ConfigureAwait(false);
            contentType = "application/zip";
        }
        else
        {
            var singlePath = existingFiles[0];
            finalFileName = Path.GetFileName(singlePath);
            contentType = GuessContentType(finalFileName);
            onProgress(new TransferProgressEvent("prepare", 0, 100, 20, 0, false, $"Odczyt pliku {finalFileName}..."));
            if (new FileInfo(singlePath).Length > (sub.HasPro ? MaxProBytes : MaxFreeBytes))
                return new SendResult(false, "", "", Path.GetFileName(singlePath), 0, false, 0, "", 1, "Plik przekracza limit rozmiaru transferu.");
            payloadBytes = await File.ReadAllBytesAsync(singlePath, ct).ConfigureAwait(false);
        }

        if (useEncryption)
        {
            onProgress(new TransferProgressEvent("prepare", 0, 100, 40, 0, false, "Szyfrowanie AES-256 (PBKDF2 + AES-GCM)..."));
            payloadBytes = await Task.Run(() => ZSendCryptoService.Encrypt(payloadBytes, encryptionPassword!), ct).ConfigureAwait(false);
            contentType = "application/octet-stream";
        }

        var maxAllowed = sub.HasPro ? MaxProBytes : MaxFreeBytes;
        if (payloadBytes.Length > maxAllowed)
        {
            var limitMb = maxAllowed / (1024 * 1024);
            var hint = sub.HasPro
                ? "Użyj trybu LAN Turbo Direct, aby przesyłać pliki bez limitu rozmiaru w sieci lokalnej!"
                : "Odblokuj PRO / ZSA ULTRA (limit 24 MB w chmurze + brak limitu w LAN Turbo)!";
            return new SendResult(
                false, "", "", finalFileName, payloadBytes.Length, useEncryption, 0, "", existingFiles.Count,
                $"Plik przekracza limit serwera chmurowego ({limitMb} MB). {hint}");
        }

        var ttlMinutes = sub.HasPro ? 1440 : 10; // 24h PRO/ULTRA vs 10 min Free
        var requestBody = new
        {
            fileName = finalFileName,
            contentType,
            dataBase64 = Convert.ToBase64String(payloadBytes),
            sizeBytes = payloadBytes.Length,
            isPro = sub.HasPro,
            encrypted = useEncryption,
            ttlMinutes,
            senderStation = sub.StationName
        };

        var endpoint = $"{sub.ServerUrl.TrimEnd('/')}/api/zsend/create";
        using var content = new UploadContent(JsonSerializer.SerializeToUtf8Bytes(requestBody), payloadBytes.Length,
            !sub.HasPro, onProgress, ct);
        using var response = await _http.PostAsync(endpoint, content, ct).ConfigureAwait(false);
        var responseText = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var errMsg = ExtractServerError(responseText) ?? $"Błąd serwera ({(int)response.StatusCode}).";
            return new SendResult(false, "", "", finalFileName, payloadBytes.Length, useEncryption, ttlMinutes, "", existingFiles.Count, errMsg);
        }

        using var doc = JsonDocument.Parse(responseText);
        var root = doc.RootElement;
        var code = root.TryGetProperty("code", out var cProp) ? cProp.GetString() ?? "" : "";
        var shareUrl = root.TryGetProperty("shareUrl", out var uProp) && !string.IsNullOrWhiteSpace(uProp.GetString())
            ? uProp.GetString()!
            : $"{sub.ServerUrl.TrimEnd('/')}/send?code={code}";
        var expiresAtUtc = root.TryGetProperty("expiresAtUtc", out var eProp) && !string.IsNullOrWhiteSpace(eProp.GetString())
            ? eProp.GetString()!
            : DateTimeOffset.UtcNow.AddMinutes(ttlMinutes).ToString("O");

        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            return new SendResult(false, "", "", finalFileName, payloadBytes.Length, useEncryption, ttlMinutes, "", existingFiles.Count, "Serwer nie zwrócił 6-cyfrowego kodu.");
        }

        onProgress(new TransferProgressEvent("upload", payloadBytes.Length, payloadBytes.Length, 100, 0, !sub.HasPro, "Wysłano pomyślnie!"));

        return new SendResult(
            Ok: true,
            Code: code,
            ShareUrl: shareUrl,
            FileName: finalFileName,
            SizeBytes: payloadBytes.Length,
            Encrypted: useEncryption,
            TtlMinutes: ttlMinutes,
            ExpiresAtUtc: expiresAtUtc,
            FileCount: existingFiles.Count,
            Error: null);
    }

    public async Task<(string FilePath, string DisplayName, bool IsTempFile)> PrepareLanTurboPayloadAsync(
        IReadOnlyList<string> filePaths,
        string? encryptionPassword,
        CancellationToken ct)
    {
        var existingFiles = filePaths.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (existingFiles.Count == 0)
        {
            throw new FileNotFoundException("Nie wybrano żadnych plików do udostępnienia w LAN Turbo.");
        }

        var useEncryption = !string.IsNullOrWhiteSpace(encryptionPassword);

        if (existingFiles.Count == 1 && !useEncryption)
        {
            return (existingFiles[0], Path.GetFileName(existingFiles[0]), false);
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "ZET_LAN");
        Directory.CreateDirectory(tempDir);

        string displayName;
        byte[] data;

        if (existingFiles.Count > 1)
        {
            (data, displayName) = await Task.Run(() => CreateZipBundle(existingFiles), ct).ConfigureAwait(false);
        }
        else
        {
            displayName = Path.GetFileName(existingFiles[0]);
            data = await File.ReadAllBytesAsync(existingFiles[0], ct).ConfigureAwait(false);
        }

        if (useEncryption)
        {
            data = await Task.Run(() => ZSendCryptoService.Encrypt(data, encryptionPassword!), ct).ConfigureAwait(false);
        }

        var tempPath = Path.Combine(tempDir, $"{Guid.NewGuid():N}_{SanitizeFileName(displayName)}");
        await File.WriteAllBytesAsync(tempPath, data, ct).ConfigureAwait(false);
        return (tempPath, displayName, true);
    }

    public async Task<RemoteFileInfo> FetchInfoAsync(string serverUrl, string rawCode, CancellationToken ct)
    {
        var code = new string((rawCode ?? string.Empty).Where(char.IsDigit).ToArray());
        if (code.Length != 6)
        {
            return new RemoteFileInfo(false, code, "", "", 0, false, false, "", "", "Kod musi składać się dokładnie z 6 cyfr.");
        }

        var endpoint = $"{serverUrl.TrimEnd('/')}/api/zsend/info?code={Uri.EscapeDataString(code)}";
        using var response = await _http.GetAsync(endpoint, ct).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var err = ExtractServerError(text) ?? "Nie znaleziono transferu lub kod już wygasł.";
            return new RemoteFileInfo(false, code, "", "", 0, false, false, "", "", err);
        }

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        var fileName = root.TryGetProperty("fileName", out var fn) ? fn.GetString() ?? $"plik_{code}.bin" : $"plik_{code}.bin";
        var contentType = root.TryGetProperty("contentType", out var ctProp) ? ctProp.GetString() ?? "application/octet-stream" : "application/octet-stream";
        var sizeBytes = root.TryGetProperty("sizeBytes", out var sz) && sz.TryGetInt64(out var parsedSz) ? parsedSz : 0;
        var encrypted = root.TryGetProperty("encrypted", out var enc) && enc.ValueKind == JsonValueKind.True;
        var isPro = root.TryGetProperty("isPro", out var pro) && pro.ValueKind == JsonValueKind.True;
        var station = root.TryGetProperty("senderStation", out var st) ? st.GetString() ?? "Nieznane stanowisko" : "Nieznane stanowisko";
        var expires = root.TryGetProperty("expiresAtUtc", out var exp) ? exp.GetString() ?? "" : "";

        return new RemoteFileInfo(true, code, fileName, contentType, sizeBytes, encrypted, isPro, station, expires, null);
    }

    public async Task<DownloadResult> DownloadAsync(
        string serverUrl,
        RemoteFileInfo info,
        string destinationFolder,
        bool isPro,
        Action<TransferProgressEvent> onProgress,
        CancellationToken ct)
    {
        Directory.CreateDirectory(destinationFolder);

        var endpoint = $"{serverUrl.TrimEnd('/')}/api/zsend/download?code={Uri.EscapeDataString(info.Code)}";
        using var response = await _http.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var errText = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var err = ExtractServerError(errText) ?? $"Błąd pobierania ({(int)response.StatusCode}).";
            return new DownloadResult(false, false, null, info.FileName, "", 0, err);
        }

        var totalBytes = response.Content.Headers.ContentLength ?? info.SizeBytes;
        await using var netStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var memoryBuffer = new MemoryStream();

        var buffer = new byte[16 * 1024]; // 16 KB chunks for smooth 150 KB/s pacing
        long downloaded = 0;
        var sw = Stopwatch.StartNew();
        var lastEmitMs = -1000L;

        while (true)
        {
            var read = await netStream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            memoryBuffer.Write(buffer, 0, read);
            downloaded += read;

            // Real chunked 150 KB/s rate-limiter on Free tier
            if (!isPro)
            {
                var expectedMs = (downloaded / FreeThrottleBytesPerSec) * 1000.0;
                var delayMs = (int)(expectedMs - sw.ElapsedMilliseconds);
                if (delayMs > 0)
                {
                    await Task.Delay(delayMs, ct).ConfigureAwait(false);
                }
            }

            if (sw.ElapsedMilliseconds - lastEmitMs >= 120 || (totalBytes > 0 && downloaded >= totalBytes))
            {
                lastEmitMs = sw.ElapsedMilliseconds;
                var elapsedSec = Math.Max(0.05, sw.Elapsed.TotalSeconds);
                var speed = downloaded / elapsedSec;
                if (!isPro && speed > FreeThrottleBytesPerSec)
                {
                    speed = FreeThrottleBytesPerSec;
                }
                var pct = totalBytes > 0 ? Math.Min(100.0, (downloaded * 100.0) / totalBytes) : 50.0;
                var status = isPro
                    ? "Pobieranie z pełną prędkością (PRO / ULTRA)..."
                    : "Pobieranie (150 KB/s — limit Free)...";

                onProgress(new TransferProgressEvent("download", downloaded, totalBytes, pct, speed, !isPro, status));
            }
        }

        var bytes = memoryBuffer.ToArray();

        if (info.Encrypted)
        {
            var pendingId = Guid.NewGuid().ToString("N")[..12];
            _pendingEncrypted[pendingId] = new PendingEncryptedDownload(info.FileName, destinationFolder, bytes);
            onProgress(new TransferProgressEvent("download", bytes.Length, bytes.Length, 100, 0, !isPro, "Pobrano zaszyfrowany plik — wprowadź hasło AES-256."));
            return new DownloadResult(true, true, pendingId, info.FileName, "", bytes.Length, null);
        }

        var finalPath = GetUniqueTargetPath(destinationFolder, SanitizeFileName(info.FileName));
        await File.WriteAllBytesAsync(finalPath, bytes, ct).ConfigureAwait(false);

        onProgress(new TransferProgressEvent("download", bytes.Length, bytes.Length, 100, 0, !isPro, "Pobieranie zakończone!"));
        return new DownloadResult(true, false, null, Path.GetFileName(finalPath), finalPath, bytes.Length, null);
    }

    public async Task<DownloadResult> DecryptAndSavePendingAsync(string pendingId, string password, CancellationToken ct)
    {
        if (!_pendingEncrypted.TryGetValue(pendingId, out var pending))
        {
            return new DownloadResult(false, false, null, "", "", 0, "Sesja odszyfrowywania wygasła. Pobierz plik ponownie.");
        }

        byte[] decrypted;
        try
        {
            decrypted = await Task.Run(() => ZSendCryptoService.Decrypt(pending.EncryptedBytes, password), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return new DownloadResult(false, true, pendingId, pending.FileName, "", pending.EncryptedBytes.Length, ex.Message);
        }

        _pendingEncrypted.TryRemove(pendingId, out _);
        Directory.CreateDirectory(pending.DestinationFolder);
        var finalPath = GetUniqueTargetPath(pending.DestinationFolder, SanitizeFileName(pending.FileName));
        await File.WriteAllBytesAsync(finalPath, decrypted, ct).ConfigureAwait(false);

        return new DownloadResult(true, false, null, Path.GetFileName(finalPath), finalPath, decrypted.Length, null);
    }

    private static (byte[] ZipBytes, string FileName) CreateZipBundle(IReadOnlyList<string> filePaths)
    {
        using var ms = new MemoryStream();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var path in filePaths)
            {
                var baseName = Path.GetFileName(path);
                var entryName = baseName;
                var counter = 1;
                while (!usedNames.Add(entryName))
                {
                    var stem = Path.GetFileNameWithoutExtension(baseName);
                    var ext = Path.GetExtension(baseName);
                    entryName = $"{stem}_{counter++}{ext}";
                }

                var entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
                using var entryStream = entry.Open();
                using var fileStream = File.OpenRead(path);
                fileStream.CopyTo(entryStream);
            }
        }

        var zipName = $"ZSend_Paczka_{filePaths.Count}_plikow_{DateTime.Now:HHmmss}.zip";
        return (ms.ToArray(), zipName);
    }

    private static string GetUniqueTargetPath(string folder, string fileName)
    {
        var candidate = Path.Combine(folder, fileName);
        if (!File.Exists(candidate))
        {
            return candidate;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (var i = 1; i < 1000; i++)
        {
            var next = Path.Combine(folder, $"{stem} ({i}){ext}");
            if (!File.Exists(next))
            {
                return next;
            }
        }

        return Path.Combine(folder, $"{stem}_{Guid.NewGuid():N}{ext}");
    }

    private static string SanitizeFileName(string name)
    {
        var clean = Path.GetFileName(name);
        if (string.IsNullOrWhiteSpace(clean))
        {
            return "plik_zsend.bin";
        }
        foreach (var ch in Path.GetInvalidFileNameChars())
        {
            clean = clean.Replace(ch, '_');
        }
        return clean;
    }

    private static string GuessContentType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".zip" => "application/zip",
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".txt" or ".cs" or ".js" or ".html" or ".css" or ".json" or ".py" => "text/plain; charset=utf-8",
            ".mp4" => "video/mp4",
            ".mp3" => "audio/mpeg",
            _ => "application/octet-stream"
        };
    }

    private static string? ExtractServerError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
            {
                return err.GetString();
            }
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
            {
                return msg.GetString();
            }
        }
        catch
        {
            // Ignore
        }
        return null;
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
