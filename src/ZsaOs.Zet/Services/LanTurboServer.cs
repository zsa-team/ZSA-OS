using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace ZsaOs.Zet.Services;

public sealed record LanTurboStatus(
    bool IsRunning,
    string Url,
    string DirectDownloadUrl,
    string LanIp,
    int Port,
    string FileName,
    long SizeBytes,
    bool IsEncrypted,
    int DownloadCount,
    string? Warning);

/// <summary>
/// Lightweight HTTP server for PRO/ULTRA LAN Turbo Direct Mode.
/// Allows classroom PCs and phones on the same Wi-Fi/LAN to download files directly at gigabit speed.
/// </summary>
public sealed class LanTurboServer : IDisposable
{
    private readonly object _sync = new();
    private HttpListener? _listener;
    private CancellationTokenSource? _cts;
    private string _filePath = string.Empty;
    private string _displayFileName = string.Empty;
    private long _sizeBytes;
    private bool _isEncrypted;
    private string _lanIp = "127.0.0.1";
    private int _port;
    private int _downloadCount;
    private string? _warning;
    private bool _deleteFileOnStop;

    public event Action<LanTurboStatus>? StatusChanged;

    public LanTurboStatus GetStatus()
    {
        lock (_sync)
        {
            var running = _listener is { IsListening: true };
            var url = running ? $"http://{_lanIp}:{_port}/" : string.Empty;
            var dlUrl = running ? $"http://{_lanIp}:{_port}/download" : string.Empty;
            return new LanTurboStatus(
                running,
                url,
                dlUrl,
                _lanIp,
                _port,
                _displayFileName,
                _sizeBytes,
                _isEncrypted,
                _downloadCount,
                _warning);
        }
    }

    public LanTurboStatus Start(string filePath, string displayFileName, bool isEncrypted, bool deleteFileOnStop = false)
    {
        Stop();

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Nie znaleziono pliku do udostępnienia w sieci LAN.", filePath);
        }

        var fileInfo = new FileInfo(filePath);
        var lanIp = DetectLocalLanIp();
        string? warning = null;
        HttpListener? started = null;
        var chosenPort = 0;

        for (var port = 47850; port <= 47899; port++)
        {
            // Try binding to LAN IP first; if URLACL blocks non-localhost, fall back to localhost
            if (TryStartListener($"http://{lanIp}:{port}/", out started))
            {
                chosenPort = port;
                break;
            }
        }

        if (started is null)
        {
            for (var port = 47850; port <= 47899; port++)
            {
                if (TryStartListener($"http://localhost:{port}/", out started))
                {
                    chosenPort = port;
                    lanIp = "localhost";
                    warning = "System Windows ograniczył nasłuch na adresie LAN (brak uprawnień URLACL). Działa tryb lokalny localhost — uruchom jako Administrator, aby udostępnić w całej sieci Wi-Fi.";
                    break;
                }
            }
        }

        if (started is null)
        {
            throw new InvalidOperationException("Nie udało się uruchomić serwera LAN Turbo na żadnym porcie (47850–47899).");
        }

        lock (_sync)
        {
            _listener = started;
            _cts = new CancellationTokenSource();
            _filePath = filePath;
            _displayFileName = displayFileName;
            _sizeBytes = fileInfo.Length;
            _isEncrypted = isEncrypted;
            _lanIp = lanIp;
            _port = chosenPort;
            _downloadCount = 0;
            _warning = warning;
            _deleteFileOnStop = deleteFileOnStop;
        }

        var token = _cts.Token;
        _ = Task.Run(() => AcceptLoopAsync(started, token), token);

