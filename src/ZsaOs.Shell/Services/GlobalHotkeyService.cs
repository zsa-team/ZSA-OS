using System.Windows.Interop;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Registers global hotkeys via a hidden Win32 message window:
/// - Ctrl + Shift + Alt + W (0x5A5A): Owner Emergency Exit Menu (always active)
/// - Ctrl + Alt + Enter (0x5A5B): Secret Haker M. Interactive Boss Event
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int EmergencyHotkeyId = 0x5A5A;
    private const int SecretEventHotkeyId = 0x5A5B;

    private HwndSource? _hwndSource;
    private bool _emergencyRegistered;
    private bool _secretRegistered;
    private bool _disposed;

    public event Action? EmergencyHotkeyPressed;
    public event Action? SecretEventHotkeyPressed;

    public bool Start()
    {
        if (_hwndSource is not null) return _emergencyRegistered;

        var parameters = new HwndSourceParameters("ZsaOsGlobalHotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = 0,
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);

        // NOTE (ZSA OS 9.0): Ctrl+Shift+Alt+W is NO LONGER registered as a standalone emergency exit hotkey.
        // Instead, AdminChordAndKioskHookService (WH_KEYBOARD_LL) requires holding Ctrl+Shift+Alt+W + typing 6767
        // to open AdminPanelWindow (2FA). Only Ctrl+Alt+Enter (Secret Event) remains registered here.
        _emergencyRegistered = false;

        _secretRegistered = ShellWin32.RegisterHotKey(
            _hwndSource.Handle,
            SecretEventHotkeyId,
            ShellWin32.MOD_CONTROL | ShellWin32.MOD_ALT | ShellWin32.MOD_NOREPEAT,
            ShellWin32.VK_RETURN);

        if (!_secretRegistered)
        {
            _secretRegistered = ShellWin32.RegisterHotKey(
                _hwndSource.Handle,
                SecretEventHotkeyId,
                ShellWin32.MOD_CONTROL | ShellWin32.MOD_ALT,
                ShellWin32.VK_RETURN);
        }

        ZsaLogger.LogInfo(
            "GlobalHotkey",
            $"Rejestracja skrótów: Awaryjny (Ctrl+Shift+Alt+W)={_emergencyRegistered}, Tajny Event (Ctrl+Alt+Enter)={_secretRegistered}.");

        return _emergencyRegistered;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == ShellWin32.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == EmergencyHotkeyId)
            {
                handled = true;
                EmergencyHotkeyPressed?.Invoke();
            }
            else if (id == SecretEventHotkeyId)
            {
                handled = true;
                SecretEventHotkeyPressed?.Invoke();
            }
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            if (_hwndSource is not null)
            {
                if (_emergencyRegistered)
                {
                    ShellWin32.UnregisterHotKey(_hwndSource.Handle, EmergencyHotkeyId);
                    _emergencyRegistered = false;
                }

                if (_secretRegistered)
                {
                    ShellWin32.UnregisterHotKey(_hwndSource.Handle, SecretEventHotkeyId);
                    _secretRegistered = false;
                }

                _hwndSource.RemoveHook(WndProc);
                _hwndSource.Dispose();
                _hwndSource = null;
            }
        }
        catch
        {
            // Ignore shutdown cleanup errors
        }
    }
}
