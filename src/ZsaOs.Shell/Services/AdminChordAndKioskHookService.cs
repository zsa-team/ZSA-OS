using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Global low-level keyboard hook (WH_KEYBOARD_LL) for ZSA OS 9.4.3:
/// 1) Admin Panel Shortcut &amp; Secret Chord:
///    - Ctrl + Shift + Alt + W (with or without Win, swallowing W &amp; masking Windows Office Key so Microsoft 365 never opens!)
///    - Ctrl + Shift + Alt + W + 6, 7, 6, 7 sequence (swallowing digits cleanly) -> opens 2FA AdminPanelWindow.
/// 2) Custom Alt+Tab / Shift+Alt+Tab switcher interception &amp; Alt keyup commit (active outside modal gates).
/// 3) Custom Win+Tab Task View interception (suppressing native Windows Task View without ever sticking LWin/RWin).
/// 4) Single-tap LWin / RWin interception -> suppresses Windows Start Menu and toggles ZSA Start Menu.
/// 5) Reversible Kiosk Keyboard Guard (active ONLY when ZSA Guardian is active in a foreground shell window):
///    blocks Win+R/D/E/X/G, Alt+Esc, Ctrl+Esc, and intercepts Ctrl+Shift+Esc for ZSA Custom Task Manager.
/// NEVER swallows a modifier KEYUP if its matching KEYDOWN was not swallowed (zero stuck-key guarantee).
/// NEVER modifies Task Manager registry policies and ALWAYS cleanly unhooks on Dispose().
/// </summary>
public sealed class AdminChordAndKioskHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const uint LLKHF_INJECTED = 0x0010;
    private const uint LLKHF_ALTDOWN = 0x0020;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    // Unassigned virtual key used by PowerToys / AutoHotkey to mask Win/Alt/Office-Key release on Win10/11
    private const byte VK_MENU_MASK = 0xE8;

    private const int VK_TAB = 0x09;
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_ESCAPE = 0x1B;

    private const int VK_D6 = 0x36;
    private const int VK_D7 = 0x37;
    private const int VK_NUMPAD6 = 0x66;
    private const int VK_NUMPAD7 = 0x67;

    private const int VK_D = 0x44;
    private const int VK_E = 0x45;
    private const int VK_G = 0x47;
    private const int VK_R = 0x52;
    private const int VK_W = 0x57;
    private const int VK_X = 0x58;

    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;

    private const long ChordStepTimeoutMs = 2500;
    private static readonly int[] ExpectedChordDigits = { 6, 7, 6, 7 };
    private static readonly IntPtr ZsaInjectedExtraInfo = new(0x5A5A931);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private readonly Func<bool> _isKioskGuardActive;
    private readonly Func<bool> _isModalGateActive;
    private readonly LowLevelKeyboardProc _hookProc;

    private IntPtr _hookHandle = IntPtr.Zero;
    private bool _wDown;
    private bool _wSwallowedDown;
    private bool _digit6Down;
    private bool _digit7Down;
    private bool _lWinDown;
    private bool _rWinDown;
    private bool _lWinSwallowedDown;
    private bool _rWinSwallowedDown;
    private bool _lWinReleasedInOs;
    private bool _rWinReleasedInOs;
    private bool _winComboUsed;
    private bool _winTabIntercepted;
    private bool _winMaskOnRelease;
    private bool _altTabActive;
    private bool _altTabSwallowedDown;
    private int _chordStep;
    private long _lastChordStepTickMs;
    private long _lastAdminDispatchTickMs;
    private long _lastTaskMgrDispatchTickMs;
    private long _lastWinStartDispatchTickMs;
    private long _lastWinTabDispatchTickMs;
    private bool _disposed;

    public event Action? AdminChordTriggered;
    public event Action? CustomTaskManagerRequested;
    public event Action? WinKeyStartMenuRequested;
    public event Action<bool>? AltTabStepRequested;
    public event Action? AltTabCommitRequested;
    public event Action? WinTabTaskViewRequested;

    public bool IsHookInstalled => _hookHandle != IntPtr.Zero;
    public bool IsAltTabActive => _altTabActive;

    public void ResetAltTabState()
    {
        _altTabActive = false;
        _altTabSwallowedDown = false;
    }

    /// <summary>
    /// Defensively releases LWin/RWin in Windows input state if Windows still considers them held
    /// after Win+Tab, Start Menu, or Incognito Desktop transitions (eliminates stuck Win+<Key> combos).
    /// </summary>
    public void ForceReleaseStuckWinKeys()
    {
        try
        {
            bool lWinPressed = IsKeyPressedAsync(VK_LWIN);
            bool rWinPressed = IsKeyPressedAsync(VK_RWIN);
            if (!lWinPressed && !rWinPressed)
            {
                return;
            }

            SendMenuMaskKey();
            if (lWinPressed)
            {
                keybd_event((byte)VK_LWIN, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, (UIntPtr)(ulong)ZsaInjectedExtraInfo.ToInt64());
            }
            if (rWinPressed)
            {
                keybd_event((byte)VK_RWIN, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, (UIntPtr)(ulong)ZsaInjectedExtraInfo.ToInt64());
            }
        }
        catch
        {
            // Ignore synthetic keyup errors
        }
    }

    public AdminChordAndKioskHookService(Func<bool> isKioskGuardActive, Func<bool>? isModalGateActive = null)
    {
        _isKioskGuardActive = isKioskGuardActive ?? (() => false);
        _isModalGateActive = isModalGateActive ?? (() => false);
        _hookProc = HookCallback;
    }

    public bool Start()
    {
        if (_disposed) return false;
        if (_hookHandle != IntPtr.Zero) return true;

        try
        {
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            var hMod = GetModuleHandle(curModule?.ModuleName);
            _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, hMod, 0);

            if (_hookHandle == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                ZsaLogger.LogWarn("AdminKioskHook", $"SetWindowsHookEx(WH_KEYBOARD_LL) nie powiodło się (Win32 error={err}).");
                return false;
            }

            ZsaLogger.LogInfo("AdminKioskHook", "Zainstalowano globalny hook klawiatury WH_KEYBOARD_LL (Secret Admin Chord + Reversible Kiosk Guard).");
            return true;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminKioskHook", "Wyjątek podczas instalacji WH_KEYBOARD_LL.", ex);
            return false;
        }
    }

    public void Stop()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            try
            {
                UnhookWindowsHookEx(_hookHandle);
            }
            catch
            {
                // Ignore unhook errors during shutdown
            }

            _hookHandle = IntPtr.Zero;
            ForceReleaseStuckWinKeys();
            ResetChordState();
            _wDown = false;
            _wSwallowedDown = false;
            _lWinDown = false;
            _rWinDown = false;
            _lWinSwallowedDown = false;
            _rWinSwallowedDown = false;
            _lWinReleasedInOs = false;
            _rWinReleasedInOs = false;
            _winComboUsed = false;
            _winTabIntercepted = false;
            _winMaskOnRelease = false;
            _altTabActive = false;
            _altTabSwallowedDown = false;
            ZsaLogger.LogInfo("AdminKioskHook", "Odinstalowano globalny hook klawiatury WH_KEYBOARD_LL.");
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_disposed)
        {
            try
            {
                int msg = wParam.ToInt32();
                bool isKeyDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                bool isKeyUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

                if (isKeyDown || isKeyUp)
                {
                    var kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                    if ((kb.flags & LLKHF_INJECTED) != 0)
                    {
                        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    int vk = unchecked((int)kb.vkCode);

                    // 1. Always process Admin Panel Shortcut & Secret Chord first (swallows W and masks Windows Office Key!)
                    if (ProcessAdminChord(vk, isKeyDown, isKeyUp, kb.flags))
                    {
                        return (IntPtr)1;
                    }

                    // 2. Custom Win+Tab Task View & Alt+Tab Switcher interception (suppresses native Windows overlays)
                    if (ProcessAltTabAndWinTab(vk, isKeyDown, isKeyUp, kb.flags, out bool swallowSwitcherKey))
                    {
                        return swallowSwitcherKey ? (IntPtr)1 : CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    // 3. Single-tap LWin/RWin -> suppress Windows Start Menu and toggle ZSA Start Menu
                    //    (strictly matching DOWN/UP swallow state so Win can NEVER get stuck down!)
                    if (ProcessWinKeySingleTap(vk, isKeyDown, isKeyUp, kb.flags, out bool swallowWinKey))
                    {
                        return swallowWinKey ? (IntPtr)1 : CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    // 4. Reversible Kiosk Keyboard Guard (active ONLY when Guardian is on in a ZSA foreground window)
                    if (ShouldBlockKioskKey(vk, isKeyDown, isKeyUp, kb.flags))
                    {
                        return (IntPtr)1;
                    }
                }
            }
            catch
            {
                // Never throw from a low-level Win32 keyboard hook
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private bool ProcessAltTabAndWinTab(int vk, bool isKeyDown, bool isKeyUp, uint flags, out bool swallow)
    {
        swallow = false;
        bool modalGateActive = EvaluateModalGateSafe();

        // Self-healing: if Alt+Tab switcher flag is still set but Alt is no longer physically pressed, clear it
        if (_altTabActive && vk is not (VK_MENU or VK_LMENU or VK_RMENU or VK_TAB or VK_SHIFT or VK_LSHIFT or VK_RSHIFT))
        {
            bool altStillHeld = (flags & LLKHF_ALTDOWN) != 0 ||
                                IsKeyPressedAsync(VK_MENU) ||
                                IsKeyPressedAsync(VK_LMENU) ||
                                IsKeyPressedAsync(VK_RMENU);
            if (!altStillHeld)
            {
                _altTabActive = false;
                _altTabSwallowedDown = false;
            }
        }

        // A. Alt keyup while custom Alt+Tab switcher is active -> commit selection
        if (_altTabActive && isKeyUp && vk is VK_MENU or VK_LMENU or VK_RMENU)
        {
            _altTabActive = false;
            _altTabSwallowedDown = false;
            DispatchOnUiThread(() => AltTabCommitRequested?.Invoke());
            // NEVER swallow Alt keyup so Windows never thinks Alt is stuck down
            swallow = false;
            return true;
        }

        // B. Win+Tab -> suppress native Windows Task View and toggle ZSA TaskViewWindow
        bool winHeld = _lWinDown || _rWinDown;
        if (vk == VK_TAB && (winHeld || _winTabIntercepted))
        {
            if (isKeyDown && winHeld)
            {
                _winComboUsed = true;
                _winTabIntercepted = true;
                _winMaskOnRelease = true;

                // Release LWin/RWin in Windows kernel BEFORE TaskViewWindow takes foreground,
                // so Windows can NEVER keep Win stuck down while user interacts with TaskView / Incognito!
                bool relL = _lWinDown && !_lWinSwallowedDown && !_lWinReleasedInOs;
                bool relR = _rWinDown && !_rWinSwallowedDown && !_rWinReleasedInOs;
                if (relL || relR)
                {
                    if (relL) _lWinReleasedInOs = true;
                    if (relR) _rWinReleasedInOs = true;
                    ReleaseWinKeysInOs(relL, relR);
                }

                if (!modalGateActive)
                {
                    long now = Environment.TickCount64;
                    if (now - _lastWinTabDispatchTickMs >= 220)
                    {
                        _lastWinTabDispatchTickMs = now;
                        DispatchOnUiThread(() => WinTabTaskViewRequested?.Invoke());
                    }
                }

                swallow = true;
                return true;
            }

            if (isKeyUp && _winTabIntercepted)
            {
                _winTabIntercepted = false;
                swallow = true;
                return true;
            }
        }

        // C. Alt+Tab / Shift+Alt+Tab -> suppress native Windows Alt+Tab and drive ZSA AltTabSwitcherWindow
        if (vk == VK_TAB)
        {
            if (isKeyUp && _altTabSwallowedDown)
            {
                _altTabSwallowedDown = false;
                swallow = true;
                return true;
            }

            bool altDown = (flags & LLKHF_ALTDOWN) != 0 ||
                           IsKeyPressedAsync(VK_MENU) ||
                           IsKeyPressedAsync(VK_LMENU) ||
                           IsKeyPressedAsync(VK_RMENU);
            bool ctrlDown = IsKeyPressedAsync(VK_CONTROL) ||
                            IsKeyPressedAsync(VK_LCONTROL) ||
                            IsKeyPressedAsync(VK_RCONTROL);

            if (altDown && !ctrlDown)
            {
                if (isKeyDown)
                {
                    _altTabSwallowedDown = true;
                    if (!modalGateActive)
                    {
                        bool shiftDown = IsKeyPressedAsync(VK_SHIFT) ||
                                         IsKeyPressedAsync(VK_LSHIFT) ||
                                         IsKeyPressedAsync(VK_RSHIFT);
                        if (!_altTabActive)
                        {
                            _altTabActive = true;
                            // Mask Alt so the previously focused app does not activate its menu bar
                            SendMenuMaskKey();
                        }

                        DispatchOnUiThread(() => AltTabStepRequested?.Invoke(shiftDown));
                    }
                }

                swallow = true;
                return true;
            }
        }

        return false;
    }

    private bool ProcessWinKeySingleTap(int vk, bool isKeyDown, bool isKeyUp, uint flags, out bool swallow)
    {
        swallow = false;

        if (vk is VK_LWIN or VK_RWIN)
        {
            bool guardActive = EvaluateKioskGuardSafe();

            if (isKeyDown)
            {
                if (!_lWinDown && !_rWinDown)
                {
                    _winComboUsed = false;
                }

                bool alreadyDown = vk == VK_LWIN ? _lWinDown : _rWinDown;
                if (vk == VK_LWIN) _lWinDown = true;
                else _rWinDown = true;

                // Prevent Windows Office Key (Ctrl+Shift+Alt+Win) from launching Microsoft 365
                if (IsAdminChordModifiersHeld(flags))
                {
                    _winComboUsed = true;
                    _winMaskOnRelease = true;
                    SendMenuMaskKey();
                }

                // Preserve original swallow decision across key auto-repeats so DOWN/UP always stay matched,
                // and swallow auto-repeats if we already synthetically released Win in the OS (e.g., after Win+Tab)
                bool swallowDown;
                if (alreadyDown)
                {
                    swallowDown = vk == VK_LWIN
                        ? (_lWinSwallowedDown || _lWinReleasedInOs)
                        : (_rWinSwallowedDown || _rWinReleasedInOs);
                }
                else
                {
                    swallowDown = guardActive;
                    if (vk == VK_LWIN)
                    {
                        _lWinSwallowedDown = swallowDown;
                        _lWinReleasedInOs = false;
                    }
                    else
                    {
                        _rWinSwallowedDown = swallowDown;
                        _rWinReleasedInOs = false;
                    }
                }

                swallow = swallowDown;
                return true;
            }

            if (isKeyUp)
            {
                bool wasDown = vk == VK_LWIN ? _lWinDown : _rWinDown;
                bool wasSwallowedDown = vk == VK_LWIN ? _lWinSwallowedDown : _rWinSwallowedDown;

                if (vk == VK_LWIN)
                {
                    _lWinDown = false;
                    _lWinSwallowedDown = false;
                    _lWinReleasedInOs = false;
                }
                else
                {
                    _rWinDown = false;
                    _rWinSwallowedDown = false;
                    _rWinReleasedInOs = false;
                }

                bool wasSingleTap = wasDown && !_winComboUsed && !_lWinDown && !_rWinDown;
                bool suppressNativeWinRelease = IsAdminChordModifiersHeld(flags);

                if (wasSingleTap && !suppressNativeWinRelease)
                {
                    long now = Environment.TickCount64;
                    if (now - _lastWinStartDispatchTickMs >= 200)
                    {
                        _lastWinStartDispatchTickMs = now;
                        DispatchOnUiThread(() => WinKeyStartMenuRequested?.Invoke());
                    }

                    if (!wasSwallowedDown)
                    {
                        // Mask Windows Start Menu before letting real Win KEYUP pass through
                        SendMenuMaskKey();
                    }
                }
                else if ((_winMaskOnRelease || suppressNativeWinRelease) && !_lWinDown && !_rWinDown)
                {
                    _winMaskOnRelease = false;
                    if (!wasSwallowedDown)
                    {
                        // Suppress Windows Start Menu / Office Key on Win release
                        SendMenuMaskKey();
                    }
                }

                if (!_lWinDown && !_rWinDown)
                {
                    _winComboUsed = false;
                    _winMaskOnRelease = false;
                }

                // CRITICAL INVARIANT: NEVER swallow KEYUP if KEYDOWN was passed through to Windows!
                // Otherwise Windows kernel keeps LWin/RWin stuck down and every keypress becomes Win+<Key>.
                swallow = wasSwallowedDown;
                return true;
            }
        }
        else if (isKeyDown && (_lWinDown || _rWinDown))
        {
            _winComboUsed = true;
        }

        return false;
    }

    private static void SendMenuMaskKey()
    {
        try
        {
            var extra = (UIntPtr)(ulong)ZsaInjectedExtraInfo.ToInt64();
            keybd_event(VK_MENU_MASK, 0, 0, extra);
            keybd_event(VK_MENU_MASK, 0, KEYEVENTF_KEYUP, extra);
        }
        catch
        {
            // Ignore mask key injection errors
        }
    }

    private static void ReleaseWinKeysInOs(bool releaseLWin, bool releaseRWin)
    {
        try
        {
            if (!releaseLWin && !releaseRWin) return;
            SendMenuMaskKey();
            var extra = (UIntPtr)(ulong)ZsaInjectedExtraInfo.ToInt64();
            if (releaseLWin)
            {
                keybd_event((byte)VK_LWIN, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, extra);
            }
            if (releaseRWin)
            {
                keybd_event((byte)VK_RWIN, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, extra);
            }
        }
        catch
        {
            // Ignore synthetic Win keyup errors
        }
    }

    private bool EvaluateKioskGuardSafe()
    {
        try
        {
            return _isKioskGuardActive();
        }
        catch
        {
            return false;
        }
    }

    private bool EvaluateModalGateSafe()
    {
        try
        {
            return _isModalGateActive();
        }
        catch
        {
            return false;
        }
    }

    private bool ProcessAdminChord(int vk, bool isKeyDown, bool isKeyUp, uint flags)
    {
        if (vk == VK_W)
        {
            if (isKeyDown)
            {
                bool modsHeld = IsAdminChordModifiersHeld(flags);
                if (modsHeld)
                {
                    bool firstPress = !_wDown;
                    _wDown = true;
                    _wSwallowedDown = true;

                    // Suppress Windows' built-in Microsoft 365 / Word Office Key (Ctrl+Shift+Alt+Win+W)
                    bool lWinPressed = _lWinDown || IsKeyPressedAsync(VK_LWIN);
                    bool rWinPressed = _rWinDown || IsKeyPressedAsync(VK_RWIN);
                    if (lWinPressed || rWinPressed)
                    {
                        _winComboUsed = true;
                        _winMaskOnRelease = true;
                        if (lWinPressed) _lWinReleasedInOs = true;
                        if (rWinPressed) _rWinReleasedInOs = true;
                        ReleaseWinKeysInOs(lWinPressed, rWinPressed);
                    }

                    if (firstPress)
                    {
                        long now = Environment.TickCount64;
                        if (now - _lastAdminDispatchTickMs >= 500)
                        {
                            _lastAdminDispatchTickMs = now;
                            DispatchOnUiThread(() => AdminChordTriggered?.Invoke());
                        }
                    }

                    // Swallow W so Windows / Microsoft 365 / foreground apps NEVER intercept Ctrl+Shift+Alt+(Win)+W
                    return true;
                }

                _wDown = true;
                return false;
            }
            else if (isKeyUp)
            {
                bool swallowUp = _wSwallowedDown;
                _wDown = false;
                _wSwallowedDown = false;
                ResetChordState();
                return swallowUp;
            }
            return false;
        }

        if (vk is VK_D6 or VK_NUMPAD6)
        {
            if (isKeyUp)
            {
                _digit6Down = false;
                return false;
            }

            if (_digit6Down)
            {
                // Ignore auto-repeat while key is held
                return IsAdminChordModifiersHeld(flags) && _wDown;
            }
            _digit6Down = true;

            return HandleChordDigitPressed(6, flags);
        }

        if (vk is VK_D7 or VK_NUMPAD7)
        {
            if (isKeyUp)
            {
                _digit7Down = false;
                return false;
            }

            if (_digit7Down)
            {
                return IsAdminChordModifiersHeld(flags) && _wDown;
            }
            _digit7Down = true;

            return HandleChordDigitPressed(7, flags);
        }

        // If any required modifier is released, reset the sequence
        if (isKeyUp && vk is VK_CONTROL or VK_LCONTROL or VK_RCONTROL
            or VK_SHIFT or VK_LSHIFT or VK_RSHIFT
            or VK_MENU or VK_LMENU or VK_RMENU)
        {
            ResetChordState();
        }

        return false;
    }

    private bool HandleChordDigitPressed(int digit, uint flags)
    {
        bool wHeld = _wDown || IsKeyPressedAsync(VK_W);
        if (!wHeld || !IsAdminChordModifiersHeld(flags))
        {
            ResetChordState();
            return false;
        }

        long now = Environment.TickCount64;
        if (_chordStep > 0 && now - _lastChordStepTickMs > ChordStepTimeoutMs)
        {
            _chordStep = 0;
        }

        if (digit == ExpectedChordDigits[_chordStep])
        {
            _chordStep++;
            _lastChordStepTickMs = now;

            if (_chordStep >= ExpectedChordDigits.Length)
            {
                ResetChordState();
                _lastAdminDispatchTickMs = now;
                DispatchOnUiThread(() => AdminChordTriggered?.Invoke());
            }

            // Swallow the chord digit so it doesn't type into focused inputs
            return true;
        }

        // Allow restarting immediately if user pressed '6' after a mismatch
        if (digit == ExpectedChordDigits[0])
        {
            _chordStep = 1;
            _lastChordStepTickMs = now;
            return true;
        }

        ResetChordState();
        return false;
    }

    private bool ShouldBlockKioskKey(int vk, bool isKeyDown, bool isKeyUp, uint flags)
    {
        bool guardActive = EvaluateKioskGuardSafe();
        if (!guardActive)
        {
            return false;
        }

        // Never swallow LWin/RWin here — ProcessWinKeySingleTap already handles them with strict DOWN/UP parity
        if (vk is VK_LWIN or VK_RWIN)
        {
            return false;
        }

        // Block Win+R / Win+D / Win+E / Win+X / Win+G during Kiosk Guard
        if (isKeyDown && (_lWinDown || _rWinDown || IsKeyPressedAsync(VK_LWIN) || IsKeyPressedAsync(VK_RWIN)) &&
            vk is VK_R or VK_D or VK_E or VK_X or VK_G)
        {
            return true;
        }

        bool altDown = (flags & LLKHF_ALTDOWN) != 0 || IsKeyPressedAsync(VK_MENU) || IsKeyPressedAsync(VK_LMENU) || IsKeyPressedAsync(VK_RMENU);
        bool ctrlDown = IsKeyPressedAsync(VK_CONTROL) || IsKeyPressedAsync(VK_LCONTROL) || IsKeyPressedAsync(VK_RCONTROL);
        bool shiftDown = IsKeyPressedAsync(VK_SHIFT) || IsKeyPressedAsync(VK_LSHIFT) || IsKeyPressedAsync(VK_RSHIFT);

        if (vk == VK_ESCAPE)
        {
            // Intercept Ctrl+Shift+Esc -> open ZSA's safe Custom Task Manager
            if (ctrlDown && shiftDown)
            {
                if (isKeyDown)
                {
                    long now = Environment.TickCount64;
                    if (now - _lastTaskMgrDispatchTickMs >= 400)
                    {
                        _lastTaskMgrDispatchTickMs = now;
                        DispatchOnUiThread(() => CustomTaskManagerRequested?.Invoke());
                    }
                }
                return true;
            }

            // Block Alt+Esc and Ctrl+Esc
            if (altDown || ctrlDown)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAdminChordModifiersHeld(uint flags)
    {
        bool ctrl = IsKeyPressedAsync(VK_CONTROL) || IsKeyPressedAsync(VK_LCONTROL) || IsKeyPressedAsync(VK_RCONTROL);
        bool shift = IsKeyPressedAsync(VK_SHIFT) || IsKeyPressedAsync(VK_LSHIFT) || IsKeyPressedAsync(VK_RSHIFT);
        bool alt = (flags & LLKHF_ALTDOWN) != 0 || IsKeyPressedAsync(VK_MENU) || IsKeyPressedAsync(VK_LMENU) || IsKeyPressedAsync(VK_RMENU);
        return ctrl && shift && alt;
    }

    private static bool IsKeyPressedAsync(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private void ResetChordState()
    {
        _chordStep = 0;
        _lastChordStepTickMs = 0;
    }

    private static void DispatchOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;
        dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
