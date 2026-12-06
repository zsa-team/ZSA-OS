using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace ZsaOs.Shell.Infrastructure;

/// <summary>
/// Intercepts ALT+F4 and Win32 SC_CLOSE requests on protected ZSA OS 9.4.1 windows
/// whenever allowCloseCheck() returns false, while preserving the Ctrl+Shift+Alt+W owner failsafe.
/// </summary>
public static class WindowLockHelper
{
    public const int WM_SYSCOMMAND = 0x0112;
    public const int SC_CLOSE = 0xF060;

    public const string DefaultBlockedToastMessage =
        "ALT+F4 zablokowane! Odblokuj w ZSA Premium (-40% rocznie).";

    public static bool IsOwnerEmergencyShortcut(KeyEventArgs e)
    {
        if (e is null) return false;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        return key == Key.W
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
            && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
    }

    public static void AttachAltF4Blocker(
        Window window,
        Func<bool> allowCloseCheck,
        Action? onAltF4Blocked = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(allowCloseCheck);

        DateTime lastBlockedNoticeUtc = DateTime.MinValue;

        void NotifyBlocked()
        {
            if (onAltF4Blocked is null) return;
            var now = DateTime.UtcNow;
            if ((now - lastBlockedNoticeUtc).TotalMilliseconds < 350) return;
            lastBlockedNoticeUtc = now;

            try
            {
                onAltF4Blocked();
            }
            catch
            {
                // Ignore non-fatal toast/animation errors
            }
        }

        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.System &&
                e.SystemKey == Key.F4 &&
                Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                if (!allowCloseCheck())
                {
                    e.Handled = true;
                    NotifyBlocked();
                }
            }
        };

        HwndSource? hookedSource = null;

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_SYSCOMMAND)
            {
                long command = wParam.ToInt64() & 0xFFF0;
                if (command == SC_CLOSE && !allowCloseCheck())
                {
                    handled = true;
                    NotifyBlocked();
                }
            }

            return IntPtr.Zero;
        }

        void AttachHook()
        {
            if (hookedSource is not null) return;
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            hookedSource = HwndSource.FromHwnd(handle);
            hookedSource?.AddHook(WndProc);
        }

        if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
        {
            AttachHook();
        }
        else
        {
            window.SourceInitialized += (_, _) => AttachHook();
        }

        window.Closed += (_, _) =>
        {
            if (hookedSource is not null)
            {
                try { hookedSource.RemoveHook(WndProc); } catch { }
                hookedSource = null;
            }
        };
    }
}
