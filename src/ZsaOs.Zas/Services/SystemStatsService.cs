using System.IO;
using System.Runtime.InteropServices;

namespace ZsaOs.Zas.Services;

public sealed record PcStatsSnapshot(
    int CpuPercent,
    int RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    double DiskFreeGb,
    double DiskTotalGb,
    int LogicalProcessors,
    string UptimeText,
    string MachineName);

public sealed class SystemStatsService
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    public async Task<PcStatsSnapshot> CaptureAsync(CancellationToken ct = default)
    {
        var cpu = await SampleCpuPercentAsync(ct);

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        double ramUsedGb = 0;
        double ramTotalGb = 0;
        int ramPct = 0;

        if (GlobalMemoryStatusEx(ref mem))
        {
            ramTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            var usedBytes = mem.ullTotalPhys > mem.ullAvailPhys ? mem.ullTotalPhys - mem.ullAvailPhys : 0;
            ramUsedGb = usedBytes / (1024.0 * 1024.0 * 1024.0);
            ramPct = (int)mem.dwMemoryLoad;
        }

        double diskFreeGb = 0;
        double diskTotalGb = 0;
        try
        {
            var sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(sysRoot);
            if (drive.IsReady)
            {
                diskFreeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                diskTotalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
            }
        }
        catch
        {
            // Ignore drive access errors
        }

        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var uptimeText = uptime.Days > 0
            ? $"{uptime.Days} d {uptime.Hours} godz. {uptime.Minutes} min"
            : $"{uptime.Hours} godz. {uptime.Minutes} min";

        return new PcStatsSnapshot(
            CpuPercent: cpu,
            RamPercent: ramPct,
            RamUsedGb: Math.Round(ramUsedGb, 1),
            RamTotalGb: Math.Round(ramTotalGb, 1),
            DiskFreeGb: Math.Round(diskFreeGb, 1),
            DiskTotalGb: Math.Round(diskTotalGb, 1),
            LogicalProcessors: Environment.ProcessorCount,
            UptimeText: uptimeText,
            MachineName: Environment.MachineName);
    }

    private async Task<int> SampleCpuPercentAsync(CancellationToken ct)
    {
        if (!GetSystemTimes(out var idle1, out var kernel1, out var user1))
        {
            return 0;
        }

        if (!_hasCpuBaseline)
        {
            await Task.Delay(160, ct);
            if (!GetSystemTimes(out var idle2, out var kernel2, out var user2))
            {
                return 0;
            }

            _prevIdle = idle2.ToUInt64();
            _prevKernel = kernel2.ToUInt64();
            _prevUser = user2.ToUInt64();
            _hasCpuBaseline = true;
            return ComputeCpu(idle1.ToUInt64(), kernel1.ToUInt64(), user1.ToUInt64(), _prevIdle, _prevKernel, _prevUser);
        }

        var curIdle = idle1.ToUInt64();
        var curKernel = kernel1.ToUInt64();
        var curUser = user1.ToUInt64();
        var pct = ComputeCpu(_prevIdle, _prevKernel, _prevUser, curIdle, curKernel, curUser);
        _prevIdle = curIdle;
        _prevKernel = curKernel;
        _prevUser = curUser;
        return pct;
    }

    private static int ComputeCpu(ulong idle1, ulong kernel1, ulong user1, ulong idle2, ulong kernel2, ulong user2)
    {
        var idleDelta = idle2 >= idle1 ? idle2 - idle1 : 0;
        var kernelDelta = kernel2 >= kernel1 ? kernel2 - kernel1 : 0;
        var userDelta = user2 >= user1 ? user2 - user1 : 0;
        var total = kernelDelta + userDelta;
        if (total == 0) return 0;
        var busy = total > idleDelta ? total - idleDelta : 0;
        return (int)Math.Clamp(Math.Round((double)busy * 100.0 / total), 0, 100);
    }
}
