using System.Collections.Concurrent;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Profile;
using ClassGuard.Models;
using ClassGuard.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGuard.Tests;

public sealed class ClassGuardMonitorServiceTests
{
    [Fact]
    public async Task EveryClassEnd_BreakingTimeShowsReminderThroughCompleteFlow()
    {
        await using var harness = await MonitorHarness.CreateAsync();

        harness.LessonState.EnterBreakingTime();
        await harness.PendingCheck.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, harness.Probe.ProcessReadCount);
        Assert.Equal(["QQ仍未处理，请在离开教室前检查。"], harness.ReminderService.Messages);
    }

    [Fact]
    public async Task AfterSchoolOnly_WaitsForAfterSchoolAndUsesLastSubject()
    {
        await using var harness = await MonitorHarness.CreateAsync();
        harness.SettingsStore.Settings.ReminderMode = ReminderMode.AfterSchoolOnly;

        harness.LessonState.EnterBreakingTime();

        Assert.False(harness.PendingCheck.HasPendingCheck);
        Assert.Equal(0, harness.Probe.ProcessReadCount);

        harness.LessonState.EnterAfterSchool();
        await harness.PendingCheck.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, harness.Probe.ProcessReadCount);
        Assert.Single(harness.ReminderService.Messages);
    }

    [Theory]
    [InlineData(PendingReminderCancellation.NewClass)]
    [InlineData(PendingReminderCancellation.DisableReminder)]
    [InlineData(PendingReminderCancellation.ExcludeSubject)]
    public async Task QueuedReminder_IsDiscardedWhenItBecomesInvalid(
        PendingReminderCancellation cancellation)
    {
        var reminderService = new FakeReminderService { PauseBeforeDisplay = true };
        await using var harness = await MonitorHarness.CreateAsync(reminderService: reminderService);

        harness.LessonState.EnterBreakingTime();
        await reminderService.DisplayQueued.Task.WaitAsync(TimeSpan.FromSeconds(5));

        switch (cancellation)
        {
            case PendingReminderCancellation.NewClass:
                harness.LessonState.EnterClass(harness.Subject);
                break;
            case PendingReminderCancellation.DisableReminder:
                harness.SettingsStore.Settings.IsEnabled = false;
                break;
            case PendingReminderCancellation.ExcludeSubject:
                Assert.True(harness.SettingsStore.SetSubjectExcluded(harness.SubjectKey, true));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(cancellation), cancellation, null);
        }

        reminderService.AllowDisplay.TrySetResult();
        await harness.PendingCheck.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, harness.Probe.ProcessReadCount);
        Assert.Empty(reminderService.Messages);
    }

    [Fact]
    public async Task SubjectExcludedDuringDelay_CancelsBeforeSystemInspection()
    {
        var controlledDelay = new ControlledDelay();
        await using var harness = await MonitorHarness.CreateAsync(controlledDelay.WaitAsync);

        harness.LessonState.EnterBreakingTime();
        await controlledDelay.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(harness.SettingsStore.SetSubjectExcluded(harness.SubjectKey, true));
        await harness.PendingCheck.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, harness.Probe.ProcessReadCount);
        Assert.Empty(harness.ReminderService.Messages);
    }

    public enum PendingReminderCancellation
    {
        NewClass,
        DisableReminder,
        ExcludeSubject
    }

    private sealed class MonitorHarness : IAsyncDisposable
    {
        private readonly string _settingsDirectory;

        private MonitorHarness(
            string settingsDirectory,
            Subject subject,
            ExcludedSubjectKey subjectKey,
            FakeLessonState lessonState,
            ClassGuardSettingsStore settingsStore,
            CountingSystemProbe probe,
            ClassGuardPendingCheck pendingCheck,
            FakeReminderService reminderService,
            ClassGuardMonitorService monitor)
        {
            _settingsDirectory = settingsDirectory;
            Subject = subject;
            SubjectKey = subjectKey;
            LessonState = lessonState;
            SettingsStore = settingsStore;
            Probe = probe;
            PendingCheck = pendingCheck;
            ReminderService = reminderService;
            Monitor = monitor;
        }

        public Subject Subject { get; }

        public ExcludedSubjectKey SubjectKey { get; }

        public FakeLessonState LessonState { get; }

        public ClassGuardSettingsStore SettingsStore { get; }

        public CountingSystemProbe Probe { get; }

        public ClassGuardPendingCheck PendingCheck { get; }

        public FakeReminderService ReminderService { get; }

        private ClassGuardMonitorService Monitor { get; }

        public static async Task<MonitorHarness> CreateAsync(
            Func<TimeSpan, CancellationToken, Task>? delayAsync = null,
            FakeReminderService? reminderService = null)
        {
            var profileId = Guid.NewGuid();
            var subjectId = Guid.NewGuid();
            var subject = new Subject { Name = "数学" };
            var profile = new Profile { Id = profileId };
            profile.Subjects.Add(subjectId, subject);

            var settingsDirectory = Path.Combine(
                Path.GetTempPath(),
                $"ClassGuard.MonitorTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(settingsDirectory);

            var settingsStore = new ClassGuardSettingsStore(
                settingsDirectory,
                NullLogger<ClassGuardSettingsStore>.Instance);
            settingsStore.Settings.DelaySeconds = 0;

            var lessonState = new FakeLessonState(TimeState.OnClass, subject);
            var probe = new CountingSystemProbe(["QQ"]);
            var inspector = new ClassGuardInspector(probe);
            var catalog = new ClassGuardSubjectCatalog(
                () => profile,
                NullLogger<ClassGuardSubjectCatalog>.Instance);
            var pendingCheck = delayAsync is null
                ? new ClassGuardPendingCheck(NullLogger<ClassGuardPendingCheck>.Instance)
                : new ClassGuardPendingCheck(
                    NullLogger<ClassGuardPendingCheck>.Instance,
                    delayAsync);
            reminderService ??= new FakeReminderService();
            var monitor = new ClassGuardMonitorService(
                lessonState,
                settingsStore,
                inspector,
                catalog,
                pendingCheck,
                reminderService,
                NullLogger<ClassGuardMonitorService>.Instance);

            var harness = new MonitorHarness(
                settingsDirectory,
                subject,
                new ExcludedSubjectKey(profileId, subjectId),
                lessonState,
                settingsStore,
                probe,
                pendingCheck,
                reminderService,
                monitor);
            await monitor.StartAsync(CancellationToken.None);
            return harness;
        }

        public async ValueTask DisposeAsync()
        {
            await Monitor.StopAsync(CancellationToken.None);
            Directory.Delete(_settingsDirectory, true);
        }
    }

    private sealed class FakeLessonState(
        TimeState currentState,
        Subject? currentSubject) : IClassGuardLessonState
    {
        public TimeState CurrentState { get; private set; } = currentState;

        public Subject? CurrentSubject { get; private set; } = currentSubject;

        public event EventHandler? OnClass;

        public event EventHandler? OnBreakingTime;

        public event EventHandler? OnAfterSchool;

        public void EnterClass(Subject subject)
        {
            CurrentState = TimeState.OnClass;
            CurrentSubject = subject;
            OnClass?.Invoke(this, EventArgs.Empty);
        }

        public void EnterBreakingTime()
        {
            CurrentState = TimeState.Breaking;
            CurrentSubject = Subject.Breaking;
            OnBreakingTime?.Invoke(this, EventArgs.Empty);
        }

        public void EnterAfterSchool()
        {
            CurrentState = TimeState.AfterSchool;
            CurrentSubject = Subject.Fallback;
            OnAfterSchool?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeReminderService : IClassGuardReminderService
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public bool PauseBeforeDisplay { get; init; }

        public TaskCompletionSource DisplayQueued { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource AllowDisplay { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<string> Messages => _messages.ToArray();

        public async Task<bool> ShowReminderAsync(
            string message,
            Func<bool> canShow,
            CancellationToken cancellationToken)
        {
            DisplayQueued.TrySetResult();
            if (PauseBeforeDisplay)
            {
                await AllowDisplay.Task;
            }

            if (cancellationToken.IsCancellationRequested || !canShow())
            {
                return false;
            }

            _messages.Enqueue(message);
            return true;
        }
    }

    private sealed class CountingSystemProbe(IEnumerable<string> processNames) : IClassGuardSystemProbe
    {
        private readonly IReadOnlySet<string> _processNames =
            new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);
        private int _processReadCount;

        public int ProcessReadCount => Volatile.Read(ref _processReadCount);

        public bool HasReadyRemovableDrive() => false;

        public IReadOnlySet<string> GetRunningProcessNames()
        {
            Interlocked.Increment(ref _processReadCount);
            return _processNames;
        }
    }

    private sealed class ControlledDelay
    {
        public TaskCompletionSource Entered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
        }
    }
}
