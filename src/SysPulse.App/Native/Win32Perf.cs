using System.Runtime.InteropServices;

namespace SysPulse.App.Native;

public static partial class Win32Perf
{
    public const uint IOCTL_DISK_PERFORMANCE = 0x00070020;
    public const uint FILE_SHARE_READ = 0x00000001;
    public const uint FILE_SHARE_WRITE = 0x00000002;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    public const int SystemProcessInformation = 5;
    public const int SystemProcessorPerformanceInformation = 8;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [LibraryImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        nint lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        nint hTemplateFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeviceIoControl(
        nint hDevice,
        uint dwIoControlCode,
        nint lpInBuffer,
        uint nInBufferSize,
        out DISK_PERFORMANCE lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        nint lpOverlapped);

    [LibraryImport("iphlpapi.dll", SetLastError = true)]
    public static partial uint GetIfTable2(out nint Table);

    [LibraryImport("iphlpapi.dll", SetLastError = true)]
    public static unsafe partial uint GetIfEntry2(ref MIB_IF_ROW2 Row);

    [LibraryImport("iphlpapi.dll")]
    public static partial void FreeMibTable(nint Memory);

    [LibraryImport("ntdll.dll")]
    public static partial int NtQuerySystemInformation(
        int SystemInformationClass,
        nint SystemInformation,
        uint SystemInformationLength,
        out uint ReturnLength);

    [LibraryImport("ntdll.dll")]
    public static partial int NtQuerySystemInformationEx(
        int SystemInformationClass,
        nint InputBuffer,
        uint InputBufferLength,
        nint SystemInformation,
        uint SystemInformationLength,
        out uint ReturnLength);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetActiveScheme(nint UserRootPowerKey, out nint ActivePolicyGuid);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSetActiveScheme(nint UserRootPowerKey, in Guid SchemeGuid);

    [LibraryImport("kernel32.dll")]
    public static partial nint LocalFree(nint hMem);
}
