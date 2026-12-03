using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record BluetoothDeviceItem(
    string Name,
    string Address,
    string StatusLabel);

public sealed record AudioOutputDeviceItem(
    string Id,
    string Name,
    bool IsDefault);

public sealed record BrightnessStatus(
    bool IsSupported,
    int LevelPercent,
    string Source);

/// <summary>
/// Real Windows hardware controls for ZSA OS 9.3.0 Tray Flyout (zero external NuGet):
/// - Master Volume (0-100%) &amp; Mute via Win32 CoreAudio COM (IMMDeviceEnumerator + IAudioEndpointVolume)
/// - Screen Brightness (0-100%) via DDC/CI (dxva2.dll) with WMI laptop panel fallback
/// - Paired Bluetooth devices (Registry BTHPORT) + active Audio Output endpoints + ms-settings launchers
/// </summary>
public sealed class SystemHardwareService
{
    private const int ERender = 0;
    private const int ERoleMultimedia = 1;
    private const uint DeviceStateActive = 0x00000001;
    private const uint ClsCtxAll = 23;
    private const uint StgmRead = 0x00000000;
    private const uint MonitorDefaultToPrimary = 1;

    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly PropertyKey PkeyDeviceFriendlyName = new(
        new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);

    private bool? _wmiBrightnessSupported;
    private int _lastKnownWmiBrightness = -1;

    // -------------------------------------------------------------------------
    // MASTER VOLUME (CoreAudio COM)
    // -------------------------------------------------------------------------

