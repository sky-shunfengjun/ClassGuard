using ClassGuard.Models;
using ClassGuard.Services;

namespace ClassGuard.Tests;

public sealed class CustomProcessRulesTests
{
    [Fact]
    public void NormalizesWhitespaceAndOptionalExeExtension()
    {
        var succeeded = CustomProcessRules.TryNormalize(
            "  记事本  ",
            "  notepad.EXE  ",
            [],
            out var normalized,
            out var errorMessage);

        Assert.True(succeeded, errorMessage);
        Assert.Equal("记事本", normalized!.DisplayName);
        Assert.Equal("notepad", normalized.ProcessName);
    }

    [Theory]
    [InlineData("", "notepad", "请输入显示名称")]
    [InlineData("记事本", "", "请输入进程名称")]
    [InlineData("记事本", "C:\\Windows\\notepad.exe", "完整路径")]
    [InlineData("记事本", "note?pad.exe", "特殊文件名字符")]
    public void RejectsInvalidInput(string displayName, string processName, string expectedMessagePart)
    {
        var succeeded = CustomProcessRules.TryNormalize(
            displayName,
            processName,
            [],
            out _,
            out var errorMessage);

        Assert.False(succeeded);
        Assert.Contains(expectedMessagePart, errorMessage);
    }

    [Fact]
    public void RejectsValuesOverMaximumLengths()
    {
        Assert.False(CustomProcessRules.TryNormalize(
            new string('名', CustomProcessRules.MaximumDisplayNameLength + 1),
            "notepad",
            [],
            out _,
            out var displayNameError));
        Assert.Contains(CustomProcessRules.MaximumDisplayNameLength.ToString(), displayNameError);

        Assert.False(CustomProcessRules.TryNormalize(
            "记事本",
            new string('p', CustomProcessRules.MaximumProcessNameLength + 1),
            [],
            out _,
            out var processNameError));
        Assert.Contains(CustomProcessRules.MaximumProcessNameLength.ToString(), processNameError);
    }

    [Theory]
    [InlineData("QQ", "other", "内置检查项目")]
    [InlineData("其他软件", "weixin.exe", "内置检查项目")]
    public void RejectsBuiltInDisplayNamesAndProcessAliases(
        string displayName,
        string processName,
        string expectedMessagePart)
    {
        var succeeded = CustomProcessRules.TryNormalize(
            displayName,
            processName,
            [],
            out _,
            out var errorMessage);

        Assert.False(succeeded);
        Assert.Contains(expectedMessagePart, errorMessage);
    }

    [Theory]
    [InlineData("CUSTOM APP", "different", "显示名称")]
    [InlineData("不同名称", "CUSTOMPROCESS.exe", "已经添加")]
    public void RejectsCustomDuplicatesCaseInsensitively(
        string displayName,
        string processName,
        string expectedMessagePart)
    {
        CustomProcessSnapshot[] existing =
        [
            new("Custom App", "CustomProcess", true)
        ];

        var succeeded = CustomProcessRules.TryNormalize(
            displayName,
            processName,
            existing,
            out _,
            out var errorMessage);

        Assert.False(succeeded);
        Assert.Contains(expectedMessagePart, errorMessage);
    }
}