        var status = GetStatus();
        StatusChanged?.Invoke(status);
        return status;
    }

    public void Stop()
    {
        HttpListener? oldListener;
        CancellationTokenSource? oldCts;
        string? fileToDelete = null;

        lock (_sync)
        {
            oldListener = _listener;
            oldCts = _cts;
            _listener = null;
            _cts = null;
            if (_deleteFileOnStop && !string.IsNullOrWhiteSpace(_filePath))
            {
                fileToDelete = _filePath;
            }
            _filePath = string.Empty;
            _displayFileName = string.Empty;
            _sizeBytes = 0;
            _isEncrypted = false;
            _port = 0;
            _downloadCount = 0;
            _warning = null;
            _deleteFileOnStop = false;
        }

        try { oldCts?.Cancel(); } catch { }
        try { oldListener?.Stop(); } catch { }
        try { oldListener?.Close(); } catch { }
        try { oldCts?.Dispose(); } catch { }

        if (!string.IsNullOrWhiteSpace(fileToDelete))
        {
            try
            {
                if (File.Exists(fileToDelete))
                {
                    File.Delete(fileToDelete);
                }
            }
            catch { }
        }

        StatusChanged?.Invoke(GetStatus());
    }

    private static bool TryStartListener(string prefix, out HttpListener? listener)
    {
        var candidate = new HttpListener();
        try
        {
            candidate.Prefixes.Add(prefix);
            candidate.Start();
            listener = candidate;
            return true;
        }
        catch
        {
            try { candidate.Close(); } catch { }
            listener = null;
            return false;
        }
    }

    private async Task AcceptLoopAsync(HttpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext? context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleRequestAsync(context, ct), ct);
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken ct)
    {
        try
        {
            var path = context.Request.Url?.AbsolutePath ?? "/";
            string filePath;
            string displayName;
            long sizeBytes;
            bool isEncrypted;

            lock (_sync)
            {
                filePath = _filePath;
                displayName = _displayFileName;
                sizeBytes = _sizeBytes;
                isEncrypted = _isEncrypted;
            }

            if (string.Equals(path, "/download", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/file", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                {
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                    return;
                }

                context.Response.StatusCode = 200;
                context.Response.ContentType = "application/octet-stream";
                context.Response.ContentLength64 = sizeBytes;
                var encodedName = Uri.EscapeDataString(displayName);
                context.Response.AddHeader("Content-Disposition", $"attachment; filename*=UTF-8''{encodedName}");
                context.Response.AddHeader("Cache-Control", "no-store");

                await using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, useAsync: true))
                {
                    await fs.CopyToAsync(context.Response.OutputStream, 131072, ct).ConfigureAwait(false);
                }

                context.Response.OutputStream.Close();
                lock (_sync)
                {
                    _downloadCount++;
                }
                StatusChanged?.Invoke(GetStatus());
                return;
            }

            // Default landing page (100% Polish)
            var safeName = WebUtility.HtmlEncode(displayName);
            var sizeLabel = FormatBytes(sizeBytes);
            var encBadge = isEncrypted
                ? "<div class=\"badge enc\">🔒 Plik zaszyfrowany AES-256 (odszyfruj hasłem w ZET)</div>"
                : "<div class=\"badge ok\">⚡ Pełna prędkość sieci LAN / Wi-Fi (bez limitów)</div>";

            var html = $$"""
<!DOCTYPE html>
<html lang="pl">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width,initial-scale=1" />
<title>ZET LAN Turbo — {{safeName}}</title>
<style>
  body { margin:0; font-family: 'Segoe UI', system-ui, sans-serif; background:#090d16; color:#f8fafc; min-height:100vh; display:flex; align-items:center; justify-content:center; padding:20px; box-sizing:border-box; }
  .card { max-width:460px; width:100%; background:#111827; border:1px solid #1f2a40; border-radius:18px; padding:28px; box-shadow:0 20px 60px rgba(0,0,0,.45); text-align:center; }
  .brand { font-size:13px; letter-spacing:1.4px; text-transform:uppercase; color:#f97316; font-weight:700; margin-bottom:10px; }
  h1 { margin:0 0 8px; font-size:22px; word-break:break-word; }
  .meta { color:#94a3b8; font-size:14px; margin-bottom:18px; }
  .badge { display:inline-block; padding:8px 12px; border-radius:10px; font-size:13px; margin-bottom:22px; }
  .badge.ok { background:rgba(34,197,94,.14); color:#86efac; border:1px solid rgba(34,197,94,.3); }
  .badge.enc { background:rgba(249,115,22,.14); color:#fdba74; border:1px solid rgba(249,115,22,.35); }
  a.btn { display:block; background:linear-gradient(135deg,#f97316,#ea580c); color:#fff; text-decoration:none; font-weight:700; font-size:16px; padding:14px 20px; border-radius:12px; }
  .foot { margin-top:16px; font-size:12px; color:#64748b; }
  {{ZsaOs.Indeks.WebIdentity.PageStyle}}
</style>
</head>
<body>
  <div class="card">
    <div class="brand"><span class="indeks-symbol">{{ZsaOs.Indeks.WebIdentity.Zet}}</span> ZET · LAN</div>
    <h1>{{safeName}}</h1>
    <div class="meta">Rozmiar pliku: {{sizeLabel}}</div>
    {{encBadge}}
    <a class="btn" href="/download">Pobierz plik</a>
    <div class="foot">Bezpośredni transfer w sieci lokalnej</div>
  </div>
</body>
</html>
""";

            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.StatusCode = 200;
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes, ct).ConfigureAwait(false);
            context.Response.OutputStream.Close();
        }
        catch
        {
            try { context.Response.Abort(); } catch { }
        }
    }

    public static string DetectLocalLanIp()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }
                var desc = ni.Description.ToLowerInvariant();
                if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") || desc.Contains("loopback"))
                {
                    continue;
                }

                var props = ni.GetIPProperties();
                if (props.GatewayAddresses.Count == 0)
                {
                    continue;
                }

                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                    {
                        return ua.Address.ToString();
                    }
                }
            }

            foreach (var addr in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                {
                    return addr.ToString();
                }
            }
        }
        catch
        {
            // Fallback below
        }

        return "127.0.0.1";
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        var idx = 0;
        while (value >= 1024 && idx < units.Length - 1)
        {
            value /= 1024;
            idx++;
        }
        return $"{value:0.##} {units[idx]}";
    }

    public void Dispose()
    {
        Stop();
    }
}
