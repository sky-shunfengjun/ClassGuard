using ClassGuard.Models;

namespace ClassGuard.Services;

internal sealed record ClassGuardBuiltInProcess(
    string DisplayName,
    IReadOnlyList<string> ProcessNames,
    Func<ClassGuardSettings, bool> IsEnabled);

internal static class ClassGuardProcessCatalog
{
    public static IReadOnlyList<ClassGuardBuiltInProcess> BuiltInProcesses { get; } =
    [
        new("QQ", ["QQ"], settings => settings.CheckQQ),
        new("微信", ["WeChat", "Weixin"], settings => settings.CheckWeChat),
        new("企业微信", ["WXWork"], settings => settings.CheckWeCom),
        new("飞书", ["Feishu", "Lark"], settings => settings.CheckFeishu)
    ];
}
