using System.Diagnostics;
using ClassGuard.Models;
using ClassGuard.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGuard.Tests;

public sealed class WindowsClassGuardSystemProbeTests
{
    [Fact]
    public void RealProbeFindsCurrentTestProcessForCustomCheck()
    {
        using var currentProcess = Process.GetCurrentProcess();
        var settings = new ClassGuardSettings
        {
            CheckUsbDrive = false,
            CheckQQ = false,
            CheckWeChat = false,
            CheckWeCom = false,
            CheckFeishu = false
        };
        settings.AddCustomProcess(new CustomProcessSetting
        {
            DisplayName = "当前测试程序",
            ProcessName = currentProcess.ProcessName
        });
        var probe = new WindowsClassGuardSystemProbe(
            NullLogger<WindowsClassGuardSystemProbe>.Instance);
        var inspector = new ClassGuardInspector(probe);

        var findings = inspector.FindItemsToRemind(settings);

        Assert.Equal(["当前测试程序"], findings);
    }
}