    public (int VolumePercent, bool IsMuted, bool IsAvailable) GetMasterVolume()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpoint = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return (50, false, false);

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null) return (50, false, false);

            if (enumerator.GetDefaultAudioEndpoint(ERender, ERoleMultimedia, out device) != 0 || device is null)
            {
                return (50, false, false);
            }

            var iid = IidIAudioEndpointVolume;
            if (device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out object? obj) != 0 || obj is not IAudioEndpointVolume vol)
            {
                return (50, false, false);
            }

            endpoint = vol;
            endpoint.GetMasterVolumeLevelScalar(out float scalar);
            endpoint.GetMute(out bool muted);
            int pct = Math.Clamp((int)Math.Round(scalar * 100f), 0, 100);
            return (pct, muted, true);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się odczytać głośności CoreAudio: {ex.Message}");
            return (50, false, false);
        }
        finally
        {
            ReleaseCom(endpoint);
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    public bool SetMasterVolume(int percent)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpoint = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return false;

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null) return false;

            if (enumerator.GetDefaultAudioEndpoint(ERender, ERoleMultimedia, out device) != 0 || device is null)
            {
                return false;
            }

            var iid = IidIAudioEndpointVolume;
            if (device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out object? obj) != 0 || obj is not IAudioEndpointVolume vol)
            {
                return false;
            }

            endpoint = vol;
            float scalar = Math.Clamp(percent, 0, 100) / 100f;
            var ctx = Guid.Empty;
            int hr = endpoint.SetMasterVolumeLevelScalar(scalar, ref ctx);
            if (percent > 0)
            {
                endpoint.GetMute(out bool muted);
                if (muted)
                {
                    endpoint.SetMute(false, ref ctx);
                }
            }
            return hr == 0;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się ustawić głośności CoreAudio: {ex.Message}");
            return false;
        }
        finally
        {
            ReleaseCom(endpoint);
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    public bool SetMasterMute(bool muted)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpoint = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return false;

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null) return false;

            if (enumerator.GetDefaultAudioEndpoint(ERender, ERoleMultimedia, out device) != 0 || device is null)
            {
                return false;
            }

            var iid = IidIAudioEndpointVolume;
            if (device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out object? obj) != 0 || obj is not IAudioEndpointVolume vol)
            {
                return false;
            }

            endpoint = vol;
            var ctx = Guid.Empty;
            return endpoint.SetMute(muted, ref ctx) == 0;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się zmienić wyciszenia CoreAudio: {ex.Message}");
            return false;
        }
        finally
        {
            ReleaseCom(endpoint);
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    // -------------------------------------------------------------------------
    // SCREEN BRIGHTNESS (DDC/CI dxva2.dll + WMI Laptop Fallback)
    // -------------------------------------------------------------------------

    public async Task<BrightnessStatus> GetBrightnessAsync()
    {
        // 1. Try instant DDC/CI first (external monitors supporting DDC/CI)
        if (TryGetDdcBrightness(out int ddcPct))
        {
            return new BrightnessStatus(true, ddcPct, "DDC/CI");
        }

        // 2. Try WMI WmiMonitorBrightness (laptop internal panels)
        if (_wmiBrightnessSupported == false)
        {
            return new BrightnessStatus(false, 100, "Brak");
        }

        var wmiLevel = await QueryWmiBrightnessAsync().ConfigureAwait(false);
        if (wmiLevel >= 0)
        {
            _wmiBrightnessSupported = true;
            _lastKnownWmiBrightness = wmiLevel;
            return new BrightnessStatus(true, wmiLevel, "WMI");
        }

        _wmiBrightnessSupported = false;
        return new BrightnessStatus(false, 100, "Brak");
    }

    public async Task<bool> SetBrightnessAsync(int percent)
    {
        int clamped = Math.Clamp(percent, 0, 100);
        if (TrySetDdcBrightness(clamped))
        {
            return true;
        }

        if (_wmiBrightnessSupported == false)
        {
            return false;
        }

        bool ok = await SetWmiBrightnessAsync(clamped).ConfigureAwait(false);
        if (ok)
        {
            _wmiBrightnessSupported = true;
            _lastKnownWmiBrightness = clamped;
        }
        return ok;
    }

    public int LastKnownWmiBrightness => _lastKnownWmiBrightness;

    private static bool TryGetDdcBrightness(out int percent)
    {
        percent = 100;
        try
        {
            IntPtr hMon = MonitorFromPoint(new WinPoint { X = 1, Y = 1 }, MonitorDefaultToPrimary);
            if (hMon == IntPtr.Zero) return false;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint count) || count == 0) return false;

            var monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors)) return false;

            try
            {
                for (int i = 0; i < monitors.Length; i++)
                {
                    if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out uint min, out uint cur, out uint max) && max > min)
                    {
                        percent = Math.Clamp((int)Math.Round(((cur - min) / (double)(max - min)) * 100.0), 0, 100);
                        return true;
                    }
                }
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }
        catch
        {
            // Desktop monitor without DDC/CI support
        }

        return false;
    }

    private static bool TrySetDdcBrightness(int percent)
    {
        try
        {
            IntPtr hMon = MonitorFromPoint(new WinPoint { X = 1, Y = 1 }, MonitorDefaultToPrimary);
            if (hMon == IntPtr.Zero) return false;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint count) || count == 0) return false;

            var monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors)) return false;

            bool anySet = false;
            try
            {
                for (int i = 0; i < monitors.Length; i++)
                {
                    if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out uint min, out _, out uint max) && max > min)
                    {
                        uint target = min + (uint)Math.Round((percent / 100.0) * (max - min));
                        if (SetMonitorBrightness(monitors[i].hPhysicalMonitor, target))
                        {
                            anySet = true;
                        }
                    }
                }
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }

            return anySet;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<int> QueryWmiBrightnessAsync()
    {
        try
        {
            var (code, output) = await RunPowerShellAsync(
                "(Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightness -ErrorAction SilentlyContinue | Select-Object -First 1).CurrentBrightness",
                2600).ConfigureAwait(false);
            if (code == 0 && int.TryParse(output.Trim(), out int val))
            {
                return Math.Clamp(val, 0, 100);
            }
        }
        catch
        {
            // WMI brightness unsupported on this hardware
        }

        return -1;
    }

    private static async Task<bool> SetWmiBrightnessAsync(int percent)
    {
        try
        {
            var cmd = $"$m = Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightnessMethods -ErrorAction SilentlyContinue | Select-Object -First 1; if ($m) {{ Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{{ Timeout = 0; Brightness = {percent} }} | Out-Null; 'OK' }}";
            var (code, output) = await RunPowerShellAsync(cmd, 2600).ConfigureAwait(false);
            return code == 0 && output.Contains("OK", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<(int ExitCode, string StdOut)> RunPowerShellAsync(string command, int timeoutMs)
    {
        using var proc = new Process();
        proc.StartInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        proc.StartInfo.ArgumentList.Add("-NoProfile");
        proc.StartInfo.ArgumentList.Add("-NonInteractive");
        proc.StartInfo.ArgumentList.Add("-WindowStyle");
        proc.StartInfo.ArgumentList.Add("Hidden");
        proc.StartInfo.ArgumentList.Add("-Command");
        proc.StartInfo.ArgumentList.Add(command);

        proc.Start();
        var stdOutTask = proc.StandardOutput.ReadToEndAsync();
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            return (-1, string.Empty);
        }

        string stdout = await stdOutTask.ConfigureAwait(false);
        return (proc.ExitCode, stdout);
    }

    // -------------------------------------------------------------------------
    // BLUETOOTH & AUDIO DEVICES
    // -------------------------------------------------------------------------

    public IReadOnlyList<BluetoothDeviceItem> GetPairedBluetoothDevices()
    {
        var list = new List<BluetoothDeviceItem>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");
            if (root is null) return list;

            foreach (var subName in root.GetSubKeyNames())
            {
                try
                {
                    using var devKey = root.OpenSubKey(subName);
                    if (devKey is null) continue;

                    string displayName = string.Empty;
                    var rawName = devKey.GetValue("Name");
                    if (rawName is byte[] nameBytes && nameBytes.Length > 0)
                    {
                        displayName = Encoding.UTF8.GetString(nameBytes).TrimEnd('\0').Trim();
                    }
                    else if (rawName is string s)
                    {
                        displayName = s.Trim();
                    }

                    if (string.IsNullOrWhiteSpace(displayName))
                    {
                        displayName = $"Urządzenie BT ({FormatMac(subName)})";
                    }

                    list.Add(new BluetoothDeviceItem(
                        Name: displayName,
                        Address: FormatMac(subName),
                        StatusLabel: "Sparowane"));
                }
                catch
                {
                    // Skip unreadable registry subkey
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się odczytać urządzeń Bluetooth z rejestru: {ex.Message}");
        }

        return list.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Take(12).ToList();
    }

    public IReadOnlyList<AudioOutputDeviceItem> GetAudioOutputDevices()
    {
        var list = new List<AudioOutputDeviceItem>();
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? defaultDevice = null;
        IMMDeviceCollection? collection = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return list;

            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null) return list;

            string defaultId = string.Empty;
            if (enumerator.GetDefaultAudioEndpoint(ERender, ERoleMultimedia, out defaultDevice) == 0 && defaultDevice is not null)
            {
                defaultDevice.GetId(out defaultId);
            }

            if (enumerator.EnumAudioEndpoints(ERender, DeviceStateActive, out collection) != 0 || collection is null)
            {
                return list;
            }

            collection.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                IMMDevice? item = null;
                IPropertyStore? store = null;
                try
                {
                    if (collection.Item(i, out item) != 0 || item is null) continue;
                    item.GetId(out string id);
                    string name = "Wyjście audio";

                    if (item.OpenPropertyStore(StgmRead, out store) == 0 && store is not null)
                    {
                        var key = PkeyDeviceFriendlyName;
                        if (store.GetValue(ref key, out PropVariant pv) == 0)
                        {
                            try
                            {
                                var friendly = pv.GetStringValue();
                                if (!string.IsNullOrWhiteSpace(friendly))
                                {
                                    name = friendly.Trim();
                                }
                            }
                            finally
                            {
                                PropVariantClear(ref pv);
                            }
                        }
                    }

                    list.Add(new AudioOutputDeviceItem(
                        Id: id ?? string.Empty,
                        Name: name,
                        IsDefault: !string.IsNullOrWhiteSpace(defaultId) &&
                                   string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)));
                }
                finally
                {
                    ReleaseCom(store);
                    ReleaseCom(item);
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się pobrać listy urządzeń audio: {ex.Message}");
        }
        finally
        {
            ReleaseCom(collection);
            ReleaseCom(defaultDevice);
            ReleaseCom(enumerator);
        }

        return list.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static void OpenBluetoothSettings() => LaunchWindowsSettingsUri("ms-settings:bluetooth");

    public static void OpenSoundSettings() => LaunchWindowsSettingsUri("ms-settings:sound");

    private static void LaunchWindowsSettingsUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Hardware", $"Nie udało się otworzyć {uri}: {ex.Message}");
        }
    }

    private static string FormatMac(string rawHex)
    {
        var clean = (rawHex ?? string.Empty).Trim().ToUpperInvariant();
        if (clean.Length != 12) return clean;
        return $"{clean[0..2]}:{clean[2..4]}:{clean[4..6]}:{clean[6..8]}:{clean[8..10]}:{clean[10..12]}";
    }

    private static void ReleaseCom(object? comObj)
    {
        if (comObj is not null && Marshal.IsComObject(comObj))
        {
            try { Marshal.ReleaseComObject(comObj); } catch { }
        }
    }

    // -------------------------------------------------------------------------
    // Win32 / CoreAudio P/Invoke & COM Definitions
    // -------------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    private struct WinPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PhysicalMonitor
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
        public PropertyKey(Guid fmtid, uint pid) { this.fmtid = fmtid; this.pid = pid; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public IntPtr p;
        public int p2;

        public string? GetStringValue()
        {
            // VT_LPWSTR = 31
            return vt == 31 && p != IntPtr.Zero ? Marshal.PtrToStringUni(p) : null;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(WinPoint pt, uint dwFlags);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PhysicalMonitor[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PhysicalMonitor[] pPhysicalMonitorArray);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant pvar);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object? ppInterface);
        int OpenPropertyStore(uint stgmAccess, out IPropertyStore ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        int GetState(out uint pdwState);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PropertyKey pkey);
        int GetValue(ref PropertyKey key, out PropVariant pv);
        int SetValue(ref PropertyKey key, ref PropVariant propvar);
        int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        int GetVolumeStepInfo(out uint pnStep, out uint pnStepCount);
        int VolumeStepUp(ref Guid pguidEventContext);
        int VolumeStepDown(ref Guid pguidEventContext);
        int QueryHardwareSupport(out uint pdwHardwareSupportMask);
        int GetVolumeRange(out float pflVolumeMindB, out float pflVolumeMaxdB, out float pflVolumeIncrementdB);
    }
}
