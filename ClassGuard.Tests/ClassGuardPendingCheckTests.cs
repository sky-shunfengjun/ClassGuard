using ClassGuard.Services;
using ClassGuard.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGuard.Tests;

public sealed class ClassGuardPendingCheckTests
{
    [Fact]
    public async Task Schedule_ExecutesActionAndClearsPendingState()
    {
        var executed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduler = new ClassGuardPendingCheck(
            NullLogger<ClassGuardPendingCheck>.Instance,
            (_, _) => Task.CompletedTask);

        scheduler.Schedule(
            TimeSpan.Zero,
            _ =>
            {
                executed.TrySetResult();
                return Task.CompletedTask;
            },
            "测试检查");

        await executed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await scheduler.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(scheduler.HasPendingCheck);
    }

    [Fact]
    public async Task Cancel_PreventsPendingAction()
    {
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var actionCalls = 0;
        var scheduler = new ClassGuardPendingCheck(
            NullLogger<ClassGuardPendingCheck>.Instance,
            async (_, cancellationToken) =>
            {
                delayEntered.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            });

        scheduler.Schedule(
            TimeSpan.FromMinutes(1),
            _ =>
            {
                Interlocked.Increment(ref actionCalls);
                return Task.CompletedTask;
            },
            "待取消检查");

        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var completion = scheduler.WaitForIdleAsync();

        Assert.True(scheduler.Cancel("测试取消"));
        await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, Volatile.Read(ref actionCalls));
        Assert.False(scheduler.HasPendingCheck);
    }

    [Fact]
    public async Task Schedule_ReplacesPreviousPendingAction()
    {
        var firstDelayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondActionExecuted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayCalls = 0;
        var firstActionCalls = 0;
        var scheduler = new ClassGuardPendingCheck(
            NullLogger<ClassGuardPendingCheck>.Instance,
            async (_, cancellationToken) =>
            {
                if (Interlocked.Increment(ref delayCalls) == 1)
                {
                    firstDelayEntered.TrySetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
            });

        scheduler.Schedule(
            TimeSpan.FromMinutes(1),
            _ =>
            {
                Interlocked.Increment(ref firstActionCalls);
                return Task.CompletedTask;
            },
            "第一次检查");

        await firstDelayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var firstCompletion = scheduler.WaitForIdleAsync();

        scheduler.Schedule(
            TimeSpan.Zero,
            _ =>
            {
                secondActionExecuted.TrySetResult();
                return Task.CompletedTask;
            },
            "第二次检查");

        await firstCompletion.WaitAsync(TimeSpan.FromSeconds(5));
        await secondActionExecuted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await scheduler.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, Volatile.Read(ref firstActionCalls));
        Assert.False(scheduler.HasPendingCheck);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public async Task InspectorReadsSoftwareStateOnlyAfterDelay(
        bool isRunningBeforeDelay,
        bool isRunningAfterDelay,
        bool expectsFinding)
    {
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new MutableSystemProbe(isRunningBeforeDelay ? ["QQ"] : []);
        var inspector = new ClassGuardInspector(probe);
        IReadOnlyList<string>? findings = null;
        var scheduler = new ClassGuardPendingCheck(
            NullLogger<ClassGuardPendingCheck>.Instance,
            async (_, cancellationToken) =>
            {
                delayEntered.TrySetResult();
                await releaseDelay.Task.WaitAsync(cancellationToken);
            });

        scheduler.Schedule(
            TimeSpan.FromMinutes(1),
            _ =>
            {
                findings = inspector.FindItemsToRemind(new ClassGuardSettings
                {
                    CheckUsbDrive = false,
                    CheckWeChat = false,
                    CheckWeCom = false,
                    CheckFeishu = false
                });
                return Task.CompletedTask;
            },
            "延时后读取状态");

        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        probe.SetProcesses(isRunningAfterDelay ? ["QQ"] : []);
        releaseDelay.TrySetResult();
        await scheduler.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.NotNull(findings);
        Assert.Equal(expectsFinding, findings.Contains("QQ"));
        Assert.Equal(1, probe.ProcessReadCount);
    }

    [Fact]
    public async Task ExclusionAddedDuringDelaySkipsSystemInspection()
    {
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subjectKey = new ExcludedSubjectKey(Guid.NewGuid(), Guid.NewGuid());
        var settings = new ClassGuardSettings();
        var probe = new MutableSystemProbe(["QQ"]);
        var inspector = new ClassGuardInspector(probe);
        var scheduler = new ClassGuardPendingCheck(
            NullLogger<ClassGuardPendingCheck>.Instance,
            async (_, cancellationToken) =>
            {
                delayEntered.TrySetResult();
                await releaseDelay.Task.WaitAsync(cancellationToken);
            });

        scheduler.Schedule(
            TimeSpan.FromMinutes(1),
            _ =>
            {
                if (!settings.IsSubjectExcluded(subjectKey))
                {
                    inspector.FindItemsToRemind(settings);
                }

                return Task.CompletedTask;
            },
            "等待期间排除课程");

        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        settings.SetSubjectExcluded(subjectKey, true);
        releaseDelay.TrySetResult();
        await scheduler.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, probe.ProcessReadCount);
    }

    private sealed class MutableSystemProbe(IEnumerable<string> processNames) : IClassGuardSystemProbe
    {
        private IReadOnlySet<string> _processNames = CreateSet(processNames);

        public int ProcessReadCount { get; private set; }

        public bool HasReadyRemovableDrive() => false;

        public IReadOnlySet<string> GetRunningProcessNames()
        {
            ProcessReadCount++;
            return _processNames;
        }

        public void SetProcesses(IEnumerable<string> processNames) =>
            _processNames = CreateSet(processNames);

        private static IReadOnlySet<string> CreateSet(IEnumerable<string> processNames) =>
            new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);
    }
}
