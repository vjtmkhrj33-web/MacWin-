using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace MacWin.Core;

public class SystemStatsSnapshot
{
    public double CpuPercent { get; set; }
    public double RamPercent { get; set; }
    public double RamUsedGb { get; set; }
    public double RamTotalGb { get; set; }
    public double DiskPercent { get; set; }
    public string DiskLabel { get; set; } = "C:";
    public double NetDownKbps { get; set; }
    public double NetUpKbps { get; set; }
    public int BatteryPercent { get; set; } = 100;
    public bool HasBattery { get; set; }
    public bool IsCharging { get; set; }
}

public class SystemMonitorService
{
    private ulong _prevIdle, _prevKernel, _prevUser;
    private long _prevBytesRecv, _prevBytesSent;
    private DateTime _prevNetTime = DateTime.UtcNow;
    private bool _initialized;

    public SystemStatsSnapshot Sample()
    {
        var snap = new SystemStatsSnapshot();

        // 1. CPU
        if (Win32Interop.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong i = FileTimeToUInt64(idle);
            ulong k = FileTimeToUInt64(kernel);
            ulong u = FileTimeToUInt64(user);

            if (_initialized)
            {
                ulong di = i - _prevIdle;
                ulong dk = k - _prevKernel;
                ulong du = u - _prevUser;
                ulong total = dk + du;
                if (total > 0)
                    snap.CpuPercent = Math.Clamp((total - di) * 100.0 / total, 0, 100);
            }
            _prevIdle = i;
            _prevKernel = k;
            _prevUser = u;
        }

        // 2. RAM
        var mem = new Win32Interop.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Win32Interop.MEMORYSTATUSEX>() };
        if (Win32Interop.GlobalMemoryStatusEx(ref mem))
        {
            snap.RamPercent = mem.dwMemoryLoad;
            snap.RamTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            snap.RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
        }

        // 3. Disk (System drive)
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                snap.DiskLabel = root.TrimEnd('\\');
                snap.DiskPercent = (drive.TotalSize - drive.TotalFreeSpace) * 100.0 / drive.TotalSize;
            }
        }
        catch { }

        // 4. Network
        try
        {
            long recv = 0, sent = 0;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                var stats = ni.GetIPv4Statistics();
                recv += stats.BytesReceived;
                sent += stats.BytesSent;
            }

            var now = DateTime.UtcNow;
            double secs = (now - _prevNetTime).TotalSeconds;
            if (_initialized && secs > 0.1)
            {
                snap.NetDownKbps = Math.Max(0, (recv - _prevBytesRecv) / 1024.0 / secs);
                snap.NetUpKbps = Math.Max(0, (sent - _prevBytesSent) / 1024.0 / secs);
            }
            _prevBytesRecv = recv;
            _prevBytesSent = sent;
            _prevNetTime = now;
        }
        catch { }

        // 5. Battery
        if (Win32Interop.GetSystemPowerStatus(out var pwr))
        {
            snap.HasBattery = (pwr.BatteryFlag & 128) == 0 && pwr.BatteryLifePercent <= 100;
            snap.BatteryPercent = snap.HasBattery ? pwr.BatteryLifePercent : 100;
            snap.IsCharging = pwr.ACLineStatus == 1;
        }

        _initialized = true;
        return snap;
    }

    public static string FormatSpeed(double kbps)
    {
        if (kbps >= 1024) return $"{kbps / 1024.0:F1} MB/s";
        return $"{kbps:F0} KB/s";
    }

    private static ulong FileTimeToUInt64(Win32Interop.FILETIME ft) =>
        ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;
}
