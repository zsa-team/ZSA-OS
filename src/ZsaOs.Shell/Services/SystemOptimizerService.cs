using System.Diagnostics;
using System.Runtime.InteropServices;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record SystemOptimizationReport(
    int ProcessesStopped,
    double RamFreedMb,
    bool IsWeakPc,
    List<string> StoppedNames,
    string Summary);

/// <summary>
/// Safe system optimizer for ZSA OS 9.4.3.
/// Detects weak school PCs (<= 4 logical CPUs or <= 8 GB RAM), optionally stops a strictly
/// allowlisted set of consumer Windows bloatware processes (NEVER system/shell/dev processes),
/// trims ZSA Shell working set via EmptyWorkingSet/SetProcessWorkingSetSize, and raises Shell priority.
/// </summary>
public sealed class SystemOptimizerService
{
    private const ulong WeakPcRamThresholdBytes = 8UL * 1024UL * 1024UL * 1024UL;

    private static readonly HashSet<string> SafeConsumerBloatware = new(StringComparer.OrdinalIgnoreCase)
    {
        "widgets",
        "widgetservice",
        "gamebar",
        "gamebarpresencewriter",
        "xboxpcapp",
        "phoneexperiencehost",
        "yourphone",
        "cortana",
        "copilot",
        "skypeapp",
        "ms-teams"
    };

    private static readonly HashSet<string> NeverKillProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "csrss",
        "dwm",
        "explorer",
        "lsass",
        "svchost",
        "services",
        "wininit",
        "smss",
        "audiodg",
        "securityhealthservice",
        "zsa_os",
        "zsaos.shell",
        "msedgewebview2",
        "devenv",
        "code",
        "rider64",
        "idea64",
        "pycharm64",
        "webstorm64",
        "clion64",
        "windowsterminal",
        "wt",
        "powershell",
        "pwsh",
        "cmd",
        "dotnet",
        "node",
        "git",
        "conhost",
        "system",
        "idle",
        "registry",
        "fontdrvhost",
        "sihost",
        "taskhostw",
        "ctfmon"
    };

    public bool IsWeakPc { get; }

    public SystemOptimizerService()
    {
        IsWeakPc = DetectWeakPc();
    }

    public bool DetectWeakPc()
    {
        if (Environment.ProcessorCount <= 4)
        {
            return true;
        }

        ulong totalRamBytes = GetTotalPhysicalRamBytes();
        return totalRamBytes > 0 && totalRamBytes <= WeakPcRamThresholdBytes;
    }

    public SystemOptimizationReport OptimizeSystem(bool killWindowsBloat, bool killOneDrive = false)
    {
        bool isWeakPc = DetectWeakPc();
        var stoppedNames = new List<string>();
        int processesStopped = 0;
        long bytesFreed = 0;

        int ownPid = Environment.ProcessId;

        if (killWindowsBloat)
        {
            Process[] allProcesses;
            try
            {
                allProcesses = Process.GetProcesses();
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Optimizer", "Nie udało się pobrać listy procesów do optymalizacji.", ex);
                allProcesses = Array.Empty<Process>();
            }

            try
            {
                foreach (var proc in allProcesses)
                {
                    try
                    {
                        if (proc.Id <= 4 || proc.Id == ownPid) continue;
                        string normName = NormalizeProcessName(proc.ProcessName);
                        if (string.IsNullOrWhiteSpace(normName)) continue;

                        // Defense-in-depth: never touch protected system, shell, WebView2, or IDE/dev tools
                        if (NeverKillProcesses.Contains(normName)) continue;

                        bool allowed = SafeConsumerBloatware.Contains(normName) ||
                                       (killOneDrive && string.Equals(normName, "onedrive", StringComparison.OrdinalIgnoreCase));
                        if (!allowed) continue;

                        long ws = 0;
                        try { ws = Math.Max(0L, proc.WorkingSet64); } catch { }

                        proc.Kill(entireProcessTree: false);
                        try { proc.WaitForExit(400); } catch { }

                        processesStopped++;
                        bytesFreed += ws;
                        if (!stoppedNames.Contains(proc.ProcessName, StringComparer.OrdinalIgnoreCase))
                        {
                            stoppedNames.Add(proc.ProcessName);
                        }
                    }
                    catch
                    {
                        // Process exited or access denied — safely skip
                    }
                }
            }
            finally
            {
                foreach (var proc in allProcesses)
                {
                    try { proc.Dispose(); } catch { }
                }
            }
        }

        // Trim current ZSA Shell working set and elevate UI responsiveness
        long ownBeforeWs = 0;
        long ownAfterWs = 0;
        try
        {
            using var current = Process.GetCurrentProcess();
            ownBeforeWs = current.WorkingSet64;

            try
            {
                current.PriorityClass = ProcessPriorityClass.AboveNormal;
            }
            catch
            {
                // Non-fatal if OS policy restricts priority change
            }

            IntPtr hCurrent = GetCurrentProcess();
            try { EmptyWorkingSet(hCurrent); } catch { }
            try { SetProcessWorkingSetSize(hCurrent, new IntPtr(-1), new IntPtr(-1)); } catch { }

            current.Refresh();
            ownAfterWs = current.WorkingSet64;
            if (ownBeforeWs > ownAfterWs)
            {
                bytesFreed += (ownBeforeWs - ownAfterWs);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Optimizer", "Błąd podczas przycinania pamięci roboczej ZSA Shell.", ex);
        }

        double ramFreedMb = Math.Round(Math.Max(0.0, bytesFreed / (1024.0 * 1024.0)), 1);
        string pcProfile = isWeakPc ? "Tryb Lekki (słabszy PC)" : "Tryb Standardowy";
        string summary = processesStopped > 0
            ? $"Zoptymalizowano system ({pcProfile}): zatrzymano {processesStopped} procesów w tle ({string.Join(", ", stoppedNames)}), zwolniono ~{ramFreedMb:0.0} MB RAM."
            : $"Zoptymalizowano pamięć roboczą ZSA OS ({pcProfile}): zwolniono ~{ramFreedMb:0.0} MB RAM.";

        ZsaLogger.LogInfo("Optimizer", summary);

        return new SystemOptimizationReport(
            ProcessesStopped: processesStopped,
            RamFreedMb: ramFreedMb,
            IsWeakPc: isWeakPc,
            StoppedNames: stoppedNames,
            Summary: summary);
    }

    private static ulong GetTotalPhysicalRamBytes()
    {
        try
        {
            var mem = new ShellWin32.MEMORYSTATUSEX
            {
                dwLength = (uint)Marshal.SizeOf<ShellWin32.MEMORYSTATUSEX>()
            };
            if (ShellWin32.GlobalMemoryStatusEx(ref mem))
            {
                return mem.ullTotalPhys;
            }
        }
        catch
        {
            // Fallback below
        }
        return 0;
    }

    private static string NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string trimmed = name.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }
        return trimmed;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);
}
