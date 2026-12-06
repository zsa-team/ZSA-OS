using System.ComponentModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ZsaOs.Core.Models;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public partial class TvWallpaperWindow : Window
{
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private readonly Action<BridgeIncomingMessage> _onBridgeMessage;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly DispatcherTimer _bottomKeepTimer;
    private readonly DispatcherTimer _workerWCursorTimer;

    private WebView2 _activeWebView;
    private HwndSource? _hwndSource;
    private DesktopIconsService? _desktopIcons;
    private bool _ownsDesktopIcons;
    private IncognitoDesktopService? _incognitoService;
    private bool _allowKeyboardActivation;
    private string _currentMode = "borderless";
    private IntPtr _attachedHostHwnd = IntPtr.Zero;
    private bool _isBorderlessActive;
    private bool _isWindowsDesktopMode;
    private bool _canvasPaused;
    private bool _weakPcMode;
    private bool _pendingDesktopReveal;
    private bool _ready;
    private bool _modeAppliedAfterLoad;
    private bool _isClosed;
    private bool _allowClose;
    private bool _isRecovering;
    private int _recoveryAttempts;
    private double _lastCursorX = double.NaN;
    private double _lastCursorY = double.NaN;

    public bool IsBrokenOrClosed => _isClosed || !IsLoaded;

    public TvWallpaperWindow(Action<BridgeIncomingMessage> onBridgeMessage, Func<ZsaStateSnapshot> getSnapshot)
    {
        InitializeComponent();
        _activeWebView = WebView;
        _onBridgeMessage = onBridgeMessage;
        _getSnapshot = getSnapshot;
        _currentMode = NormalizeMode(_getSnapshot().Settings.WallpaperMode);

        // Initialize default DesktopIconsService so Pulpit icons work immediately;
        // ShellCoordinator may replace it with shared services via AttachDesktopServices(...)
        _desktopIcons = new DesktopIconsService();
        _ownsDesktopIcons = true;
        _desktopIcons.IconsChanged += OnDesktopIconsChanged;

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = Math.Max(400, SystemParameters.PrimaryScreenHeight - 48);

        _bottomKeepTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(2500)
        };
        _bottomKeepTimer.Tick += (_, _) =>
        {
            if (_isBorderlessActive && IsVisible && !_isClosed)
            {
                SendToBottom();
            }
        };

        _workerWCursorTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(33) // ~30fps cursor relay for WorkerW mode behind Windows icons
        };
        _workerWCursorTimer.Tick += (_, _) => PollCursorForWorkerW();

        // Keep window unobtrusive while WebView2 boots, then finalize mode AFTER WebView2 initializes
        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);
        Closing += (_, e) =>
        {
            if (!_allowClose) e.Cancel = true;
        };
        SourceInitialized += (_, _) => PreparePreInitStyles();
        Loaded += async (_, _) => await InitWebViewAsync(_activeWebView);
        Closed += (_, _) =>
        {
            _isClosed = true;
            _bottomKeepTimer.Stop();
            _workerWCursorTimer.Stop();
            DetachDesktopServices();
            if (_hwndSource is not null)
            {
                _hwndSource.RemoveHook(WallpaperWndProc);
                _hwndSource = null;
            }
        };
    }

    public void AttachDesktopServices(DesktopIconsService iconsService, IncognitoDesktopService? incognitoService = null)
    {
        DetachDesktopServices();

        _desktopIcons = iconsService;
        _ownsDesktopIcons = false;
        _desktopIcons.IconsChanged += OnDesktopIconsChanged;

        _incognitoService = incognitoService;
        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged += OnIncognitoStateChanged;
        }

        if (_ready && !_isClosed)
        {
            PushDesktopIcons(_desktopIcons.GetIcons());
            PushIncognitoState(_incognitoService?.IsIncognitoActive == true);
        }
    }

    public void PushIncognitoState(bool active)
    {
        if (!_ready || _isClosed) return;
        WebViewHostHelper.PostMessage(_activeWebView, "incognito_state", new { active });
    }

    public void PushDesktopIcons(IReadOnlyList<DesktopIconItem> icons)
    {
        if (!_ready || _isClosed) return;
        WebViewHostHelper.PostMessage(_activeWebView, "desktop_icons_update", new
        {
            isIncognito = _desktopIcons?.IsIncognitoMode == true,
            items = icons
        });
    }

    public void SetCanvasPaused(bool paused)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetCanvasPaused(paused));
            return;
        }

        if (_canvasPaused == paused) return;
        _canvasPaused = paused;
        PushWallpaperPerf();
    }

    public void SetWeakPcMode(bool weakPc)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetWeakPcMode(weakPc));
            return;
        }

        if (_weakPcMode == weakPc) return;
        _weakPcMode = weakPc;
        PushWallpaperPerf();
    }

    public void PlayDesktopRevealAnimation()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(PlayDesktopRevealAnimation);
            return;
        }

        if (_isClosed) return;

        // If wallpaper was pre-warmed behind BootExamWindow, ensure canvas is active and window is visible
        if (_canvasPaused)
        {
            _canvasPaused = false;
            if (_ready)
            {
                PushWallpaperPerf();
            }
        }

        if (!IsVisible && !_isWindowsDesktopMode)
        {
            Show();
        }

        if (_isBorderlessActive && IsVisible)
        {
            SendToBottom();
        }

        if (!_ready)
        {
            _pendingDesktopReveal = true;
            return;
        }

        _pendingDesktopReveal = false;
        WebViewHostHelper.PostMessage(_activeWebView, "desktop_reveal", new
        {
            timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            replay = true
        });
    }

    private void PushWallpaperPerf()
    {
        if (!_ready || _isClosed) return;
        WebViewHostHelper.PostMessage(_activeWebView, "wallpaper_perf", new
        {
            paused = _canvasPaused,
            weakPc = _weakPcMode
        });
    }

    private void DetachDesktopServices()
    {
        if (_desktopIcons is not null)
        {
            _desktopIcons.IconsChanged -= OnDesktopIconsChanged;
            if (_ownsDesktopIcons)
            {
                _desktopIcons.Dispose();
            }
            _desktopIcons = null;
            _ownsDesktopIcons = false;
        }

        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged -= OnIncognitoStateChanged;
            _incognitoService = null;
        }
    }

    private void OnDesktopIconsChanged(IReadOnlyList<DesktopIconItem> icons)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() => PushDesktopIcons(icons));
    }

    private void OnIncognitoStateChanged(bool active)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            PushIncognitoState(active);
            if (_desktopIcons is not null)
            {
                PushDesktopIcons(_desktopIcons.GetIcons());
            }
        });
    }

    private void HandleIncomingBridgeMessage(BridgeIncomingMessage msg)
    {
        if (TryHandleDesktopMessage(msg))
        {
            return;
        }
        _onBridgeMessage(msg);
    }

    private bool TryHandleDesktopMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "desktop_get_icons":
            case "desktop_refresh":
                if (_desktopIcons is not null)
                {
                    int maxRows = WebViewHostHelper.GetInt(msg.Payload, "maxRows", 8);
                    PushDesktopIcons(_desktopIcons.GetIcons(maxRows));
                    PushIncognitoState(_incognitoService?.IsIncognitoActive == true);
                }
                return true;

            case "desktop_open_item":
            {
                string path = WebViewHostHelper.GetString(msg.Payload, "path");
                _desktopIcons?.OpenItem(path);
                return true;
            }

            case "desktop_rename_item":
            {
                string path = WebViewHostHelper.GetString(msg.Payload, "path");
                string newName = WebViewHostHelper.GetString(msg.Payload, "newName");
                _desktopIcons?.RenameItem(path, newName);
                return true;
            }

            case "desktop_create_folder":
            {
                int col = WebViewHostHelper.GetInt(msg.Payload, "col", -1);
                int row = WebViewHostHelper.GetInt(msg.Payload, "row", -1);
                string? createdPath = _desktopIcons?.CreateNewFolder(col >= 0 ? col : null, row >= 0 ? row : null);
                if (!string.IsNullOrWhiteSpace(createdPath) && _ready && !_isClosed)
                {
                    WebViewHostHelper.PostMessage(_activeWebView, "desktop_folder_created", new { path = createdPath });
                }
                return true;
            }

            case "desktop_delete_items":
            {
                if (_desktopIcons is not null &&
                    msg.Payload.ValueKind == JsonValueKind.Object &&
                    msg.Payload.TryGetProperty("paths", out var pathsProp) &&
                    pathsProp.ValueKind == JsonValueKind.Array)
                {
                    var paths = new List<string>();
                    foreach (var el in pathsProp.EnumerateArray())
                    {
                        if (el.ValueKind == JsonValueKind.String)
                        {
                            var p = el.GetString();
                            if (!string.IsNullOrWhiteSpace(p)) paths.Add(p);
                        }
                    }
                    _desktopIcons.DeleteItems(paths);
                }
                return true;
            }

            case "desktop_move_items":
            {
                if (_desktopIcons is not null &&
                    msg.Payload.ValueKind == JsonValueKind.Object &&
                    msg.Payload.TryGetProperty("moves", out var movesProp) &&
                    movesProp.ValueKind == JsonValueKind.Array)
                {
                    var moves = new List<(string FullPath, int Col, int Row)>();
                    foreach (var el in movesProp.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.Object) continue;
                        string path = WebViewHostHelper.GetString(el, "path");
                        int col = WebViewHostHelper.GetInt(el, "col", -1);
                        int row = WebViewHostHelper.GetInt(el, "row", -1);
                        if (!string.IsNullOrWhiteSpace(path) && col >= 0 && row >= 0)
                        {
                            moves.Add((path, col, row));
                        }
                    }
                    if (moves.Count > 0)
                    {
                        _desktopIcons.UpdateItemPositions(moves);
                    }
                }
                return true;
            }

            case "desktop_rename_focus":
            {
                _allowKeyboardActivation = WebViewHostHelper.GetBool(msg.Payload, "active", false);
                if (_allowKeyboardActivation && _isBorderlessActive)
                {
                    var hwnd = new WindowInteropHelper(this).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
                        ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle & ~ShellWin32.WS_EX_NOACTIVATE);
                        Activate();
                    }
                }
                else if (!_allowKeyboardActivation && _isBorderlessActive)
                {
                    var hwnd = new WindowInteropHelper(this).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
                        ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle | ShellWin32.WS_EX_NOACTIVATE);
                        SendToBottom();
                    }
                }
                return true;
            }

            case "desktop_exit_incognito":
            {
                // Always route through ShellCoordinator so TaskViewWindow & Incognito Browser close cleanly before wipe
                _onBridgeMessage(msg);
                return true;
            }

            default:
                return false;
        }
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private IntPtr WallpaperWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE &&
            !_allowKeyboardActivation &&
            !string.Equals(_currentMode, "window", StringComparison.OrdinalIgnoreCase))
        {
            handled = true;
            return (IntPtr)MA_NOACTIVATE;
        }
        return IntPtr.Zero;
    }

    private void PreparePreInitStyles()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WallpaperWndProc);

            if (!string.Equals(_currentMode, "window", StringComparison.OrdinalIgnoreCase))
            {
                var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
                exStyle &= ~ShellWin32.WS_EX_TRANSPARENT;
                long flags = ShellWin32.WS_EX_TOOLWINDOW | ShellWin32.WS_EX_NOACTIVATE;
                ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle | flags);
                SendToBottom();
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TvWallpaper", "Błąd przygotowania stylów okna przed inicjalizacją WebView2.", ex);
        }
    }

    private async Task InitWebViewAsync(WebView2 targetWebView)
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                targetWebView,
                "wallpaper/index.html",
                msg => HandleIncomingBridgeMessage(msg),
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    if (_isClosed) return;
                    _ready = true;
                    _recoveryAttempts = 0;
                    var snapshot = _getSnapshot();
                    PushState(snapshot);
                    WebViewHostHelper.PostMessage(_activeWebView, "windows_mode", new { active = _isWindowsDesktopMode });
                    PushWallpaperPerf();
                    PushIncognitoState(_incognitoService?.IsIncognitoActive == true);
                    if (_desktopIcons is not null)
                    {
                        PushDesktopIcons(_desktopIcons.GetIcons());
                    }

                    if (_pendingDesktopReveal)
                    {
                        _pendingDesktopReveal = false;
                        WebViewHostHelper.PostMessage(_activeWebView, "desktop_reveal", new
                        {
                            timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                        });
                    }

                    if (!_modeAppliedAfterLoad)
                    {
                        _modeAppliedAfterLoad = true;
                        ApplyWallpaperMode(_isWindowsDesktopMode ? "workerw" : snapshot.Settings.WallpaperMode);
                    }
                    else if (_isBorderlessActive)
                    {
                        SendToBottom();
                    }
                });

            if (targetWebView.CoreWebView2 is not null)
            {
                targetWebView.CoreWebView2.ProcessFailed += OnWebViewProcessFailed;
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("TvWallpaper", "Błąd inicjalizacji WebView2 w TvWallpaperWindow.", ex);
            _ = RecoverWebViewAsync(rebuildControl: true);
        }
    }

    private void OnWebViewProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_isClosed) return;

        ZsaLogger.LogError(
            "TvWallpaper",
            $"Awaria lub zawieszenie procesu WebView2 (Kind={e.ProcessFailedKind}, Reason={e.Reason}). Automatyczne odzyskiwanie za 1s.");

        _ready = false;
        bool mustRebuild = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
        _ = RecoverWebViewAsync(rebuildControl: mustRebuild);
    }

    private async Task RecoverWebViewAsync(bool rebuildControl)
    {
        if (_isClosed || _isRecovering) return;
        _isRecovering = true;

        try
        {
            _recoveryAttempts++;
            int delayMs = Math.Min(1000 * _recoveryAttempts, 5000);
            await Task.Delay(delayMs).ConfigureAwait(false);
            if (_isClosed) return;

            await Dispatcher.InvokeAsync(async () =>
            {
                if (_isClosed) return;

                try
                {
                    if (!rebuildControl && _activeWebView.CoreWebView2 is not null)
                    {
                        ZsaLogger.LogInfo("TvWallpaper", "Ponowne ładowanie wallpaper/index.html po awarii renderera WebView2.");
                        _activeWebView.CoreWebView2.Navigate($"https://{WebViewHostHelper.LocalHost}/wallpaper/index.html");
                        return;
                    }
                }
                catch (Exception reloadEx)
                {
                    ZsaLogger.LogWarn("TvWallpaper", "Bezpośrednie przeładowanie WebView2 nie powiodło się — odbudowuję kontrolkę.", reloadEx);
                }

                // Full control rebuild fallback
                try
                {
                    RootGrid.Children.Clear();
                    try
                    {
                        _activeWebView.Dispose();
                    }
                    catch
                    {
                        // Ignore dispose error on crashed WebView2
                    }

                    var freshWebView = new WebView2();
                    _activeWebView = freshWebView;
                    RootGrid.Children.Add(freshWebView);
                    await InitWebViewAsync(freshWebView);
                    ZsaLogger.LogInfo("TvWallpaper", "Odbudowano kontrolkę WebView2 i wznowiono transmisję ZSA 24 TV.");
                }
                catch (Exception rebuildEx)
                {
                    ZsaLogger.LogError("TvWallpaper", "Nie udało się odbudować WebView2 podczas odzyskiwania.", rebuildEx);
                }
            });
        }
        finally
        {
            _isRecovering = false;
        }
    }

    public void ReassertCurrentMode()
    {
        ApplyWallpaperMode(_currentMode);
    }

    /// <summary>
    /// Applies or switches the Live TV wallpaper hosting mode live at runtime ("borderless", "workerw", or "window").
    /// Default mode is "borderless" (100% deadlock-free, click-through, never attaches input queue to explorer.exe).
    /// </summary>
    public void ApplyWallpaperMode(string? requestedMode)
    {
        _currentMode = NormalizeMode(requestedMode);

        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            // Always detach cleanly from any previous WorkerW / Progman parent first
            DetachFromDesktopHost(hwnd);

            if (string.Equals(_currentMode, "window", StringComparison.OrdinalIgnoreCase))
            {
                ApplyFloatingWindowMode(hwnd);
                return;
            }

            if (string.Equals(_currentMode, "workerw", StringComparison.OrdinalIgnoreCase))
            {
                if (TryAttachToDesktopHost(hwnd))
                {
                    return;
                }
            }

            // Default "borderless" OR automatic fallback when WorkerW is invisible/unavailable
            ApplyBorderlessDesktopMode(hwnd);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("TvWallpaper", $"Błąd podczas ustawiania trybu tapety '{_currentMode}'. Przełączam na tryb borderless.", ex);
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                ApplyBorderlessDesktopMode(hwnd);
            }
        }
    }

    private void DetachFromDesktopHost(IntPtr hwnd)
    {
        _bottomKeepTimer.Stop();
        _workerWCursorTimer.Stop();
        _isBorderlessActive = false;

        if (_attachedHostHwnd != IntPtr.Zero)
        {
            Win32Native.SetParent(hwnd, IntPtr.Zero);
            var style = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_STYLE);
            style = (style & ~ShellWin32.WS_CHILD) | ShellWin32.WS_POPUP;
            ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_STYLE, style);
            ShellWin32.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                0,
                0,
                0,
                0,
                ShellWin32.SWP_NOMOVE | ShellWin32.SWP_NOSIZE | ShellWin32.SWP_NOZORDER | ShellWin32.SWP_FRAMECHANGED | ShellWin32.SWP_NOACTIVATE);
            _attachedHostHwnd = IntPtr.Zero;
        }
    }

    private bool TryAttachToDesktopHost(IntPtr hwnd)
    {
        var host = Win32Native.FindDesktopWallpaperHost();
        ZsaLogger.LogInfo("TvWallpaper", $"FindDesktopWallpaperHost: {host.DiagnosticInfo}");

        if (host.HostHwnd == IntPtr.Zero)
        {
            ZsaLogger.LogWarn("TvWallpaper", "Brak widocznego hosta WorkerW/Progman — automatyczny powrót do trybu borderless.");
            return false;
        }

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
        exStyle &= ~ShellWin32.WS_EX_TRANSPARENT;
        ShellWin32.SetWindowLong(
            hwnd,
            ShellWin32.GWL_EXSTYLE,
            exStyle | ShellWin32.WS_EX_TOOLWINDOW | ShellWin32.WS_EX_NOACTIVATE);

        var style = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_STYLE);
        style = (style & ~ShellWin32.WS_POPUP & ~ShellWin32.WS_CAPTION & ~ShellWin32.WS_THICKFRAME) | ShellWin32.WS_CHILD;
        ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_STYLE, style);

        if (Win32Native.SetParent(hwnd, host.HostHwnd) == IntPtr.Zero)
        {
            ZsaLogger.LogWarn("TvWallpaper", $"SetParent do 0x{host.HostHwnd:X} zwrócił 0 — automatyczny powrót do trybu borderless.");
            style = (style & ~ShellWin32.WS_CHILD) | ShellWin32.WS_POPUP;
            ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_STYLE, style);
            return false;
        }

        _attachedHostHwnd = host.HostHwnd;

        var (scaleX, scaleY) = GetDpiScale();
        int pxW = (int)Math.Round(SystemParameters.PrimaryScreenWidth * scaleX);
        int pxH = (int)Math.Round(SystemParameters.PrimaryScreenHeight * scaleY);

        if (host.IsWin11RaisedMode && host.ShellDefViewHwnd != IntPtr.Zero)
        {
            Win32Native.SetWindowPos(
                hwnd,
                host.ShellDefViewHwnd,
                0,
                0,
                pxW,
                pxH,
                Win32Native.SWP_NOACTIVATE | Win32Native.SWP_SHOWWINDOW);
            ZsaLogger.LogInfo("TvWallpaper", $"Podpięto ZSA 24 TV w trybie Win11 Raised za SHELLDLL_DefView (0x{host.ShellDefViewHwnd:X}), {pxW}x{pxH}px.");
        }
        else
        {
            Win32Native.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                0,
                0,
                pxW,
                pxH,
                Win32Native.SWP_NOACTIVATE | Win32Native.SWP_SHOWWINDOW);
            ZsaLogger.LogInfo("TvWallpaper", $"Podpięto ZSA 24 TV w trybie klasycznego WorkerW (0x{host.HostHwnd:X}), {pxW}x{pxH}px.");
        }

        _lastCursorX = double.NaN;
        _lastCursorY = double.NaN;
        _workerWCursorTimer.Start();

        return true;
    }

    private void PollCursorForWorkerW()
    {
        if (_isClosed || !_ready || !IsVisible || _attachedHostHwnd == IntPtr.Zero) return;

        try
        {
            if (!Win32Native.GetCursorPos(out var pt)) return;

            var (scaleX, scaleY) = GetDpiScale();
            double safeScaleX = scaleX > 0.1 ? scaleX : 1.0;
            double safeScaleY = scaleY > 0.1 ? scaleY : 1.0;

            double screenW = SystemParameters.PrimaryScreenWidth;
            double screenH = SystemParameters.PrimaryScreenHeight;
            double x = pt.X / safeScaleX;
            double y = pt.Y / safeScaleY;

            if (x < -1 || y < -1 || x > screenW + 1 || y > screenH + 1)
            {
                return;
            }

            if (!double.IsNaN(_lastCursorX) &&
                Math.Abs(x - _lastCursorX) < 2.0 &&
                Math.Abs(y - _lastCursorY) < 2.0)
            {
                return;
            }

            _lastCursorX = x;
            _lastCursorY = y;

            WebViewHostHelper.PostMessage(_activeWebView, "cursor_move", new
            {
                x = Math.Round(Math.Clamp(x, 0, screenW), 1),
                y = Math.Round(Math.Clamp(y, 0, screenH), 1),
                width = Math.Round(screenW, 1),
                height = Math.Round(screenH, 1)
            });
        }
        catch
        {
            // Ignore transient cursor polling issues
        }
    }

    public void SetWindowsDesktopMode(bool active)
    {
        _isWindowsDesktopMode = active;
        if (_ready && !_isClosed)
        {
            WebViewHostHelper.PostMessage(_activeWebView, "windows_mode", new { active });
        }
    }

    private void ApplyBorderlessDesktopMode(IntPtr hwnd)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        var style = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_STYLE);
        style = (style & ~ShellWin32.WS_CHILD & ~ShellWin32.WS_CAPTION & ~ShellWin32.WS_THICKFRAME) | ShellWin32.WS_POPUP;
        ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_STYLE, style);

        // Non-activating, interactive when desktop is exposed, hidden from Alt+Tab — stays at HWND_BOTTOM
        var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
        exStyle &= ~ShellWin32.WS_EX_TRANSPARENT;
        ShellWin32.SetWindowLong(
            hwnd,
            ShellWin32.GWL_EXSTYLE,
            exStyle | ShellWin32.WS_EX_TOOLWINDOW | ShellWin32.WS_EX_NOACTIVATE);

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = Math.Max(400, SystemParameters.PrimaryScreenHeight - 48);

        _isBorderlessActive = true;
        SendToBottom();
        _bottomKeepTimer.Start();
        ZsaLogger.LogInfo("TvWallpaper", $"Uruchomiono interaktywną tapetę i Pulpit ZSA OS 9.4.1 (HWND_BOTTOM, {Width:0}x{Height:0}).");
    }

    private void ApplyFloatingWindowMode(IntPtr hwnd)
    {
        _isBorderlessActive = false;
        _bottomKeepTimer.Stop();

        var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
        exStyle &= ~(ShellWin32.WS_EX_TOOLWINDOW | ShellWin32.WS_EX_NOACTIVATE | ShellWin32.WS_EX_TRANSPARENT);
        ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle);

        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        ShowInTaskbar = true;

        Width = 960;
        Height = 540;
        Left = Math.Max(40, (SystemParameters.PrimaryScreenWidth - Width) / 2);
        Top = Math.Max(40, (SystemParameters.PrimaryScreenHeight - Height - 48) / 2);

        if (!IsVisible)
        {
            Show();
        }
        WebViewHostHelper.ForceBringToFront(this);
        ZsaLogger.LogInfo("TvWallpaper", "Przełączono ZSA 24 TV na tryb pływającego okna (960x540).");
    }

    private void SendToBottom()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            ShellWin32.SetWindowPos(
                hwnd,
                ShellWin32.HWND_BOTTOM,
                0,
                0,
                0,
                0,
                ShellWin32.SWP_NOMOVE | ShellWin32.SWP_NOSIZE | ShellWin32.SWP_NOACTIVATE);
        }
        catch
        {
            // Ignore transient Z-order failures
        }
    }

    private (double X, double Y) GetDpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var m = source.CompositionTarget.TransformToDevice;
            return (m.M11, m.M22);
        }
        return (1.0, 1.0);
    }

    private static string NormalizeMode(string? mode)
    {
        return (mode ?? "borderless").Trim().ToLowerInvariant() switch
        {
            "workerw" => "workerw",
            "window" => "window",
            _ => "borderless"
        };
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        if (!_ready || _isClosed) return;
        WebViewHostHelper.PostMessage(_activeWebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
    }

    public void PushNews(NewsItem news, YearlyContractStats stats)
    {
        if (!_ready || _isClosed) return;
        var payload = new
        {
            title = news.Title,
            category = news.Category,
            source = news.Source,
            isFiction = news.IsFiction,
            isLiveEvent = news.IsLiveEvent,
            sceneHint = string.IsNullOrWhiteSpace(news.SceneHint) ? "studio" : news.SceneHint,
            locationTag = string.IsNullOrWhiteSpace(news.LocationTag) ? "ŁOMŻA • STUDIO ZSA24" : news.LocationTag,
            interviewQuote = news.InterviewQuote ?? string.Empty,
            interviewSpeaker = news.InterviewSpeaker ?? string.Empty,
            tickerText = $"{news.Category}: {news.Title}",
            contractStats = stats
        };
        WebViewHostHelper.PostMessage(_activeWebView, "news_push", payload);
    }

    public void NotifyContractSigned(YearlyContractStats stats)
    {
        if (!_ready || _isClosed) return;
        WebViewHostHelper.PostMessage(_activeWebView, "contract_signed_event", new { stats });
    }
}
