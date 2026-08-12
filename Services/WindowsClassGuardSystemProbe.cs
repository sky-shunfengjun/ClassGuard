using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

internal sealed class WindowsClassGuardSystemProbe(
    ILogger<WindowsClassGuardSystemProbe> logger) : IClassGuardSystemProbe
{
    public bool HasReadyRemovableDrive()
    {
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType == DriveType.Removable && drive.IsReady)
                    {
                        return true;
                    }
                }
                catch (IOException exception)
                {
                    logger.LogDebug(exception, "无法读取可移动磁盘 {DriveName}，已跳过。", drive.Name);
                }
                catch (UnauthorizedAccessException exception)
                {
                    logger.LogDebug(exception, "无权读取可移动磁盘 {DriveName}，已跳过。", drive.Name);
                }
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "无法枚举可移动磁盘，本次将跳过 U 盘检查。");
        }

        return false;
    }

    public IReadOnlySet<string> GetRunningProcessNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Process[] processes;

        try
        {
            processes = Process.GetProcesses();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "无法枚举正在运行的程序，本次将跳过软件检查。");
            return names;
        }

        foreach (var process in processes)
        {
            using (process)
            {
                try
                {
                    names.Add(process.ProcessName);
                }
                catch (Exception exception)
                {
                    logger.LogDebug(exception, "无法读取某个程序的名称，已跳过。");
                }
            }
        }

        return names;
    }
}
