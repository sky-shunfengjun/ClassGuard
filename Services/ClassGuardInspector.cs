using ClassGuard.Models;

namespace ClassGuard.Services;

internal sealed class ClassGuardInspector(IClassGuardSystemProbe systemProbe)
{
    public IReadOnlyList<string> FindItemsToRemind(ClassGuardSettings settings)
    {
        var findings = new List<string>();
        var customProcesses = settings.GetCustomProcessesSnapshot();

        if (settings.CheckUsbDrive && systemProbe.HasReadyRemovableDrive())
        {
            findings.Add("U 盘");
        }

        if (ClassGuardProcessCatalog.BuiltInProcesses.Any(process => process.IsEnabled(settings)) ||
            customProcesses.Any(process => process.IsEnabled))
        {
            var runningProcesses = systemProbe.GetRunningProcessNames();
            foreach (var process in ClassGuardProcessCatalog.BuiltInProcesses)
            {
                if (process.IsEnabled(settings) &&
                    process.ProcessNames.Any(runningProcesses.Contains))
                {
                    findings.Add(process.DisplayName);
                }
            }

            foreach (var process in customProcesses)
            {
                if (process.IsEnabled && runningProcesses.Contains(process.ProcessName))
                {
                    findings.Add(process.DisplayName);
                }
            }
        }

        return findings;
    }

    public static string BuildReminderMessage(IReadOnlyCollection<string> findings) =>
        $"{string.Join("、", findings)}仍未处理，请在离开教室前检查。";

    public static string BuildTestReminderMessage(IReadOnlyCollection<string> findings) =>
        findings.Count == 0
            ? "这是一条测试消息，当前没有检测到需要提醒的项目。"
            : BuildReminderMessage(findings);
}
