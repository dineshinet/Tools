using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server;

internal static class ParentProcessResolver
{
    public static int GetParentProcessId(ILogger? logger = null)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return GetParentProcessIdForWindows(logger);
            }
            if (OperatingSystem.IsLinux())
            {
                return GetParentProcessIdForLinux(logger);
            }

            logger?.LogWarning("Parent process resolution is not supported on this OS.");
            return 0;

        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to get parent process ID.");
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr ExitStatus;
        public IntPtr PebBaseAddress;
        public IntPtr AffinityMask;
        public IntPtr BasePriority;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass, ref ProcessBasicInformation processInformation, int processInformationLength, out int returnLength);

    private const int ProcessBasicInformationClass = 0;

    private static int GetParentProcessIdForWindows(ILogger? logger)
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        var information = default(ProcessBasicInformation);
        var status = NtQueryInformationProcess(currentProcess.Handle, ProcessBasicInformationClass, ref information, Marshal.SizeOf<ProcessBasicInformation>(), out _);
        if (status != 0)
        {
            logger?.LogError("NtQueryInformationProcess failed with status {Status}", status);
            return 0;
        }
        return information.InheritedFromUniqueProcessId.ToInt32();
    }

    private static int GetParentProcessIdForLinux(ILogger? logger)
    {
        try
        {
            var stat = File.ReadAllText("/proc/self/stat");
            var commEnd = stat.LastIndexOf(')');
            if (commEnd < 0 || commEnd + 1 >= stat.Length)
            {
                logger?.LogWarning("Unexpected format of /proc/self/stat: {Stat}", stat);
                return 0;
            }

            var fields = stat[(commEnd + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 2 || !int.TryParse(fields[1], out var ppid))
            {
                logger?.LogWarning("Unexpected number of fields in /proc/self/stat: {FieldsCount}", fields.Length);
                return 0;
            }
            return ppid;

        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to get parent process ID on Linux.");
            return 0;
        }
    }
}
