using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public partial class NetworkFlyoutWindow : Window
{
    private static readonly SolidColorBrush AmberBrush = new(Color.FromRgb(0xD9, 0x77, 0x06));
    private static readonly SolidColorBrush AmberBgBrush = new(Color.FromRgb(0xFE, 0xF3, 0xC7));

    private readonly NetworkMonitorService _monitor;
    private readonly Action<string>? _onPlaySound;
    private readonly Action<string, string, string>? _onRecordNotification;

    private NetworkStatusSnapshot _latestSnapshot;
    private bool _actionBusy;
    private bool _suppressAutoClose;
    private int _animGen;
    private bool _isHiding;
    private volatile bool _isClosed;
    private volatile bool _isFlyoutVisible;

    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;
    public bool IsHiding => _isHiding;

    public NetworkFlyoutWindow(
        NetworkMonitorService monitor,
        Action<string>? onPlaySound = null,
        Action<string, string, string>? onRecordNotification = null)
    {
        InitializeComponent();

        _monitor = monitor;
        _onPlaySound = onPlaySound;
        _onRecordNotification = onRecordNotification;
        _latestSnapshot = _monitor.LatestSnapshot;

        _monitor.StatusChanged += OnMonitorStatusChanged;

        SizeChanged += (_, _) =>
        {
            if (IsVisible)
            {
                RenderSparkline(_latestSnapshot);
                PositionBottomRight();
            }
        };

        Deactivated += (_, _) =>
        {
            if (_suppressAutoClose) return;
            HideAnimated();
        };

        Closed += (_, _) =>
        {
            _isClosed = true;
            _isFlyoutVisible = false;
            _animGen++;
            _monitor.StatusChanged -= OnMonitorStatusChanged;
            _monitor.SetFlyoutVisible(false);
        };
    }

    public void ApplyTheme(ZsaStateSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ApplyTheme(snapshot));
            return;
        }

        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
        RenderSnapshot(_latestSnapshot);
    }

    public void ShowFlyout(ZsaStateSnapshot stateSnapshot)
    {
        ZsaOs.Indeks.IndeksPalette.Apply(this, stateSnapshot.ActiveTheme, stateSnapshot.IsPremium);
        _latestSnapshot = _monitor.LatestSnapshot;
        RenderSnapshot(_latestSnapshot);

        _monitor.SetFlyoutVisible(true);

        UpdateLayout();
        PositionBottomRight();

        bool wasHiding = _isHiding;
        _isHiding = false;
        _animGen++;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1;
        FlyoutSlideTransform.Y = 0;

        if (!IsVisible || wasHiding)
        {
            if (!IsVisible)
            {
                Show();
            }
            PlayShowAnimation();
        }
        else
        {
            PositionBottomRight();
        }

        _isFlyoutVisible = true;
        Activate();
        RenderSparkline(_latestSnapshot);
    }

    public void HideFlyout()
    {
        _monitor.SetFlyoutVisible(false);
        HideAnimated();
    }

    public void HideAnimated()
    {
        if (_isClosed || !IsVisible || _isHiding) return;
        _isFlyoutVisible = false;
        LastHiddenUtc = DateTime.UtcNow;
        _monitor.SetFlyoutVisible(false);

        int gen = ++_animGen;
        if (!ZsaOs.Indeks.WindowMotion.Enabled)
        {
            BeginAnimation(OpacityProperty, null);
            FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            FlyoutSlideTransform.Y = 0;
            Hide();
            return;
        }

        _isHiding = true;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);

        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(130);
        var fadeOut = new DoubleAnimation(Opacity, 0, duration) { EasingFunction = ease };
        var slideDown = new DoubleAnimation(FlyoutSlideTransform.Y, 10, duration) { EasingFunction = ease };

        fadeOut.Completed += (_, _) =>
        {
            if (_isClosed || gen != _animGen) return;
            _isHiding = false;
            BeginAnimation(OpacityProperty, null);
            FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            FlyoutSlideTransform.Y = 0;
            Hide();
        };

        BeginAnimation(OpacityProperty, fadeOut);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, slideDown);
    }

    private void OnMonitorStatusChanged(NetworkStatusSnapshot snapshot)
    {
        _latestSnapshot = snapshot;
        if (_isClosed || !_isFlyoutVisible || Dispatcher.HasShutdownStarted) return;

        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed || !IsVisible) return;
            RenderSnapshot(snapshot);
        });
    }

    private void RenderSnapshot(NetworkStatusSnapshot snap)
    {
        var blueBrush = (Brush)FindResource("IndeksBlue");
        var tintBrush = (Brush)FindResource("IndeksTint");
        var mutedBrush = (Brush)FindResource("IndeksMuted");
        var ruleBrush = (Brush)FindResource("IndeksRule");
        var paperBrush = (Brush)FindResource("IndeksPaper");

        switch (snap.State)
        {
            case "Ethernet":
            case "WiFi":
            case "Vpn":
                TxtStatusBadge.Text = snap.State == "Vpn" ? "VPN ONLINE" : "ONLINE";
                TxtStatusBadge.Foreground = blueBrush;
                StatusPillBorder.Background = tintBrush;
                StatusPillBorder.BorderBrush = blueBrush;
                ActiveAccentBar.Background = blueBrush;
                break;

            case "Connecting":
                TxtStatusBadge.Text = "ŁĄCZENIE...";
                TxtStatusBadge.Foreground = blueBrush;
                StatusPillBorder.Background = tintBrush;
                StatusPillBorder.BorderBrush = blueBrush;
                ActiveAccentBar.Background = blueBrush;
                break;

            case "Limited":
                TxtStatusBadge.Text = "OGRANICZONA";
                TxtStatusBadge.Foreground = AmberBrush;
                StatusPillBorder.Background = AmberBgBrush;
                StatusPillBorder.BorderBrush = AmberBrush;
                ActiveAccentBar.Background = AmberBrush;
                break;

            default:
                TxtStatusBadge.Text = "OFFLINE";
                TxtStatusBadge.Foreground = mutedBrush;
                StatusPillBorder.Background = paperBrush;
                StatusPillBorder.BorderBrush = ruleBrush;
                ActiveAccentBar.Background = mutedBrush;
                break;
        }

        string primaryLabel = snap.State switch
        {
            "WiFi" => string.IsNullOrWhiteSpace(snap.Ssid) ? "Wi-Fi" : $"Wi-Fi • {snap.Ssid}",
            "Ethernet" => "Ethernet (Połączenie kablowe)",
            "Vpn" => string.IsNullOrWhiteSpace(snap.InterfaceName) ? "Tunel VPN" : $"VPN • {snap.InterfaceName}",
            "Connecting" => string.IsNullOrWhiteSpace(snap.Ssid) ? "Łączenie z siecią..." : $"Łączenie • {snap.Ssid}",
            "Limited" => $"{snap.ConnectionType} • Brak dostępu do Internetu",
            _ => "Brak połączenia z siecią"
        };

        TxtActiveTitle.Text = primaryLabel;
        TxtActiveSubtitle.Text = string.IsNullOrWhiteSpace(snap.InterfaceName)
            ? "Sprawdź kabel sieciowy lub kartę Wi-Fi"
            : snap.State == "Ethernet" && !string.IsNullOrWhiteSpace(snap.Ssid)
                ? $"{snap.InterfaceName} • {snap.Ssid}"
                : snap.InterfaceName;

        bool canDisconnectWifi = snap.HasWifiAdapter &&
                                 (snap.State == "WiFi" || (snap.State == "Limited" && snap.ConnectionType == "Wi-Fi"));
        BtnDisconnectActive.Visibility = canDisconnectWifi ? Visibility.Visible : Visibility.Collapsed;

        // 4 KPI metrics
        TxtMetricSignal.Text = snap.State == "Offline"
            ? "0%"
            : snap.State == "Ethernet"
                ? "100%"
                : $"{snap.SignalPercent}%";

        TxtMetricPing.Text = snap.PingMs >= 0 ? $"{snap.PingMs} ms" : "—";
        TxtMetricLink.Text = NetworkMonitorService.FormatLinkSpeed(snap.LinkSpeedMbps);
        TxtMetricBand.Text = snap.State switch
        {
            "WiFi" => string.IsNullOrWhiteSpace(snap.WifiBand) ? "Wi-Fi" : snap.WifiBand,
            "Ethernet" => "RJ-45",
            "Vpn" => "Tunel",
            "Connecting" => "Skany",
            "Limited" => "LAN",
            _ => "Brak"
        };

        // Throughput readouts + sparkline
        TxtLiveDown.Text = $"↓ {NetworkMonitorService.FormatSpeed(snap.DownloadKbps)}";
        TxtLiveUp.Text = $"↑ {NetworkMonitorService.FormatSpeed(snap.UploadKbps)}";
        RenderSparkline(snap);

        // IP details
        TxtIpv4.Text = string.IsNullOrWhiteSpace(snap.Ipv4Address) ? "—" : snap.Ipv4Address;
        TxtGateway.Text = string.IsNullOrWhiteSpace(snap.Gateway) ? "—" : snap.Gateway;
        TxtDns.Text = string.IsNullOrWhiteSpace(snap.DnsServer) ? "—" : snap.DnsServer;

        // Nearby Wi-Fi list
        BuildWifiList(snap);
    }

    private void RenderSparkline(NetworkStatusSnapshot snap)
    {
        double w = SparklineCanvas.ActualWidth > 40 ? SparklineCanvas.ActualWidth : 340;
        double h = SparklineCanvas.ActualHeight > 20 ? SparklineCanvas.ActualHeight : 64;

        GridLineTop.X2 = w;
        GridLineMid.X2 = w;
        GridLineBot.X2 = w;
        GridLineTop.Y1 = GridLineTop.Y2 = h * 0.25;
        GridLineMid.Y1 = GridLineMid.Y2 = h * 0.50;
        GridLineBot.Y1 = GridLineBot.Y2 = h * 0.75;

        var down = snap.DownHistory;
        var up = snap.UpHistory;
        int count = Math.Max(down.Count, up.Count);
        if (count < 2)
        {
            DownPolyline.Points.Clear();
            UpPolyline.Points.Clear();
            DownAreaPolygon.Points.Clear();
            return;
        }

        double peak = 64.0;
        for (int i = 0; i < down.Count; i++)
        {
            if (down[i] > peak) peak = down[i];
        }
        for (int i = 0; i < up.Count; i++)
        {
            if (up[i] > peak) peak = up[i];
        }
        // Round scale cleanly up so lines have breathing room
        double maxScale = peak * 1.18;
        TxtGraphScale.Text = $"• skala {NetworkMonitorService.FormatSpeed(maxScale)}";

        var downPts = new PointCollection(count);
        var upPts = new PointCollection(count);
        var areaPts = new PointCollection(count + 2);

        double padTop = 5;
        double padBottom = 3;
        double usableH = Math.Max(10, h - padTop - padBottom);
        double stepX = w / Math.Max(1, count - 1);

        areaPts.Add(new Point(0, h));

        for (int i = 0; i < count; i++)
        {
            double x = i * stepX;
            double dVal = i < down.Count ? down[i] : 0;
            double uVal = i < up.Count ? up[i] : 0;

            double dy = padTop + usableH * (1.0 - Math.Clamp(dVal / maxScale, 0, 1));
            double uy = padTop + usableH * (1.0 - Math.Clamp(uVal / maxScale, 0, 1));

            downPts.Add(new Point(x, dy));
            areaPts.Add(new Point(x, dy));
            upPts.Add(new Point(x, uy));
        }

        areaPts.Add(new Point(w, h));

        DownPolyline.Points = downPts;
        DownAreaPolygon.Points = areaPts;
        UpPolyline.Points = upPts;
    }

    private void BuildWifiList(NetworkStatusSnapshot snap)
    {
        WifiListPanel.Children.Clear();

        var networks = snap.NearbyWifiNetworks;
        TxtWifiCount.Text = networks.Count == 1 ? "1 sieć" : $"{networks.Count} sieci";

        var paperBrush = (Brush)FindResource("IndeksPaper");
        var ruleBrush = (Brush)FindResource("IndeksRule");
        var inkBrush = (Brush)FindResource("IndeksInk");
        var mutedBrush = (Brush)FindResource("IndeksMuted");
        var blueBrush = (Brush)FindResource("IndeksBlue");
        var tintBrush = (Brush)FindResource("IndeksTint");

        if (!snap.HasWifiAdapter)
        {
            WifiListPanel.Children.Add(new TextBlock
            {
                Text = "Brak karty Wi-Fi na tym komputerze (aktywne połączenie przewodowe).",
                Foreground = mutedBrush,
                FontSize = 10.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(6, 10, 6, 10),
                TextAlignment = TextAlignment.Center
            });
            return;
        }

        if (networks.Count == 0)
        {
            WifiListPanel.Children.Add(new TextBlock
            {
                Text = "Nie wykryto sieci Wi-Fi w pobliżu. Kliknij „Odśwież”, aby przeskanować ponownie.",
                Foreground = mutedBrush,
                FontSize = 10.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(6, 10, 6, 10),
                TextAlignment = TextAlignment.Center
            });
            return;
        }

        foreach (var net in networks)
        {
            var rowBorder = new Border
            {
                Background = net.IsConnected ? tintBrush : paperBrush,
                BorderBrush = net.IsConnected ? blueBrush : ruleBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 4)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Angular 4-bar signal icon
            var signalCanvas = BuildSignalBarsGlyph(net.SignalPercent, net.IsConnected ? blueBrush : inkBrush, mutedBrush);
            signalCanvas.Margin = new Thickness(0, 0, 9, 0);
            signalCanvas.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(signalCanvas, 0);
            grid.Children.Add(signalCanvas);

            // SSID + metadata
            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            infoStack.Children.Add(new TextBlock
            {
                Text = net.Ssid,
                Foreground = inkBrush,
                FontSize = 11.4,
                FontWeight = net.IsConnected ? FontWeights.Bold : FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var metaParts = new List<string> { $"{net.SignalPercent}%" };
            if (!string.IsNullOrWhiteSpace(net.Band)) metaParts.Add(net.Band);
            if (!string.IsNullOrWhiteSpace(net.Authentication)) metaParts.Add(net.Authentication);
            if (net.IsConnected) metaParts.Add("Połączono");
            else if (net.HasProfile) metaParts.Add("Zapisana");

            infoStack.Children.Add(new TextBlock
            {
                Text = string.Join(" • ", metaParts),
                Foreground = net.IsConnected ? blueBrush : mutedBrush,
                FontSize = 9.8,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            // Connect / Disconnect button
            var btn = new Button
            {
                Content = net.IsConnected ? "Rozłącz" : "Połącz",
                Style = (Style)FindResource(net.IsConnected ? "NetSmallButton" : "NetPrimarySmallButton"),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = !_actionBusy,
                Tag = net.Ssid
            };

            if (net.IsConnected)
            {
                btn.Click += OnDisconnectWifiClick;
            }
            else
            {
                btn.Click += OnConnectWifiItemClick;
            }

            Grid.SetColumn(btn, 2);
            grid.Children.Add(btn);

            rowBorder.Child = grid;
            WifiListPanel.Children.Add(rowBorder);
        }
    }

    private static Canvas BuildSignalBarsGlyph(int signalPercent, Brush litBrush, Brush dimBrush)
    {
        var canvas = new Canvas { Width = 16, Height = 13 };
        int litBars = signalPercent >= 75 ? 4
            : signalPercent >= 50 ? 3
            : signalPercent >= 25 ? 2
            : signalPercent > 0 ? 1 : 0;

        double[] heights = [3.5, 6.2, 9.2, 12.2];
        for (int i = 0; i < 4; i++)
        {
            var rect = new Rectangle
            {
                Width = 2.6,
                Height = heights[i],
                Fill = i < litBars ? litBrush : dimBrush,
                Opacity = i < litBars ? 1.0 : 0.28
            };
            Canvas.SetLeft(rect, i * 4.2);
            Canvas.SetTop(rect, 13 - heights[i]);
            canvas.Children.Add(rect);
        }

        return canvas;
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        if (_actionBusy) return;
        SetBusy(true);
        try
        {
            _onPlaySound?.Invoke("coin");
            var updated = await _monitor.RefreshNowAsync(scanNearbyWifi: true);
            if (_isClosed) return;
            _latestSnapshot = updated;
            RenderSnapshot(updated);
            ShowFeedback("Odświeżono stan sieci oraz listę pobliskich sieci Wi-Fi.", null, isError: false);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowFeedback($"Błąd odświeżania sieci: {ex.Message}", null, isError: true);
        }
        finally
        {
            if (!_isClosed) SetBusy(false);
        }
    }

    private async void OnConnectWifiItemClick(object sender, RoutedEventArgs e)
    {
        if (_actionBusy) return;
        if (sender is not Button btn || btn.Tag is not string ssid || string.IsNullOrWhiteSpace(ssid)) return;

        SetBusy(true);
        ShowFeedback($"Łączenie z siecią „{ssid}”...", null, isError: false);
        try
        {
            var (ok, msg) = await _monitor.ConnectWifiAsync(ssid);
            if (_isClosed) return;
            _onPlaySound?.Invoke(ok ? "pass" : "fail");
            ShowFeedback(msg, null, isError: !ok);
            if (ok)
            {
                _onRecordNotification?.Invoke("SIEĆ", "Połączenie Wi-Fi", msg);
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowFeedback($"Błąd połączenia Wi-Fi: {ex.Message}", null, isError: true);
        }
        finally
        {
            if (!_isClosed) SetBusy(false);
        }
    }

    private async void OnDisconnectWifiClick(object sender, RoutedEventArgs e)
    {
        if (_actionBusy) return;
        SetBusy(true);
        try
        {
            var (ok, msg) = await _monitor.DisconnectWifiAsync();
            if (_isClosed) return;
            _onPlaySound?.Invoke(ok ? "coin" : "fail");
            ShowFeedback(msg, null, isError: !ok);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowFeedback($"Błąd rozłączania Wi-Fi: {ex.Message}", null, isError: true);
        }
        finally
        {
            if (!_isClosed) SetBusy(false);
        }
    }

    private async void OnFlushDnsClick(object sender, RoutedEventArgs e)
    {
        if (_actionBusy) return;
        SetBusy(true);
        ShowFeedback("Czyszczenie pamięci podręcznej DNS...", null, isError: false);
        try
        {
            var (ok, msg) = await _monitor.FlushDnsAsync();
            if (_isClosed) return;
            _onPlaySound?.Invoke(ok ? "pass" : "fail");
            ShowFeedback(msg, null, isError: !ok);
            if (ok)
            {
                _onRecordNotification?.Invoke("SIEĆ", "Wyczyszczono DNS", msg);
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowFeedback($"Błąd czyszczenia DNS: {ex.Message}", null, isError: true);
        }
        finally
        {
            if (!_isClosed) SetBusy(false);
        }
    }

    private async void OnDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        if (_actionBusy) return;
        SetBusy(true);
        ShowFeedback("Trwa diagnostyka sieci (IPv4, Brama, DNS, 1.1.1.1, Chmura ZSA)...", null, isError: false);
        try
        {
            var res = await _monitor.RunDiagnosticsAsync();
            if (_isClosed) return;
            _onPlaySound?.Invoke(res.Success ? "pass" : "fail");
            ShowFeedback(res.Summary, string.Join(Environment.NewLine, res.Steps), isError: !res.Success);
            _onRecordNotification?.Invoke("SIEĆ", "Diagnostyka sieci", res.Summary);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowFeedback($"Błąd diagnostyki sieci: {ex.Message}", null, isError: true);
        }
        finally
        {
            if (!_isClosed) SetBusy(false);
        }
    }

    private void OnCopyIpv4Click(object sender, MouseButtonEventArgs e)
    {
        var ip = _latestSnapshot.Ipv4Address;
        if (string.IsNullOrWhiteSpace(ip) || ip == "—") return;

        try
        {
            Clipboard.SetText(ip);
            _onPlaySound?.Invoke("coin");
            ShowFeedback($"Skopiowano adres IPv4: {ip}", null, isError: false);
        }
        catch
        {
            // Ignore clipboard contention
        }
    }

    private void OnDismissFeedbackClick(object sender, RoutedEventArgs e)
    {
        FeedbackDrawer.Visibility = Visibility.Collapsed;
        UpdateLayout();
        PositionBottomRight();
    }

    private void ShowFeedback(string summary, string? details, bool isError)
    {
        TxtFeedbackSummary.Text = summary;
        if (!string.IsNullOrWhiteSpace(details))
        {
            TxtFeedbackDetails.Text = details;
            TxtFeedbackDetails.Visibility = Visibility.Visible;
        }
        else
        {
            TxtFeedbackDetails.Text = string.Empty;
            TxtFeedbackDetails.Visibility = Visibility.Collapsed;
        }

        FeedbackDrawer.BorderBrush = isError ? AmberBrush : (Brush)FindResource("IndeksBlue");
        FeedbackDrawer.Visibility = Visibility.Visible;
        UpdateLayout();
        PositionBottomRight();
    }

    private void SetBusy(bool busy)
    {
        _actionBusy = busy;
        _suppressAutoClose = busy;
        BtnRefresh.IsEnabled = !busy;
        BtnDiagnostics.IsEnabled = !busy;
        BtnFlushDns.IsEnabled = !busy;
        BtnDisconnectActive.IsEnabled = !busy;
        BuildWifiList(_latestSnapshot);
    }

    private void PositionBottomRight()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        double safeBottom = Math.Min(wa.Bottom, SystemParameters.PrimaryScreenHeight - 48.0);
        double actualH = ActualHeight > 20 ? ActualHeight : 500;
        Left = Math.Max(wa.Left + 8, Math.Min(wa.Right, SystemParameters.PrimaryScreenWidth) - Width - 10);
        Top = Math.Max(wa.Top + 8, safeBottom - actualH - 12);
        Topmost = true;
    }

    private void PlayShowAnimation()
    {
        _isHiding = false;
        _animGen++;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1;
        FlyoutSlideTransform.Y = 0;
        if (!ZsaOs.Indeks.WindowMotion.Enabled) return;

        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(190);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, duration) { EasingFunction = ease });
    }
}
