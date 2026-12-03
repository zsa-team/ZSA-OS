using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record WifiNetworkItem(
    string Ssid,
    int SignalPercent,
    string Authentication,
    string Band,
    string Channel,
    bool IsConnected,
    bool HasProfile);

public sealed record NetworkDiagnosticResult(
    bool Success,
    string Summary,
    IReadOnlyList<string> Steps);

public sealed record NetworkStatusSnapshot(
    string State,
    string ConnectionType,
    string Ssid,
    string InterfaceName,
    int SignalPercent,
    int PingMs,
    double DownloadKbps,
    double UploadKbps,
    long LinkSpeedMbps,
    string Ipv4Address,
    string Gateway,
    string DnsServer,
    string WifiBand,
    bool HasWifiAdapter,
    IReadOnlyList<WifiNetworkItem> NearbyWifiNetworks,
    IReadOnlyList<double> DownHistory,
    IReadOnlyList<double> UpHistory,
    DateTimeOffset UpdatedAtUtc,
    string UnderlyingConnection = "",
    string IspName = "—");

/// <summary>
/// Live ZSA OS 9.3.0 network telemetry &amp; Wi-Fi management service.
/// Probes the real OS default route (UDP 1.1.1.1:53) to prevent virtual LAN mesh adapters
/// (Radmin VPN, Hamachi, ZeroTier, Hyper-V, WSL) from falsely showing as primary internet.
/// Tracks active Ethernet / Wi-Fi / VPN adapters, underlying physical link, ISP via /api/net/info,
/// IPv4 byte throughput deltas, ICMP latency, and netsh WLAN signal / band / nearby networks.
/// </summary>
public sealed partial class NetworkMonitorService : IDisposable
{
    private const int HistoryCapacity = 32;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan PingRefreshInterval = TimeSpan.FromMilliseconds(4500);
    private static readonly TimeSpan WifiInterfaceInterval = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan WifiScanInterval = TimeSpan.FromSeconds(22);
    private static readonly TimeSpan IspRefreshInterval = TimeSpan.FromMinutes(10);

    private static readonly HttpClient DiagHttp = new() { Timeout = TimeSpan.FromSeconds(3) };

    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly Queue<double> _downHistory = new(HistoryCapacity);
    private readonly Queue<double> _upHistory = new(HistoryCapacity);
    private readonly Func<string?>? _getCloudHealthUrl;
    private readonly Func<string?>? _getBillingBaseUrl;

    private CancellationTokenSource? _cts;
    private Task? _workerTask;
    private bool _disposed;
    private bool _flyoutVisible;

    private string _prevAdapterId = string.Empty;
    private long _prevBytesReceived;
    private long _prevBytesSent;
    private DateTimeOffset _prevSampleUtc = DateTimeOffset.MinValue;

    private DateTimeOffset _lastPingUtc = DateTimeOffset.MinValue;
    private int _cachedPingMs = -1;
    private bool _cachedInternetReachable;

    private DateTimeOffset _lastIspFetchUtc = DateTimeOffset.MinValue;
    private string _cachedIspName = "—";
    private string _ispAdapterId = string.Empty;

    private DateTimeOffset _lastWifiInterfaceUtc = DateTimeOffset.MinValue;
    private WifiInterfaceInfo _cachedWifiInfo = WifiInterfaceInfo.Empty;

    private DateTimeOffset _lastWifiScanUtc = DateTimeOffset.MinValue;
    private List<WifiNetworkItem> _cachedNearbyNetworks = new();

    private NetworkStatusSnapshot _latest;

    public event Action<NetworkStatusSnapshot>? StatusChanged;

    public NetworkStatusSnapshot LatestSnapshot
    {
        get
        {
            lock (_stateLock)
            {
                return _latest;
            }
        }
    }

    public NetworkMonitorService(Func<string?>? getCloudHealthUrl = null, Func<string?>? getBillingBaseUrl = null)
    {
        _getCloudHealthUrl = getCloudHealthUrl;
        _getBillingBaseUrl = getBillingBaseUrl;
        for (int i = 0; i < HistoryCapacity; i++)
        {
            _downHistory.Enqueue(0);
            _upHistory.Enqueue(0);
        }

        _latest = new NetworkStatusSnapshot(
            State: "Connecting",
            ConnectionType: "Sprawdzanie...",
            Ssid: string.Empty,
            InterfaceName: string.Empty,
            SignalPercent: 0,
            PingMs: -1,
            DownloadKbps: 0,
            UploadKbps: 0,
            LinkSpeedMbps: 0,
            Ipv4Address: "—",
            Gateway: "—",
            DnsServer: "—",
            WifiBand: string.Empty,
            HasWifiAdapter: false,
            NearbyWifiNetworks: Array.Empty<WifiNetworkItem>(),
            DownHistory: _downHistory.ToArray(),
            UpHistory: _upHistory.ToArray(),
            UpdatedAtUtc: DateTimeOffset.UtcNow,
            UnderlyingConnection: string.Empty,
            IspName: "—");
    }

    public void Start()
    {
        if (_disposed) return;

        NetworkChange.NetworkAvailabilityChanged += OnSystemNetworkChanged;
        NetworkChange.NetworkAddressChanged += OnSystemNetworkChanged;

        if (_workerTask is null || _workerTask.IsCompleted)
        {
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _workerTask = Task.Run(() => WorkerLoopAsync(token), token);
        }

        ZsaLogger.LogInfo("NetworkMonitor", "Uruchomiono monitor sieci ZSA OS 9.3.0 (routing OS + 1.5s telemetria + ISP + ICMP + WLAN).");
    }

