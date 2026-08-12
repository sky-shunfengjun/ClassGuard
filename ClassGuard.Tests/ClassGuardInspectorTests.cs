using ClassGuard.Models;
using ClassGuard.Services;

namespace ClassGuard.Tests;

public sealed class ClassGuardInspectorTests
{
    public static TheoryData<string, string> ProcessAliases => new()
    {
        { "qq", "QQ" },
        { "WeChat", "微信" },
        { "weixin", "微信" },
        { "WXWork", "企业微信" },
        { "Feishu", "飞书" },
        { "lark", "飞书" }
    };

    [Theory]
    [MemberData(nameof(ProcessAliases))]
    public void FindsSupportedProcessAliasesCaseInsensitively(string processName, string expectedFinding)
    {
        var probe = new FakeSystemProbe(false, [processName]);
        var inspector = new ClassGuardInspector(probe);

        var findings = inspector.FindItemsToRemind(new ClassGuardSettings());

        Assert.Equal([expectedFinding], findings);
    }

    [Fact]
    public void RespectsCheckSwitchesAndPreservesDisplayOrder()
    {
        var probe = new FakeSystemProbe(true, ["QQ", "Weixin", "WXWork", "Lark"]);
        var inspector = new ClassGuardInspector(probe);
        var settings = new ClassGuardSettings
        {
            CheckQQ = false,
            CheckWeCom = false
        };

        var findings = inspector.FindItemsToRemind(settings);

        Assert.Equal(["U 盘", "微信", "飞书"], findings);
    }

    [Fact]
    public void SkipsProcessEnumerationWhenAllSoftwareChecksAreDisabled()
    {
        var probe = new FakeSystemProbe(false, ["QQ"]);
        var inspector = new ClassGuardInspector(probe);
        var settings = new ClassGuardSettings
        {
            CheckUsbDrive = false,
            CheckQQ = false,
            CheckWeChat = false,
            CheckWeCom = false,
            CheckFeishu = false
        };

        var findings = inspector.FindItemsToRemind(settings);

        Assert.Empty(findings);
        Assert.Equal(0, probe.ProcessReadCount);
    }

    [Fact]
    public void BuildsCombinedReminderMessage()
    {
        var message = ClassGuardInspector.BuildReminderMessage(["U 盘", "QQ", "微信"]);

        Assert.Equal("U 盘、QQ、微信仍未处理，请在离开教室前检查。", message);
    }

    [Fact]
    public void FindsEnabledCustomProcessesCaseInsensitivelyAfterBuiltInProcesses()
    {
        var probe = new FakeSystemProbe(true, ["qq", "customtwo", "CUSTOMONE"]);
        var inspector = new ClassGuardInspector(probe);
        var settings = new ClassGuardSettings();
        settings.AddCustomProcess(new CustomProcessSetting
        {
            DisplayName = "自定义一",
            ProcessName = "CustomOne"
        });
        settings.AddCustomProcess(new CustomProcessSetting
        {
            DisplayName = "自定义二",
            ProcessName = "CustomTwo"
        });

        var findings = inspector.FindItemsToRemind(settings);

        Assert.Equal(["U 盘", "QQ", "自定义一", "自定义二"], findings);
        Assert.Equal(1, probe.ProcessReadCount);
    }

    [Fact]
    public void SkipsDisabledCustomProcesses()
    {
        var probe = new FakeSystemProbe(false, ["CustomProcess"]);
        var inspector = new ClassGuardInspector(probe);
        var settings = new ClassGuardSettings
        {
            CheckQQ = false,
            CheckWeChat = false,
            CheckWeCom = false,
            CheckFeishu = false
        };
        settings.AddCustomProcess(new CustomProcessSetting
        {
            DisplayName = "自定义软件",
            ProcessName = "CustomProcess",
            IsEnabled = false
        });

        var findings = inspector.FindItemsToRemind(settings);

        Assert.Empty(findings);
        Assert.Equal(0, probe.ProcessReadCount);
    }

    [Fact]
    public void BuildsRealOrFallbackTestReminderMessage()
    {
        Assert.Equal(
            "自定义软件仍未处理，请在离开教室前检查。",
            ClassGuardInspector.BuildTestReminderMessage(["自定义软件"]));
        Assert.Equal(
            "这是一条测试消息，当前没有检测到需要提醒的项目。",
            ClassGuardInspector.BuildTestReminderMessage([]));
    }

    private sealed class FakeSystemProbe(
        bool hasReadyRemovableDrive,
        IEnumerable<string> processNames) : IClassGuardSystemProbe
    {
        private readonly IReadOnlySet<string> _processNames =
            new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);

        public int ProcessReadCount { get; private set; }

        public bool HasReadyRemovableDrive() => hasReadyRemovableDrive;

        public IReadOnlySet<string> GetRunningProcessNames()
        {
            ProcessReadCount++;
            return _processNames;
        }
    }
}
