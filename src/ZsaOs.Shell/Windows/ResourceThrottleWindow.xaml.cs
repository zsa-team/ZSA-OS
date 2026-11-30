using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class ResourceThrottleWindow : Window
{
    private readonly string _resourceName;
    private readonly string _resourceType;
    private readonly int _durationMs;
    private readonly int _wastedSecondsTotal;
    private readonly Action<int> _onProceed;
    private readonly Action<int> _onOpenPremium;
    private readonly Action? _onEmergencyExit;

    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private readonly DispatcherTimer _safetyTimer;
    private readonly DispatcherTimer _toastTimer;

    private bool _initSent;
    private bool _completed;
    private bool _allowClose;

    public ResourceThrottleWindow(
        string resourceName,
        string resourceType,
        int durationMs,
        int wastedSecondsTotal,
        Action<int> onProceed,
        Action<int> onOpenPremium,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();

        _resourceName = string.IsNullOrWhiteSpace(resourceName) ? "Zasób Systemowy ZSA" : resourceName.Trim();
        _resourceType = string.IsNullOrWhiteSpace(resourceType) ? "PLIK" : resourceType.Trim().ToUpperInvariant();
        _durationMs = Math.Clamp(durationMs, 1500, 15000);
        _wastedSecondsTotal = Math.Max(0, wastedSecondsTotal);
        _onProceed = onProceed;
        _onOpenPremium = onOpenPremium;
        _onEmergencyExit = onEmergencyExit;

        _safetyTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_durationMs + 4000)
        };
        _safetyTimer.Tick += (_, _) =>
        {
            _safetyTimer.Stop();
            CompleteAndProceed(GetElapsedSeconds());
        };

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.6)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            AltF4Toast.Visibility = Visibility.Collapsed;
        };

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose, ShowAltF4BlockedToast);

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _safetyTimer.Start();

        try
        {
            await WebViewHostHelper.InitializeAsync(
                ThrottleWebView,
                "throttle/index.html",
                OnBridgeMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    _initSent = true;
                    WebViewHostHelper.PostMessage(ThrottleWebView, "throttle_init", new
                    {
                        resourceName = _resourceName,
                        resourceType = _resourceType,
                        durationMs = _durationMs,
                        wastedSecondsTotal = _wastedSecondsTotal
                    });
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Throttle", "Nie udało się załadować okna ZSA SpeedThrottle — uruchamiam zasób bezpośrednio.", ex);
            CompleteAndProceed(GetElapsedSeconds());
        }
    }

    private void OnBridgeMessage(BridgeIncomingMessage msg)
    {
        Dispatcher.Invoke(() =>
        {
            if (msg.Type == "throttle_proceed")
            {
                if (!_initSent && (DateTime.UtcNow - _startedUtc).TotalMilliseconds < _durationMs * 0.5)
                {
                    return;
                }

                int elapsedMs = WebViewHostHelper.GetInt(msg.Payload, "elapsedMs", _durationMs);
                int elapsedSec = Math.Max(1, (int)Math.Round(elapsedMs / 1000.0));
                CompleteAndProceed(elapsedSec);
            }
            else if (msg.Type == "throttle_open_premium")
            {
                CompleteAndOpenPremium(GetElapsedSeconds());
            }
        });
    }

    private int GetElapsedSeconds()
    {
        return Math.Max(1, (int)Math.Round((DateTime.UtcNow - _startedUtc).TotalSeconds));
    }

    private void CompleteAndProceed(int elapsedSec)
    {
        if (_completed) return;
        _completed = true;
        _allowClose = true;
        _safetyTimer.Stop();
        Close();
        _onProceed(elapsedSec);
    }

    private void CompleteAndOpenPremium(int elapsedSec)
    {
        if (_completed) return;
        _completed = true;
        _allowClose = true;
        _safetyTimer.Stop();
        Close();
        _onOpenPremium(elapsedSec);
    }

    private void ShowAltF4BlockedToast()
    {
        Dispatcher.BeginInvoke(() =>
        {
            AltF4ToastText.Text = WindowLockHelper.DefaultBlockedToastMessage;
            AltF4Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
        {
            e.Handled = true;
            _completed = true;
            _allowClose = true;
            _safetyTimer.Stop();
            _onEmergencyExit?.Invoke();
            Close();
        }
    }

    public void ForceClose()
    {
        _completed = true;
        _allowClose = true;
        _safetyTimer.Stop();
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            ShowAltF4BlockedToast();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _safetyTimer.Stop();
        _toastTimer.Stop();
        try { ThrottleWebView.Dispose(); } catch { }
    }
}
