using ClassGuard.Models;

namespace ClassGuard.Services;

internal sealed record NormalizedCustomProcess(string DisplayName, string ProcessName);

internal static class CustomProcessRules
{
    public const int MaximumDisplayNameLength = 40;
    public const int MaximumProcessNameLength = 128;

    public static bool TryNormalize(
        string? displayName,
        string? processName,
        IEnumerable<CustomProcessSnapshot> existingProcesses,
        out NormalizedCustomProcess? normalized,
        out string errorMessage)
    {
        var normalizedDisplayName = displayName?.Trim() ?? string.Empty;
        if (normalizedDisplayName.Length == 0)
        {
            return Fail("请输入显示名称。", out normalized, out errorMessage);
        }

        if (normalizedDisplayName.Length > MaximumDisplayNameLength)
        {
            return Fail(
                $"显示名称不能超过 {MaximumDisplayNameLength} 个字符。",
                out normalized,
                out errorMessage);
        }

        var normalizedProcessName = processName?.Trim() ?? string.Empty;
        if (normalizedProcessName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            normalizedProcessName = normalizedProcessName[..^4].TrimEnd();
        }

        if (normalizedProcessName.Length == 0)
        {
            return Fail("请输入进程名称。", out normalized, out errorMessage);
        }

        if (normalizedProcessName.Length > MaximumProcessNameLength)
        {
            return Fail(
                $"进程名称不能超过 {MaximumProcessNameLength} 个字符。",
                out normalized,
                out errorMessage);
        }

        if (normalizedProcessName is "." or ".." ||
            normalizedProcessName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return Fail(
                "请输入进程名称，不要填写程序的完整路径或包含特殊文件名字符。",
                out normalized,
                out errorMessage);
        }

        if (ClassGuardProcessCatalog.BuiltInProcesses.Any(process =>
                string.Equals(
                    process.DisplayName,
                    normalizedDisplayName,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return Fail("显示名称与内置检查项目重复。", out normalized, out errorMessage);
        }

        if (ClassGuardProcessCatalog.BuiltInProcesses
            .SelectMany(process => process.ProcessNames)
            .Any(name => string.Equals(
                name,
                normalizedProcessName,
                StringComparison.OrdinalIgnoreCase)))
        {
            return Fail("这个进程已经由内置检查项目负责检测。", out normalized, out errorMessage);
        }

        var existing = existingProcesses.ToArray();
        if (existing.Any(process => string.Equals(
                process.DisplayName,
                normalizedDisplayName,
                StringComparison.OrdinalIgnoreCase)))
        {
            return Fail("显示名称与已有自定义项目重复。", out normalized, out errorMessage);
        }

        if (existing.Any(process => string.Equals(
                process.ProcessName,
                normalizedProcessName,
                StringComparison.OrdinalIgnoreCase)))
        {
            return Fail("这个进程已经添加过了。", out normalized, out errorMessage);
        }

        normalized = new NormalizedCustomProcess(normalizedDisplayName, normalizedProcessName);
        errorMessage = string.Empty;
        return true;
    }

    private static bool Fail(
        string message,
        out NormalizedCustomProcess? normalized,
        out string errorMessage)
    {
        normalized = null;
        errorMessage = message;
        return false;
    }
}
