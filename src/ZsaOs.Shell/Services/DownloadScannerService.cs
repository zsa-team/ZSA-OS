using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record FileScanResult(
    string FilePath,
    string FileName,
    bool IsThreat,
    bool IsTorrentRelated,
    bool WasQuarantined,
    string Engine,
    string Reason,
    QuarantineEntry? Entry,
    int SecurityBypassAttempts,
    bool RequiresSecurityContract);

/// <summary>
/// ZSA Download Scanner &amp; Quarantine Service (ZSA OS 9.2.0).
/// Watches %USERPROFILE%\Downloads and scans files on-demand via 3 layers:
/// 1) Local torrent / crack / keygen / risky-installer rules (pure torrent exempt only on ULTRA),
/// 2) Windows Defender CLI (MpCmdRun.exe -Scan -ScanType 3 -DisableRemediation, 100% free),
/// 3) Optional VirusTotal API v3 hash lookup when Settings.VirusTotalApiKey is configured.
/// NEVER silently deletes user files — only safely moves threats to %LOCALAPPDATA%\ZSA_OS\quarantine\*.quarantine.
/// </summary>
public sealed class DownloadScannerService : IDisposable
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static readonly string[] IgnoredTempExtensions =
    {
        ".crdownload", ".part", ".tmp", ".download", ".opdownload", ".partial", ".quarantine"
    };

    private static readonly string[] TorrentFileKeywords =
    {
        "utorrent", "bittorrent", "qbittorrent", "transmission", "deluge",
        "mediaget", "zona", "frostwire", "tixati", "vuze", "webtorrent", "bitcomet"
    };

    private static readonly string[] RiskyMalwareNameKeywords =
    {
        "keygen", "crack", "kmspico", "activator", "hacktool", "cheatengine",
        "aimbot", "wallhack", "stealer", "trojan", "ransomware", "eicar", "keylogger", "rat_stub"
    };

    private readonly EconomyService _economy;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pendingDebounces = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Status, string Label)> _scanStatusCache = new(StringComparer.OrdinalIgnoreCase);

    private FileSystemWatcher? _watcher;
    private bool _disposed;

    public event Action<FileScanResult>? ThreatDetected;

    public string DownloadsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads");

    public string QuarantineDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        "quarantine");

    public DownloadScannerService(EconomyService economy)
    {
        _economy = economy;
        Directory.CreateDirectory(QuarantineDirectory);
    }

    public void Start()
    {
        if (_disposed) return;

        try
        {
            Directory.CreateDirectory(QuarantineDirectory);
            if (!Directory.Exists(DownloadsDirectory))
            {
                ZsaLogger.LogWarn("DownloadScanner", $"Folder Pobrane nie istnieje: {DownloadsDirectory}");
                return;
            }

            _watcher?.Dispose();
            _watcher = new FileSystemWatcher(DownloadsDirectory)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnFileEvent;
            _watcher.Renamed += OnFileEvent;
            _watcher.Changed += OnFileEvent;

            ZsaLogger.LogInfo("DownloadScanner", $"Skaner Pobranych ZSA OS 9.2.0 monitoruje: {DownloadsDirectory} (kwarantanna: {QuarantineDirectory}).");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", "Nie udało się uruchomić obserwatora folderu Pobrane.", ex);
        }
    }

    public void Stop()
    {
        if (_watcher is not null)
        {
            try
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
            }
            catch { }
            _watcher = null;
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (_disposed || string.IsNullOrWhiteSpace(e.FullPath)) return;

        var ext = Path.GetExtension(e.FullPath);
        if (IgnoredTempExtensions.Any(x => string.Equals(x, ext, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var path = e.FullPath;
        var cts = new CancellationTokenSource();
        if (_pendingDebounces.TryGetValue(path, out var previous))
        {
            try { previous.Cancel(); previous.Dispose(); } catch { }
        }
        _pendingDebounces[path] = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1200, cts.Token).ConfigureAwait(false);
                if (_disposed || cts.IsCancellationRequested || !File.Exists(path)) return;

                var result = await ScanFileAsync(path, cts.Token).ConfigureAwait(false);
                if (result.IsThreat)
                {
                    DispatchThreat(result);
                }
            }
            catch (OperationCanceledException)
            {
                // Superseded by newer file event
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("DownloadScanner", $"Błąd skanowania w tle dla '{path}'.", ex);
            }
            finally
            {
                if (_pendingDebounces.TryGetValue(path, out var current) && ReferenceEquals(current, cts))
                {
                    _pendingDebounces.TryRemove(path, out _);
                }
                cts.Dispose();
            }
        });
    }

    public (string Status, string Label) GetQuickFileStatus(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return ("clean", "Bezpieczny");

        if (_scanStatusCache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var fileName = Path.GetFileName(path);
        var ext = Path.GetExtension(path);
        var snapshot = _economy.GetSnapshot();

        if (string.Equals(ext, ".quarantine", StringComparison.OrdinalIgnoreCase))
        {
            return ("quarantined", "Kwarantanna ZSA");
        }

        if (IsMalwareOrCrackName(fileName))
        {
            return ("threat", "Podejrzany (Heurystyka ZSA)");
        }

        if (!snapshot.IsMaxOrUltra && IsTorrentFilename(fileName, ext))
        {
            return ("warning", "Torrent (Zablokowany poza MAX/ULTRA)");
        }

        if (!snapshot.IsMaxOrUltra && IsBypassToolFilename(fileName, snapshot.Settings.BlockedBypassKeywords))
        {
            return ("threat", "Narzędzie obejścia (Zablokowane poza MAX/ULTRA)");
        }

        return ("clean", "OK");
    }

    public async Task<FileScanResult> ScanFileAsync(string path, CancellationToken ct = default)
    {
        var fileName = Path.GetFileName(path);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new FileScanResult(path, fileName, false, false, false, "ZSA Scanner", "Plik nie istnieje.", null, 0, false);
        }

        var snapshot = _economy.GetSnapshot();
        var ext = Path.GetExtension(path);

        bool isThreat = false;
        bool isTorrentRelated = false;
        string engine = "ZSA Defender";
        string reason = "Plik czysty";

        // Layer 1: Local heuristics (cracks/keygens/malware names ALWAYS flagged; torrents & bypass exempt only on MAX/ULTRA)
        if (IsMalwareOrCrackName(fileName))
        {
            isThreat = true;
            engine = "ZSA Heurystyka";
            reason = $"Wykryto zakazany plik typu crack/keygen/cheat: {fileName}";
        }
        else if (IsTorrentFilename(fileName, ext))
        {
            isTorrentRelated = true;
            if (!snapshot.IsMaxOrUltra)
            {
                isThreat = true;
                engine = "ZSA Guardian Torrent";
                reason = $"Plik lub instalator Torrent zablokowany poza ZSA MAX / ULTRA: {fileName}";
            }
        }
        else if (!snapshot.IsMaxOrUltra && IsBypassToolFilename(fileName, snapshot.Settings.BlockedBypassKeywords))
        {
            isThreat = true;
            engine = "ZSA Guardian Anti-Bypass";
            reason = $"Wykryto instalator narzędzia obejścia/deinstalatora zablokowany poza ZSA MAX / ULTRA: {fileName}";
        }

        // Layer 2: Windows Defender CLI (free, no API key — always runs even on ULTRA for real viruses!)
        if (!isThreat && !ct.IsCancellationRequested)
        {
            var defenderThreat = await ScanWithWindowsDefenderAsync(path, ct).ConfigureAwait(false);
            if (defenderThreat is not null)
            {
                isThreat = true;
                isTorrentRelated = false;
                engine = "Windows Defender CLI";
                reason = defenderThreat;
            }
        }

        // Layer 3: Optional VirusTotal API v3 hash lookup (when user configures VirusTotalApiKey)
        if (!isThreat && !ct.IsCancellationRequested && !string.IsNullOrWhiteSpace(snapshot.Settings.VirusTotalApiKey))
        {
            var vtThreat = await ScanWithVirusTotalAsync(path, snapshot.Settings.VirusTotalApiKey, ct).ConfigureAwait(false);
            if (vtThreat is not null)
            {
                isThreat = true;
                isTorrentRelated = false;
                engine = "VirusTotal API v3";
                reason = vtThreat;
            }
        }

        if (!isThreat)
        {
            _scanStatusCache[path] = ("clean", "Czysty (Defender OK)");
            return new FileScanResult(path, fileName, false, isTorrentRelated, false, engine, reason, null, snapshot.SecurityBypassAttempts, false);
        }

        _scanStatusCache[path] = ("threat", $"Zagrożenie ({engine})");

        QuarantineEntry? entry = null;
        bool wasQuarantined = false;

        if (snapshot.Settings.AutoQuarantineLabMode)
        {
            entry = await MoveToSafeQuarantineAsync(path, fileName, engine, reason, ct).ConfigureAwait(false);
            if (entry is not null)
            {
                wasQuarantined = true;
                _scanStatusCache[path] = ("quarantined", "Kwarantanna ZSA");
            }
        }

        int attempts = _economy.RecordSecurityBypassAttempt();
        bool requiresSecurityContract = attempts >= 2;

        ZsaLogger.LogWarn("DownloadScanner", $"ZAGROŻENIE: '{fileName}' | engine={engine} | quarantined={wasQuarantined} | bypassAttempts={attempts}");

        return new FileScanResult(
            FilePath: path,
            FileName: fileName,
            IsThreat: true,
            IsTorrentRelated: isTorrentRelated,
            WasQuarantined: wasQuarantined,
            Engine: engine,
            Reason: reason,
            Entry: entry,
            SecurityBypassAttempts: attempts,
            RequiresSecurityContract: requiresSecurityContract);
    }

    private async Task<QuarantineEntry?> MoveToSafeQuarantineAsync(
        string sourcePath,
        string fileName,
        string engine,
        string reason,
        CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(QuarantineDirectory);
            long sizeBytes = 0;
            try { sizeBytes = new FileInfo(sourcePath).Length; } catch { }

            string safeName = string.Concat(fileName.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            string destName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{safeName}.quarantine";
            string destPath = Path.Combine(QuarantineDirectory, destName);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (ct.IsCancellationRequested || !File.Exists(sourcePath)) return null;
                try
                {
                    File.Move(sourcePath, destPath, overwrite: true);
                    break;
                }
                catch (IOException) when (attempt < 2)
                {
                    await Task.Delay(350, ct).ConfigureAwait(false);
                }
            }

            if (!File.Exists(destPath)) return null;

            return _economy.AddQuarantineEntry(new QuarantineEntry
            {
                OriginalFileName = fileName,
                OriginalPath = sourcePath,
                QuarantinePath = destPath,
                Reason = reason,
                Engine = engine,
                QuarantinedAt = DateTimeOffset.Now,
                SizeBytes = sizeBytes
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", $"Nie udało się przenieść pliku '{sourcePath}' do kwarantanny ZSA.", ex);
            return null;
        }
    }

    private static bool IsTorrentFilename(string fileName, string ext)
    {
        if (string.Equals(ext, ".torrent", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var kw in TorrentFileKeywords)
        {
            if (fileName.Contains(kw, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsMalwareOrCrackName(string fileName)
    {
        foreach (var kw in RiskyMalwareNameKeywords)
        {
            if (fileName.Contains(kw, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsBypassToolFilename(string fileName, List<string>? blockedBypassKeywords)
    {
        if (string.IsNullOrWhiteSpace(fileName) || blockedBypassKeywords is null || blockedBypassKeywords.Count == 0)
        {
            return false;
        }

        foreach (var kw in blockedBypassKeywords)
        {
            if (!string.IsNullOrWhiteSpace(kw) &&
                fileName.Contains(kw.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static async Task<string?> ScanWithWindowsDefenderAsync(string filePath, CancellationToken ct)
    {
        try
        {
            string mpCmdRun = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Windows Defender",
                "MpCmdRun.exe");

            if (!File.Exists(mpCmdRun))
            {
                return null;
            }

            var psi = new ProcessStartInfo
            {
                FileName = mpCmdRun,
                Arguments = $"-Scan -ScanType 3 -File \"{filePath}\" -DisableRemediation",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc is null) return null;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            var outputTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            string stdout = await outputTask.ConfigureAwait(false);

            // Exit code 2 = Windows Defender confirmed threat detected!
            if (proc.ExitCode == 2)
            {
                var summaryLine = stdout
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .FirstOrDefault(l => l.Contains("Threat", StringComparison.OrdinalIgnoreCase) ||
                                         l.Contains("found", StringComparison.OrdinalIgnoreCase))
                    ?? "Windows Defender wykrył zagrożenie w pliku.";
                return summaryLine;
            }
        }
        catch (OperationCanceledException)
        {
            // Defender scan timed out — do not stall user
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", "Windows Defender CLI niedostępny lub zwrócił błąd.", ex);
        }

        return null;
    }

    private static async Task<string?> ScanWithVirusTotalAsync(string filePath, string apiKey, CancellationToken ct)
    {
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists || info.Length == 0 || info.Length > 100 * 1024 * 1024)
            {
                return null;
            }

            string sha256;
            await using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var hashBytes = await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false);
                sha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://www.virustotal.com/api/v3/files/{sha256}");
            req.Headers.Add("x-apikey", apiKey.Trim());

            using var res = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return null;

            var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("attributes", out var attrs) &&
                attrs.TryGetProperty("last_analysis_stats", out var stats))
            {
                int malicious = stats.TryGetProperty("malicious", out var mProp) && mProp.TryGetInt32(out var m) ? m : 0;
                int suspicious = stats.TryGetProperty("suspicious", out var sProp) && sProp.TryGetInt32(out var s) ? s : 0;
                if (malicious >= 1 || suspicious >= 3)
                {
                    return $"VirusTotal wykrył zagrożenie: {malicious} silników złośliwych, {suspicious} podejrzanych.";
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", "Zapytanie VirusTotal API v3 nie powiodło się.", ex);
        }

        return null;
    }

    public (bool Success, string Message) PurgeQuarantineEntry(string id)
    {
        var snapshot = _economy.GetSnapshot();
        var entry = snapshot.QuarantineLog.FirstOrDefault(q => string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return (false, "Nie znaleziono wpisu w Kwarantannie ZSA.");
        }

        TryDeleteQuarantineFileOnly(entry.QuarantinePath);
        _economy.RemoveQuarantineEntry(entry.Id);
        return (true, $"Usunięto plik „{entry.OriginalFileName}” z Kwarantanny ZSA.");
    }

    public (bool Success, string Message) PurgeAllQuarantine()
    {
        var snapshot = _economy.GetSnapshot();
        foreach (var entry in snapshot.QuarantineLog)
        {
            TryDeleteQuarantineFileOnly(entry.QuarantinePath);
        }

        try
        {
            if (Directory.Exists(QuarantineDirectory))
            {
                foreach (var file in Directory.GetFiles(QuarantineDirectory, "*.quarantine"))
                {
                    TryDeleteQuarantineFileOnly(file);
                }
            }
        }
        catch { }

        _economy.ClearQuarantine();
        return (true, "Wyczyszczono wszystkie pliki z Kwarantanny ZSA.");
    }

    public (bool Success, string Message) RestoreQuarantineEntry(string id)
    {
        var snapshot = _economy.GetSnapshot();
        var entry = snapshot.QuarantineLog.FirstOrDefault(q => string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return (false, "Nie znaleziono pliku w Kwarantannie ZSA.");
        }

        try
        {
            if (!IsStrictlyInsideQuarantineDir(entry.QuarantinePath) || !File.Exists(entry.QuarantinePath))
            {
                _economy.RemoveQuarantineEntry(entry.Id);
                return (false, "Plik kwarantanny nie istnieje już na dysku — wpis usunięto.");
            }

            string targetPath = !string.IsNullOrWhiteSpace(entry.OriginalPath)
                ? entry.OriginalPath
                : Path.Combine(DownloadsDirectory, entry.OriginalFileName);

            var targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            if (File.Exists(targetPath))
            {
                var stem = Path.GetFileNameWithoutExtension(targetPath);
                var ext = Path.GetExtension(targetPath);
                targetPath = Path.Combine(targetDir ?? DownloadsDirectory, $"{stem}_przywrócony_{DateTime.Now:HHmmss}{ext}");
            }

            File.Move(entry.QuarantinePath, targetPath);
            _scanStatusCache[targetPath] = ("clean", "Przywrócony przez użytkownika");
            _economy.RemoveQuarantineEntry(entry.Id);
            return (true, $"Przywrócono plik „{entry.OriginalFileName}”.");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", $"Nie udało się przywrócić pliku '{entry.OriginalFileName}'.", ex);
            return (false, $"Nie udało się przywrócić pliku: {ex.Message}");
        }
    }

    private void TryDeleteQuarantineFileOnly(string? quarantinePath)
    {
        if (string.IsNullOrWhiteSpace(quarantinePath)) return;
        try
        {
            if (IsStrictlyInsideQuarantineDir(quarantinePath) && File.Exists(quarantinePath))
            {
                File.Delete(quarantinePath);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DownloadScanner", $"Nie udało się usunąć pliku kwarantanny '{quarantinePath}'.", ex);
        }
    }

    private bool IsStrictlyInsideQuarantineDir(string path)
    {
        try
        {
            var fullQuarantineDir = Path.GetFullPath(QuarantineDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullTarget = Path.GetFullPath(path);
            return fullTarget.StartsWith(fullQuarantineDir, StringComparison.OrdinalIgnoreCase) &&
                   fullTarget.EndsWith(".quarantine", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private void DispatchThreat(FileScanResult result)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;

        dispatcher.BeginInvoke(() =>
        {
            if (!_disposed)
            {
                ThreatDetected?.Invoke(result);
            }
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        foreach (var kv in _pendingDebounces)
        {
            try { kv.Value.Cancel(); kv.Value.Dispose(); } catch { }
        }
        _pendingDebounces.Clear();
    }
}
