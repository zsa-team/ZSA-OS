using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Win32 Job Object wrapper for ZSA OS 9.4.1 Incognito 2.0.
/// Enforces JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE so every child/grandchild process
/// launched inside the Incognito sandbox is guaranteed to be terminated cleanly
/// on ExitAndWipeIncognito() or if ZSA_OS.exe exits unexpectedly.
/// </summary>
public sealed class IncognitoJobObject : IDisposable
{
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000;
    private const uint PROCESS_SET_QUOTA = 0x0100;
    private const uint PROCESS_TERMINATE = 0x0001;

    private readonly object _lock = new();
    private IntPtr _handle;
    private bool _disposed;

    public bool IsValid => !_disposed && _handle != IntPtr.Zero;

    public IncognitoJobObject(string? jobName = null)
    {
        _handle = CreateJobObjectW(IntPtr.Zero, jobName);
        if (_handle == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            ZsaLogger.LogWarn("IncognitoJob", $"CreateJobObjectW nie powiodło się (Win32={err}).");
            return;
        }

        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            }
        };

        int length = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        IntPtr infoPtr = Marshal.AllocHGlobal(length);
        try
        {
            Marshal.StructureToPtr(info, infoPtr, false);
            if (!SetInformationJobObject(_handle, JobObjectExtendedLimitInformation, infoPtr, (uint)length))
            {
                int err = Marshal.GetLastWin32Error();
                ZsaLogger.LogWarn("IncognitoJob", $"SetInformationJobObject(KILL_ON_JOB_CLOSE) nie powiodło się (Win32={err}).");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(infoPtr);
        }
    }

    public bool AssignProcess(Process? process)
    {
        if (process is null) return false;
        try
        {
            if (process.HasExited) return false;
            return AssignProcess(process.Handle);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("IncognitoJob", $"Nie udało się przypisać procesu do Job Object: {ex.Message}");
            return false;
        }
    }

    public bool AssignProcess(IntPtr processHandle)
    {
        if (processHandle == IntPtr.Zero) return false;

        lock (_lock)
        {
            if (_disposed || _handle == IntPtr.Zero) return false;

            if (!AssignProcessToJobObject(_handle, processHandle))
            {
                int err = Marshal.GetLastWin32Error();
                // ERROR_ACCESS_DENIED (5) is expected if process already belongs to an incompatible job or is elevated
                if (err != 5)
                {
                    ZsaLogger.LogWarn("IncognitoJob", $"AssignProcessToJobObject nie powiodło się (Win32={err}).");
                }
                return false;
            }
            return true;
        }
    }

    public bool AssignProcessId(int pid)
    {
        if (pid <= 0 || pid == Environment.ProcessId) return false;

        IntPtr hProc = OpenProcess(PROCESS_SET_QUOTA | PROCESS_TERMINATE, false, (uint)pid);
        if (hProc == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return AssignProcess(hProc);
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    public bool Terminate(uint exitCode = 1)
    {
        lock (_lock)
        {
            if (_disposed || _handle == IntPtr.Zero) return false;
            try
            {
                bool ok = TerminateJobObject(_handle, exitCode);
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    ZsaLogger.LogWarn("IncognitoJob", $"TerminateJobObject zwróciło błąd (Win32={err}).");
                }
                return ok;
            }
            catch (Win32Exception ex)
            {
                ZsaLogger.LogWarn("IncognitoJob", "Wyjątek podczas TerminateJobObject.", ex);
                return false;
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;

            if (_handle != IntPtr.Zero)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(
        IntPtr hJob,
        int jobObjectInfoClass,
        IntPtr lpJobObjectInfo,
        uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