    public void Stop()
    {
        try
        {
            NetworkChange.NetworkAvailabilityChanged -= OnSystemNetworkChanged;
            NetworkChange.NetworkAddressChanged -= OnSystemNetworkChanged;
        }
        catch
        {
            // Ignore detach race
        }

        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore cancel race
        }
    }

    public void SetFlyoutVisible(bool visible)
    {
        _flyoutVisible = visible;
        if (visible)
        {
            _ = RefreshNowAsync(scanNearbyWifi: true);
        }
    }

    public Task<NetworkStatusSnapshot> RefreshNowAsync(bool scanNearbyWifi = true, CancellationToken ct = default)
    {
        return CollectSnapshotAsync(forcePing: true, forceWifiInterface: true, scanNearbyWifi: scanNearbyWifi, ct: ct);
    }

    public async Task<(bool Success, string Message)> ConnectWifiAsync(string ssid)
    {
        var cleanSsid = (ssid ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanSsid))
        {
            return (false, "Nie podano nazwy sieci Wi-Fi (SSID).");
        }

        try
        {
            var profiles = await GetSavedWifiProfilesAsync(CancellationToken.None).ConfigureAwait(false);
            bool hasProfile = profiles.Contains(cleanSsid);

            // Emit immediate "Connecting" state for responsive Taskbar animation
            EmitTransientState("Connecting", "Wi-Fi", cleanSsid);

            if (!hasProfile)
            {
                // Attempt connect directly in case Windows already caches an open profile
                var (directCode, directOut) = await RunCommandAsync("netsh", ["wlan", "connect", $"name={cleanSsid}", $"ssid={cleanSsid}"], 6000, CancellationToken.None).ConfigureAwait(false);
                if (directCode != 0)
                {
                    await RefreshNowAsync(scanNearbyWifi: true).ConfigureAwait(false);
                    ZsaLogger.LogInfo("NetworkMonitor", $"Brak zapisanego profilu Wi-Fi dla '{cleanSsid}': {directOut.Trim()}");
                    return (false, $"Sieć „{cleanSsid}” wymaga hasła lub zapisanego profilu Wi-Fi w systemie Windows.");
                }
            }
            else
            {
                var (exitCode, output) = await RunCommandAsync("netsh", ["wlan", "connect", $"name={cleanSsid}", $"ssid={cleanSsid}"], 6000, CancellationToken.None).ConfigureAwait(false);
                if (exitCode != 0)
                {
                    await RefreshNowAsync(scanNearbyWifi: true).ConfigureAwait(false);
                    var reason = FirstNonEmptyLine(output);
                    return (false, string.IsNullOrWhiteSpace(reason)
                        ? $"Nie udało się połączyć z siecią „{cleanSsid}”."
                        : $"Błąd łączenia z „{cleanSsid}”: {reason}");
                }
            }

            // Brief settle wait so Windows associates and gets DHCP lease
            await Task.Delay(1800).ConfigureAwait(false);
            var updated = await RefreshNowAsync(scanNearbyWifi: true).ConfigureAwait(false);
            if (string.Equals(updated.Ssid, cleanSsid, StringComparison.OrdinalIgnoreCase) &&
                updated.State is "WiFi" or "Vpn" or "Limited")
            {
                return (true, $"Połączono z siecią Wi-Fi „{cleanSsid}”.");
            }

            return (true, $"Wysłano żądanie połączenia z siecią „{cleanSsid}”.");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("NetworkMonitor", $"Błąd podczas łączenia z Wi-Fi '{cleanSsid}'.", ex);
            return (false, $"Błąd połączenia Wi-Fi: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> DisconnectWifiAsync()
    {
        try
        {
            var (exitCode, output) = await RunCommandAsync("netsh", ["wlan", "disconnect"], 5000, CancellationToken.None).ConfigureAwait(false);
            await Task.Delay(700).ConfigureAwait(false);
            await RefreshNowAsync(scanNearbyWifi: true).ConfigureAwait(false);

            if (exitCode == 0)
            {
                return (true, "Rozłączono z siecią Wi-Fi.");
            }

            var reason = FirstNonEmptyLine(output);
            return (false, string.IsNullOrWhiteSpace(reason) ? "Nie udało się rozłączyć Wi-Fi." : reason);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("NetworkMonitor", "Błąd podczas rozłączania Wi-Fi.", ex);
            return (false, $"Błąd rozłączania Wi-Fi: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> FlushDnsAsync()
    {
        try
        {
            var (exitCode, output) = await RunCommandAsync("ipconfig", ["/flushdns"], 5000, CancellationToken.None).ConfigureAwait(false);
            await RefreshNowAsync(scanNearbyWifi: false).ConfigureAwait(false);
            if (exitCode == 0)
            {
                ZsaLogger.LogInfo("NetworkMonitor", "Wyczyszczono pamięć podręczną DNS (ipconfig /flushdns).");
                return (true, "Pamięć podręczna DNS została wyczyszczona.");
            }

            var reason = FirstNonEmptyLine(output);
            return (false, string.IsNullOrWhiteSpace(reason) ? "Nie udało się wyczyścić pamięci DNS." : reason);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("NetworkMonitor", "Błąd podczas czyszczenia pamięci DNS.", ex);
            return (false, $"Błąd czyszczenia DNS: {ex.Message}");
        }
    }

    public async Task<NetworkDiagnosticResult> RunDiagnosticsAsync()
    {
        var steps = new List<string>();
        bool allGood = true;

        try
        {
            var snap = await RefreshNowAsync(scanNearbyWifi: false).ConfigureAwait(false);

            // Step 1: Adapter & IPv4
            if (string.IsNullOrWhiteSpace(snap.InterfaceName) || snap.Ipv4Address == "—")
            {
                allGood = false;
                steps.Add("[BŁĄD] Brak aktywnej karty sieciowej z adresem IPv4.");
                return new NetworkDiagnosticResult(false, "Brak połączenia sieciowego.", steps);
            }

            steps.Add($"[OK] Karta: {snap.InterfaceName} ({snap.ConnectionType}) • IPv4: {snap.Ipv4Address}");

            // Step 2: Default Gateway ping
            if (!string.IsNullOrWhiteSpace(snap.Gateway) && snap.Gateway != "—")
            {
                var gwPing = await PingHostOnceAsync(snap.Gateway, 1200).ConfigureAwait(false);
                if (gwPing >= 0)
                {
                    steps.Add($"[OK] Brama domyślna {snap.Gateway}: {gwPing} ms");
                }
                else
                {
                    allGood = false;
                    steps.Add($"[UWAGA] Brama {snap.Gateway} nie odpowiada na ICMP (może być blokowane).");
                }
            }
            else
            {
                allGood = false;
                steps.Add("[BŁĄD] Brak skonfigurowanej bramy domyślnej (DHCP).");
            }

            // Step 3: DNS resolution
            try
            {
                var sw = Stopwatch.StartNew();
                var addrs = await Dns.GetHostAddressesAsync("cloudflare.com").WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                sw.Stop();
                if (addrs.Length > 0)
                {
                    steps.Add($"[OK] DNS ({snap.DnsServer}): rozwiązano cloudflare.com w {sw.ElapsedMilliseconds} ms");
                }
                else
                {
                    allGood = false;
                    steps.Add("[BŁĄD] Serwer DNS nie zwrócił adresu dla cloudflare.com.");
                }
            }
            catch (Exception ex)
            {
                allGood = false;
                steps.Add($"[BŁĄD] Rozwiązywanie DNS nie powiodło się ({ex.GetType().Name}).");
            }

            // Step 4: Public ICMP (1.1.1.1 + 8.8.8.8)
            var p1 = await PingHostOnceAsync("1.1.1.1", 1400).ConfigureAwait(false);
            var p2 = await PingHostOnceAsync("8.8.8.8", 1400).ConfigureAwait(false);
            if (p1 >= 0 || p2 >= 0)
            {
                string p1Txt = p1 >= 0 ? $"{p1} ms" : "brak";
                string p2Txt = p2 >= 0 ? $"{p2} ms" : "brak";
                steps.Add($"[OK] Internet: 1.1.1.1 ({p1Txt}) • 8.8.8.8 ({p2Txt})");
            }
            else
            {
                allGood = false;
                steps.Add("[BŁĄD] Brak odpowiedzi z 1.1.1.1 i 8.8.8.8 (dostęp ograniczony).");
            }

            // Step 5: ZSA OS cloud health endpoint
            var cloudUrl = _getCloudHealthUrl?.Invoke();
            if (!string.IsNullOrWhiteSpace(cloudUrl))
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    using var resp = await DiagHttp.GetAsync(cloudUrl).ConfigureAwait(false);
                    sw.Stop();
                    if (resp.IsSuccessStatusCode)
                    {
                        steps.Add($"[OK] Chmura ZSA OS: HTTP {(int)resp.StatusCode} ({sw.ElapsedMilliseconds} ms)");
                    }
                    else
                    {
                        allGood = false;
                        steps.Add($"[UWAGA] Chmura ZSA OS odpowiedziała HTTP {(int)resp.StatusCode}.");
                    }
                }
                catch
                {
                    allGood = false;
                    steps.Add("[UWAGA] Brak łączności HTTPS z chmurą ZSA OS.");
                }
            }

            var summary = allGood
                ? "Sieć działa prawidłowo — wszystkie testy przeszły pomyślnie."
                : "Wykryto problemy z łącznością — sprawdź raport poniżej.";
            return new NetworkDiagnosticResult(allGood, summary, steps);
        }
        catch (Exception ex)
        {
            steps.Add($"[BŁĄD] Wyjątek diagnostyki: {ex.Message}");
            return new NetworkDiagnosticResult(false, "Diagnostyka przerwana z powodu błędu.", steps);
        }
    }

    private void OnSystemNetworkChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        _lastIspFetchUtc = DateTimeOffset.MinValue;
        _ = Task.Run(async () =>
        {
            await Task.Delay(350).ConfigureAwait(false);
            if (!_disposed)
            {
                await CollectSnapshotAsync(forcePing: true, forceWifiInterface: true, scanNearbyWifi: _flyoutVisible, ct: CancellationToken.None).ConfigureAwait(false);
            }
        });
    }

    private async Task WorkerLoopAsync(CancellationToken token)
    {
        // Initial eager full scan on startup
        await CollectSnapshotAsync(forcePing: true, forceWifiInterface: true, scanNearbyWifi: true, ct: token).ConfigureAwait(false);

        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(PollInterval, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (token.IsCancellationRequested) break;

            bool shouldScanWifi = _flyoutVisible && (DateTimeOffset.UtcNow - _lastWifiScanUtc >= WifiScanInterval);
            await CollectSnapshotAsync(forcePing: false, forceWifiInterface: false, scanNearbyWifi: shouldScanWifi, ct: token).ConfigureAwait(false);
        }
    }

    private void EmitTransientState(string state, string connType, string ssid)
    {
        NetworkStatusSnapshot next;
        lock (_stateLock)
        {
            next = _latest with
            {
                State = state,
                ConnectionType = connType,
                Ssid = ssid,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            _latest = next;
        }

        StatusChanged?.Invoke(next);
    }

    private async Task<NetworkStatusSnapshot> CollectSnapshotAsync(
        bool forcePing,
        bool forceWifiInterface,
        bool scanNearbyWifi,
        CancellationToken ct)
    {
        if (_disposed) return LatestSnapshot;

        bool acquired = false;
        try
        {
            acquired = await _refreshGate.WaitAsync(0, ct).ConfigureAwait(false);
            if (!acquired)
            {
                return LatestSnapshot;
            }

            var now = DateTimeOffset.UtcNow;
            var allInterfaces = SafeGetAllNetworkInterfaces();
            bool hasWifiAdapter = allInterfaces.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);

            // Refresh Wi-Fi interface info (SSID, signal, band, connecting state) BEFORE selecting primary
            // so UnderlyingConnection can display the real Wi-Fi SSID when routed over a VPN.
            if (hasWifiAdapter && (forceWifiInterface || now - _lastWifiInterfaceUtc >= WifiInterfaceInterval))
            {
                _cachedWifiInfo = await QueryWifiInterfaceAsync(ct).ConfigureAwait(false);
                _lastWifiInterfaceUtc = now;
            }
            else if (!hasWifiAdapter)
            {
                _cachedWifiInfo = WifiInterfaceInfo.Empty;
            }

            var active = SelectPrimaryInterface(allInterfaces, _cachedWifiInfo, out bool isVpn, out string underlyingConnection);

            // Scan nearby Wi-Fi networks when requested (flyout open / manual refresh / startup)
            if (hasWifiAdapter && scanNearbyWifi)
            {
                var scanned = await ScanNearbyWifiNetworksAsync(_cachedWifiInfo.Ssid, ct).ConfigureAwait(false);
                _cachedNearbyNetworks = scanned;
                _lastWifiScanUtc = now;
            }
            else if (!hasWifiAdapter)
            {
                _cachedNearbyNetworks = new List<WifiNetworkItem>();
            }

            // Calculate live Download / Upload KB/s from IPv4InterfaceStatistics
            double downKbps = 0;
            double upKbps = 0;
            long linkMbps = 0;
            string ipv4 = "—";
            string gateway = "—";
            string dns = "—";
            string ifaceName = string.Empty;
            string connType = "Brak sieci";
            string ssid = string.Empty;
            int signalPercent = 0;
            string wifiBand = string.Empty;

            if (active is not null)
            {
                ifaceName = active.Name;
                linkMbps = active.Speed > 0 ? active.Speed / 1_000_000L : 0;

                var ipProps = active.GetIPProperties();
                var unicast = ipProps.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address));
                if (unicast is not null)
                {
                    ipv4 = unicast.Address.ToString();
                }

                var gw = ipProps.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                if (gw is not null)
                {
                    gateway = gw.Address.ToString();
                }

                var dnsAddr = ipProps.DnsAddresses
                    .FirstOrDefault(d => d.AddressFamily == AddressFamily.InterNetwork)
                    ?? ipProps.DnsAddresses.FirstOrDefault();
                if (dnsAddr is not null)
                {
                    dns = dnsAddr.ToString();
                }

                try
                {
                    var stats = active.GetIPv4Statistics();
                    long rx = stats.BytesReceived;
                    long tx = stats.BytesSent;

                    if (string.Equals(_prevAdapterId, active.Id, StringComparison.Ordinal) &&
                        _prevSampleUtc != DateTimeOffset.MinValue)
                    {
                        double elapsedSec = (now - _prevSampleUtc).TotalSeconds;
                        if (elapsedSec > 0.15)
                        {
                            long dRx = Math.Max(0, rx - _prevBytesReceived);
                            long dTx = Math.Max(0, tx - _prevBytesSent);
                            downKbps = Math.Round((dRx / 1024.0) / elapsedSec, 1);
                            upKbps = Math.Round((dTx / 1024.0) / elapsedSec, 1);
                        }
                    }

                    _prevAdapterId = active.Id;
                    _prevBytesReceived = rx;
                    _prevBytesSent = tx;
                    _prevSampleUtc = now;
                }
                catch
                {
                    // Ignore transient IPv4 statistics errors during interface state transitions
                }

                if (isVpn)
                {
                    connType = "VPN";
                    ssid = active.Description;
                    signalPercent = 100;
                }
                else if (active.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                {
                    connType = "Wi-Fi";
                    ssid = !string.IsNullOrWhiteSpace(_cachedWifiInfo.Ssid) ? _cachedWifiInfo.Ssid : active.Name;
                    signalPercent = _cachedWifiInfo.SignalPercent > 0 ? _cachedWifiInfo.SignalPercent : 75;
                    wifiBand = _cachedWifiInfo.Band;
                }
                else
                {
                    connType = "Ethernet";
                    ssid = active.Description;
                    signalPercent = 100;
                }
            }
            else
            {
                _prevAdapterId = string.Empty;
                _prevSampleUtc = DateTimeOffset.MinValue;
            }

            // Ping check (1.1.1.1 with fallback 8.8.8.8) when an interface with IPv4 exists
            bool hasUsableIp = active is not null && ipv4 != "—" && !ipv4.StartsWith("169.254.", StringComparison.Ordinal);
            if (!hasUsableIp)
            {
                _cachedPingMs = -1;
                _cachedInternetReachable = false;
                _cachedIspName = "—";
                _ispAdapterId = string.Empty;
            }
            else if (forcePing || now - _lastPingUtc >= PingRefreshInterval)
            {
                var pingMs = await PingPrimaryOrFallbackAsync().ConfigureAwait(false);
                _cachedPingMs = pingMs;
                _cachedInternetReachable = pingMs >= 0;
                _lastPingUtc = now;
            }

            // Fetch & cache ISP name from ${billingBaseUrl}/api/net/info every 10 min or on adapter change
            string activeId = active?.Id ?? string.Empty;
            if (!hasUsableIp || !_cachedInternetReachable)
            {
                _cachedIspName = "—";
            }
            else if (!string.Equals(_ispAdapterId, activeId, StringComparison.Ordinal) ||
                     now - _lastIspFetchUtc >= IspRefreshInterval)
            {
                var isp = await FetchIspNameAsync(ct).ConfigureAwait(false);
                _cachedIspName = string.IsNullOrWhiteSpace(isp) ? "—" : isp;
                _lastIspFetchUtc = now;
                _ispAdapterId = activeId;
            }

            // Determine unified State
            string state;
            if (_cachedWifiInfo.IsConnecting)
            {
                state = "Connecting";
                connType = "Wi-Fi";
                if (!string.IsNullOrWhiteSpace(_cachedWifiInfo.Ssid))
                {
                    ssid = _cachedWifiInfo.Ssid;
                }
            }
            else if (active is null || !hasUsableIp)
            {
                state = "Offline";
                connType = "Brak sieci";
                signalPercent = 0;
            }
            else if (!_cachedInternetReachable)
            {
                state = "Limited";
            }
            else if (isVpn)
            {
                state = "Vpn";
            }
            else if (active.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                state = "WiFi";
            }
            else
            {
                state = "Ethernet";
            }

            NetworkStatusSnapshot snapshot;
            lock (_stateLock)
            {
                _downHistory.Enqueue(downKbps);
                while (_downHistory.Count > HistoryCapacity) _downHistory.Dequeue();

                _upHistory.Enqueue(upKbps);
                while (_upHistory.Count > HistoryCapacity) _upHistory.Dequeue();

                snapshot = new NetworkStatusSnapshot(
                    State: state,
                    ConnectionType: connType,
                    Ssid: ssid,
                    InterfaceName: ifaceName,
                    SignalPercent: Math.Clamp(signalPercent, 0, 100),
                    PingMs: _cachedPingMs,
                    DownloadKbps: downKbps,
                    UploadKbps: upKbps,
                    LinkSpeedMbps: linkMbps,
                    Ipv4Address: ipv4,
                    Gateway: gateway,
                    DnsServer: dns,
                    WifiBand: wifiBand,
                    HasWifiAdapter: hasWifiAdapter,
                    NearbyWifiNetworks: _cachedNearbyNetworks.ToList(),
                    DownHistory: _downHistory.ToArray(),
                    UpHistory: _upHistory.ToArray(),
                    UpdatedAtUtc: now,
                    UnderlyingConnection: isVpn ? underlyingConnection : string.Empty,
                    IspName: _cachedIspName);

                _latest = snapshot;
            }

            StatusChanged?.Invoke(snapshot);
            return snapshot;
        }
        catch (OperationCanceledException)
        {
            return LatestSnapshot;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("NetworkMonitor", "Błąd podczas odświeżania stanu sieci.", ex);
            return LatestSnapshot;
        }
        finally
        {
            if (acquired)
            {
                try { _refreshGate.Release(); } catch { }
            }
        }
    }

    private static NetworkInterface[] SafeGetAllNetworkInterfaces()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces();
        }
        catch
        {
            return Array.Empty<NetworkInterface>();
        }
    }

    private static IPAddress? ProbeDefaultRouteLocalIp()
    {
        try
        {
            using var udp = new UdpClient();
            udp.Connect("1.1.1.1", 53);
            if (udp.Client.LocalEndPoint is IPEndPoint ep &&
                ep.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(ep.Address) &&
                !ep.Address.Equals(IPAddress.Any))
            {
                return ep.Address;
            }
        }
        catch
        {
            // Offline or no IPv4 default route
        }

        return null;
    }

    private static bool IsVirtualLanOrVmAdapter(string descLower, string nameLower)
    {
        return descLower.Contains("radmin") ||
               nameLower.Contains("radmin") ||
               descLower.Contains("hamachi") ||
               nameLower.Contains("hamachi") ||
               descLower.Contains("zerotier") ||
               nameLower.Contains("zerotier") ||
               descLower.Contains("virtualbox") ||
               nameLower.Contains("virtualbox") ||
               descLower.Contains("vmware") ||
               nameLower.Contains("vmware") ||
               descLower.Contains("hyper-v") ||
               descLower.Contains("vethernet") ||
               nameLower.Contains("vethernet") ||
               nameLower.Contains("wsl") ||
               descLower.Contains("wsl") ||
               descLower.Contains("loopback") ||
               nameLower.Contains("loopback") ||
               descLower.Contains("bluetooth") ||
               descLower.Contains("npcap");
    }

    private static bool IsVpnAdapter(NetworkInterface nic, string descLower, string nameLower)
    {
        if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
        {
            return true;
        }

        return descLower.Contains("wireguard") ||
               descLower.Contains("openvpn") ||
               descLower.Contains("tap-windows") ||
               descLower.Contains("wintun") ||
               descLower.Contains("tailscale") ||
               descLower.Contains("nordlynx") ||
               descLower.Contains("proton") ||
               descLower.Contains("mullvad") ||
               descLower.Contains("cisco anyconnect") ||
               descLower.Contains("fortinet") ||
               descLower.Contains("radmin") ||
               descLower.Contains("vpn") ||
               nameLower.Contains("vpn") ||
               nameLower.Contains("wg");
    }

    private static NetworkInterface? SelectPrimaryInterface(
        NetworkInterface[] interfaces,
        WifiInterfaceInfo wifiInfo,
        out bool isVpn,
        out string underlyingConnection)
    {
        isVpn = false;
        underlyingConnection = string.Empty;

        IPAddress? routeIp = ProbeDefaultRouteLocalIp();
        NetworkInterface? routeOwner = null;
        NetworkInterface? bestEth = null;
        NetworkInterface? bestWifi = null;
        NetworkInterface? fallbackAny = null;

        foreach (var nic in interfaces)
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            string desc = (nic.Description ?? string.Empty).ToLowerInvariant();
            string name = (nic.Name ?? string.Empty).ToLowerInvariant();

            IPInterfaceProperties ipProps;
            try
            {
                ipProps = nic.GetIPProperties();
            }
            catch
            {
                continue;
            }

            var ipv4Addrs = ipProps.UnicastAddresses
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(a.Address) &&
                            !a.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                .Select(a => a.Address)
                .ToList();

            if (ipv4Addrs.Count == 0) continue;

            if (routeIp is not null && routeOwner is null && ipv4Addrs.Any(a => a.Equals(routeIp)))
            {
                routeOwner = nic;
            }

            // Skip virtual LAN mesh / VM adapters (Radmin VPN, Hamachi, ZeroTier, VirtualBox, VMware, Hyper-V, WSL, etc.)
            if (IsVirtualLanOrVmAdapter(desc, name)) continue;
            if (IsVpnAdapter(nic, desc, name)) continue;

            var hasGateway = ipProps.GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork &&
                !g.Address.Equals(IPAddress.Any));

            if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                if (hasGateway || bestWifi is null)
                {
                    bestWifi = nic;
                }
            }
            else if (nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet
                     or NetworkInterfaceType.GigabitEthernet
                     or NetworkInterfaceType.FastEthernetT
                     or NetworkInterfaceType.FastEthernetFx
                     or NetworkInterfaceType.Ethernet3Megabit)
            {
                if (hasGateway || bestEth is null)
                {
                    bestEth = nic;
                }
            }
            else if (hasGateway)
            {
                fallbackAny ??= nic;
            }
        }

        // Determine the best physical underlying link (used when OS default route traverses a VPN tunnel)
        var physical = (bestEth is not null && HasDefaultGateway(bestEth))
            ? bestEth
            : (bestWifi is not null && HasDefaultGateway(bestWifi))
                ? bestWifi
                : bestEth ?? bestWifi ?? fallbackAny;

        if (routeOwner is not null)
        {
            string rDesc = (routeOwner.Description ?? string.Empty).ToLowerInvariant();
            string rName = (routeOwner.Name ?? string.Empty).ToLowerInvariant();
            bool routeIsVpn = IsVpnAdapter(routeOwner, rDesc, rName);

            if (routeIsVpn)
            {
                isVpn = true;
                if (physical is not null && !string.Equals(physical.Id, routeOwner.Id, StringComparison.Ordinal))
                {
                    if (physical.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    {
                        var ssidLabel = !string.IsNullOrWhiteSpace(wifiInfo.Ssid) ? wifiInfo.Ssid : physical.Name;
                        underlyingConnection = $"Wi-Fi • {ssidLabel}";
                    }
                    else
                    {
                        underlyingConnection = $"Ethernet • {physical.Name}";
                    }
                }
            }

            return routeOwner;
        }

        return physical;
    }

    private string ResolveBillingBaseUrl()
    {
        var explicitBase = _getBillingBaseUrl?.Invoke();
        if (!string.IsNullOrWhiteSpace(explicitBase))
        {
            return explicitBase.Trim().TrimEnd('/');
        }

        var healthUrl = _getCloudHealthUrl?.Invoke();
        if (!string.IsNullOrWhiteSpace(healthUrl) &&
            Uri.TryCreate(healthUrl.Trim(), UriKind.Absolute, out var uri))
        {
            return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }

        return string.Empty;
    }

    private async Task<string> FetchIspNameAsync(CancellationToken ct)
    {
        var baseUrl = ResolveBillingBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return "—";
        }

        try
        {
            using var resp = await DiagHttp.GetAsync($"{baseUrl}/api/net/info", ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return "—";
            }

            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("isp", out var ispProp) &&
                ispProp.ValueKind == JsonValueKind.String)
            {
                var isp = (ispProp.GetString() ?? string.Empty).Trim();
                return string.IsNullOrWhiteSpace(isp) ? "—" : isp;
            }
        }
        catch
        {
            // Offline or timeout — return clean fallback
        }

        return "—";
    }

    private static bool HasDefaultGateway(NetworkInterface nic)
    {
        try
        {
            return nic.GetIPProperties().GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork &&
                !g.Address.Equals(IPAddress.Any));
        }
        catch
        {
            return false;
        }
    }

    private static async Task<int> PingPrimaryOrFallbackAsync()
    {
        var primary = await PingHostOnceAsync("1.1.1.1", 1400).ConfigureAwait(false);
        if (primary >= 0) return primary;
        return await PingHostOnceAsync("8.8.8.8", 1400).ConfigureAwait(false);
    }

    private static async Task<int> PingHostOnceAsync(string host, int timeoutMs)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs).ConfigureAwait(false);
            if (reply.Status == IPStatus.Success)
            {
                return (int)Math.Clamp(reply.RoundtripTime, 1, 9999);
            }
        }
        catch
        {
            // Offline or ICMP unavailable
        }
        return -1;
    }

    private readonly record struct WifiInterfaceInfo(
        string Ssid,
        int SignalPercent,
        string Band,
        bool IsConnected,
        bool IsConnecting)
    {
        public static readonly WifiInterfaceInfo Empty = new(string.Empty, 0, string.Empty, false, false);
    }

    private static async Task<WifiInterfaceInfo> QueryWifiInterfaceAsync(CancellationToken ct)
    {
        try
        {
            var (exitCode, output) = await RunCommandAsync("netsh", ["wlan", "show", "interfaces"], 3500, ct).ConfigureAwait(false);
            if (exitCode != 0 || string.IsNullOrWhiteSpace(output))
            {
                return WifiInterfaceInfo.Empty;
            }

            string ssid = string.Empty;
            int signal = 0;
            string band = string.Empty;
            string channel = string.Empty;
            string radio = string.Empty;
            bool isConnected = false;
            bool isConnecting = false;

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string key = line[..colon].Trim().ToLowerInvariant();
                string val = line[(colon + 1)..].Trim();

                if (key is "state" or "stan")
                {
                    var lv = val.ToLowerInvariant();
                    if (lv.Contains("authenticat") || lv.Contains("associat") || lv.Contains("connecting") ||
                        lv.Contains("uwierzyt") || lv.Contains("kojarz") || lv.Contains("czenie"))
                    {
                        isConnecting = true;
                    }
                    else if (lv.StartsWith("connected") || lv.Contains("po") && lv.Contains("czono") && !lv.Contains("roz"))
                    {
                        isConnected = true;
                    }
                }
                else if (key == "ssid" || (key.Contains("ssid") && !key.Contains("bssid")))
                {
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        ssid = val;
                    }
                }
                else if (key.Contains("signal") || key.Contains("sygna"))
                {
                    var m = PercentRegex().Match(val);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
                    {
                        signal = Math.Clamp(pct, 0, 100);
                    }
                }
                else if (key.Contains("band") || key.Contains("pasmo"))
                {
                    band = NormalizeBandLabel(val);
                }
                else if (key.Contains("channel") || key.Contains("kana"))
                {
                    channel = val;
                }
                else if (key.Contains("radio"))
                {
                    radio = val;
                }
            }

            if (string.IsNullOrWhiteSpace(band))
            {
                band = InferBandFromChannelOrRadio(channel, radio);
            }

            return new WifiInterfaceInfo(ssid, signal, band, isConnected, isConnecting);
        }
        catch
        {
            return WifiInterfaceInfo.Empty;
        }
    }

    private static async Task<HashSet<string>> GetSavedWifiProfilesAsync(CancellationToken ct)
    {
        var profiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var (exitCode, output) = await RunCommandAsync("netsh", ["wlan", "show", "profiles"], 3000, ct).ConfigureAwait(false);
            if (exitCode != 0 || string.IsNullOrWhiteSpace(output)) return profiles;

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string key = line[..colon].Trim().ToLowerInvariant();
                if (key.Contains("profile") || key.Contains("profil"))
                {
                    string val = line[(colon + 1)..].Trim();
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        profiles.Add(val);
                    }
                }
            }
        }
        catch
        {
            // Ignore
        }

        return profiles;
    }

    private static async Task<List<WifiNetworkItem>> ScanNearbyWifiNetworksAsync(string connectedSsid, CancellationToken ct)
    {
        var result = new List<WifiNetworkItem>();
        try
        {
            var profilesTask = GetSavedWifiProfilesAsync(ct);
            var scanTask = RunCommandAsync("netsh", ["wlan", "show", "networks", "mode=bssid"], 4500, ct);
            await Task.WhenAll(profilesTask, scanTask).ConfigureAwait(false);

            var profiles = profilesTask.Result;
            var (exitCode, output) = scanTask.Result;
            if (exitCode != 0 || string.IsNullOrWhiteSpace(output))
            {
                return result;
            }

            string currentSsid = string.Empty;
            string currentAuth = "WPA2";
            string currentBand = string.Empty;
            string currentChannel = string.Empty;
            string currentRadio = string.Empty;
            int currentBestSignal = -1;

            var bySsid = new Dictionary<string, WifiNetworkItem>(StringComparer.OrdinalIgnoreCase);

            void CommitCurrent()
            {
                if (string.IsNullOrWhiteSpace(currentSsid)) return;
                int sig = currentBestSignal >= 0 ? Math.Clamp(currentBestSignal, 0, 100) : 50;
                string band = !string.IsNullOrWhiteSpace(currentBand)
                    ? currentBand
                    : InferBandFromChannelOrRadio(currentChannel, currentRadio);

                bool isConn = !string.IsNullOrWhiteSpace(connectedSsid) &&
                              string.Equals(currentSsid, connectedSsid, StringComparison.OrdinalIgnoreCase);
                bool hasProf = profiles.Contains(currentSsid);

                if (!bySsid.TryGetValue(currentSsid, out var existing) || sig > existing.SignalPercent)
                {
                    bySsid[currentSsid] = new WifiNetworkItem(
                        Ssid: currentSsid,
                        SignalPercent: sig,
                        Authentication: string.IsNullOrWhiteSpace(currentAuth) ? "Otwarta" : currentAuth,
                        Band: band,
                        Channel: currentChannel,
                        IsConnected: isConn,
                        HasProfile: hasProf);
                }
            }

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string key = line[..colon].Trim().ToLowerInvariant();
                string val = line[(colon + 1)..].Trim();

                if (SsidLineRegex().IsMatch(key))
                {
                    CommitCurrent();
                    currentSsid = val;
                    currentAuth = string.Empty;
                    currentBand = string.Empty;
                    currentChannel = string.Empty;
                    currentRadio = string.Empty;
                    currentBestSignal = -1;
                }
                else if (key.Contains("auth") || key.Contains("uwierzyt"))
                {
                    currentAuth = ShortenAuthLabel(val);
                }
                else if (key.Contains("signal") || key.Contains("sygna"))
                {
                    var m = PercentRegex().Match(val);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
                    {
                        if (pct > currentBestSignal)
                        {
                            currentBestSignal = pct;
                        }
                    }
                }
                else if (key.Contains("band") || key.Contains("pasmo"))
                {
                    if (string.IsNullOrWhiteSpace(currentBand))
                    {
                        currentBand = NormalizeBandLabel(val);
                    }
                }
                else if (key.Contains("channel") || key.Contains("kana"))
                {
                    if (string.IsNullOrWhiteSpace(currentChannel))
                    {
                        currentChannel = val;
                    }
                }
                else if (key.Contains("radio"))
                {
                    if (string.IsNullOrWhiteSpace(currentRadio))
                    {
                        currentRadio = val;
                    }
                }
            }

            CommitCurrent();

            result = bySsid.Values
                .OrderByDescending(w => w.IsConnected)
                .ThenByDescending(w => w.SignalPercent)
                .ThenBy(w => w.Ssid, StringComparer.OrdinalIgnoreCase)
                .Take(16)
                .ToList();
        }
        catch
        {
            // Ignore WLAN scan failures (e.g. desktop without Wi-Fi card or Location disabled)
        }

        return result;
    }

    private static async Task<(int ExitCode, string StdOut)> RunCommandAsync(
        string fileName,
        IReadOnlyList<string> args,
        int timeoutMs,
        CancellationToken ct)
    {
        using var proc = new Process();
        proc.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var arg in args)
        {
            proc.StartInfo.ArgumentList.Add(arg);
        }

        proc.Start();
        var stdOutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stdErrTask = proc.StandardError.ReadToEndAsync(ct);

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeoutMs);

        try
        {
            await proc.WaitForExitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            return (-1, string.Empty);
        }

        var stdOut = await stdOutTask.ConfigureAwait(false);
        var stdErr = await stdErrTask.ConfigureAwait(false);
        return (proc.ExitCode, string.IsNullOrWhiteSpace(stdOut) ? stdErr : stdOut);
    }

    private static string NormalizeBandLabel(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var v = raw.Trim().ToLowerInvariant();
        if (v.Contains("6")) return "6 GHz";
        if (v.Contains("5")) return "5 GHz";
        if (v.Contains("2.4") || v.Contains("2,4")) return "2,4 GHz";
        return raw.Trim();
    }

    private static string InferBandFromChannelOrRadio(string channel, string radio)
    {
        if (int.TryParse(channel.Trim(), out int ch))
        {
            if (ch is >= 1 and <= 14) return "2,4 GHz";
            if (ch >= 32) return "5 GHz";
        }

        var r = (radio ?? string.Empty).ToLowerInvariant();
        if (r.Contains("802.11ac") || r.Contains("802.11a")) return "5 GHz";
        if (r.Contains("802.11b") || r.Contains("802.11g")) return "2,4 GHz";
        if (r.Contains("802.11ax") || r.Contains("802.11be")) return "5 GHz";
        return string.Empty;
    }

    private static string ShortenAuthLabel(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Otwarta";
        var v = raw.Trim();
        if (v.Contains("WPA3", StringComparison.OrdinalIgnoreCase)) return "WPA3";
        if (v.Contains("WPA2", StringComparison.OrdinalIgnoreCase)) return "WPA2";
        if (v.Contains("WPA", StringComparison.OrdinalIgnoreCase)) return "WPA";
        if (v.Contains("Open", StringComparison.OrdinalIgnoreCase) || v.Contains("Otwart", StringComparison.OrdinalIgnoreCase)) return "Otwarta";
        return v;
    }

    private static string FirstNonEmptyLine(string text)
    {
        foreach (var line in (text ?? string.Empty).Split('\n'))
        {
            var trimmed = line.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed)) return trimmed;
        }
        return string.Empty;
    }

    public static string FormatSpeed(double kbps)
    {
        if (kbps < 0.05) return "0 KB/s";
        if (kbps >= 1024.0)
        {
            return $"{(kbps / 1024.0).ToString("0.0", new CultureInfo("pl-PL"))} MB/s";
        }
        return $"{Math.Round(kbps).ToString("0", new CultureInfo("pl-PL"))} KB/s";
    }

    public static string FormatLinkSpeed(long mbps)
    {
        if (mbps <= 0) return "—";
        if (mbps >= 1000)
        {
            double gbps = mbps / 1000.0;
            return $"{gbps.ToString(gbps % 1 == 0 ? "0" : "0.0", new CultureInfo("pl-PL"))} Gb/s";
        }
        return $"{mbps} Mb/s";
    }

    public static string BuildTooltip(NetworkStatusSnapshot snap)
    {
        var downTxt = FormatSpeed(snap.DownloadKbps);
        var pingTxt = snap.PingMs >= 0 ? $"{snap.PingMs} ms" : "brak ping";
        var ispSuffix = !string.IsNullOrWhiteSpace(snap.IspName) && snap.IspName != "—" ? $" • {snap.IspName}" : string.Empty;

        return snap.State switch
        {
            "WiFi" => $"Wi-Fi • {(string.IsNullOrWhiteSpace(snap.Ssid) ? snap.InterfaceName : snap.Ssid)} • {snap.SignalPercent}% • {pingTxt} • ↓ {downTxt}{ispSuffix}",
            "Ethernet" => $"Ethernet • {(string.IsNullOrWhiteSpace(snap.InterfaceName) ? "Kabel" : snap.InterfaceName)} • {FormatLinkSpeed(snap.LinkSpeedMbps)} • {pingTxt} • ↓ {downTxt}{ispSuffix}",
            "Vpn" => string.IsNullOrWhiteSpace(snap.UnderlyingConnection)
                ? $"VPN • {(string.IsNullOrWhiteSpace(snap.InterfaceName) ? snap.Ssid : snap.InterfaceName)} • {pingTxt} • ↓ {downTxt}{ispSuffix}"
                : $"VPN ({snap.UnderlyingConnection}) • {pingTxt} • ↓ {downTxt}{ispSuffix}",
            "Connecting" => string.IsNullOrWhiteSpace(snap.Ssid) ? "Łączenie z siecią..." : $"Łączenie z {snap.Ssid}...",
            "Limited" => $"Ograniczony dostęp • {snap.ConnectionType} • Brak internetu",
            _ => "Offline • Brak połączenia z siecią"
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        try { _cts?.Dispose(); } catch { }
        try { _refreshGate.Dispose(); } catch { }
    }

    [GeneratedRegex(@"(\d{1,3})\s*%")]
    private static partial Regex PercentRegex();

    [GeneratedRegex(@"^ssid\s+\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex SsidLineRegex();
}
