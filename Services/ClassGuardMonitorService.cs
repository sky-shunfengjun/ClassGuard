using System.ComponentModel;
using ClassIsland.Shared.Enums;
using ClassGuard.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

internal sealed class ClassGuardMonitorService : IHostedService
{
    private readonly IClassGuardLessonState _lessonState;
    private readonly ClassGuardSettingsStore _settingsStore;
    private readonly ClassGuardInspector _inspector;
    private readonly ClassGuardSubjectCatalog _subjectCatalog;
    private readonly ClassGuardPendingCheck _pendingCheck;
    private readonly IClassGuardReminderService _reminderService;
    private readonly ILogger<ClassGuardMonitorService> _logger;
    private readonly object _stateLock = new();

    private bool _isStopping;
    private ClassGuardCourseState _courseState;
    private ClassGuardSubjectReference? _pendingSubject;

    public ClassGuardMonitorService(
        IClassGuardLessonState lessonState,
        ClassGuardSettingsStore settingsStore,
        ClassGuardInspector inspector,
        ClassGuardSubjectCatalog subjectCatalog,
        ClassGuardPendingCheck pendingCheck,
        IClassGuardReminderService reminderService,
        ILogger<ClassGuardMonitorService> logger)
    {
        _lessonState = lessonState;
        _settingsStore = settingsStore;
        _inspector = inspector;
        _subjectCatalog = subjectCatalog;
        _pendingCheck = pendingCheck;
        _reminderService = reminderService;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        lock (_stateLock)
        {
            _isStopping = false;
            var isInClass = _lessonState.CurrentState == TimeState.OnClass;
            _courseState = ClassGuardCourseStateTransitions.Initialize(
                isInClass,
                isInClass ? _subjectCatalog.TryResolve(_lessonState.CurrentSubject) : null);
            _pendingSubject = null;
        }

        _lessonState.OnClass += LessonsServiceOnClass;
        _lessonState.OnBreakingTime += LessonsServiceOnBreakingTime;
        _lessonState.OnAfterSchool += LessonsServiceOnAfterSchool;
        _settingsStore.Settings.PropertyChanged += SettingsOnPropertyChanged;

        _logger.LogInformation(
            "ClassGuard 离班检查服务已启动，提醒模式为 {ReminderMode}。",
            _settingsStore.Settings.ReminderMode);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_stateLock)
        {
            _isStopping = true;
            _courseState = default;
            _pendingSubject = null;
        }

        _lessonState.OnClass -= LessonsServiceOnClass;
        _lessonState.OnBreakingTime -= LessonsServiceOnBreakingTime;
        _lessonState.OnAfterSchool -= LessonsServiceOnAfterSchool;
        _settingsStore.Settings.PropertyChanged -= SettingsOnPropertyChanged;

        try
        {
            await _pendingCheck.CancelAndWaitAsync("插件正在停止", cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("等待离班检查停止时，应用关闭等待已超时或取消。");
        }

        _logger.LogInformation("ClassGuard 离班检查服务已停止。");
    }

    private void LessonsServiceOnClass(object? sender, EventArgs eventArgs)
    {
        var subject = _subjectCatalog.TryResolve(_lessonState.CurrentSubject);
        lock (_stateLock)
        {
            if (_isStopping)
            {
                return;
            }

            _courseState = ClassGuardCourseStateTransitions.StartClass(subject);
        }

        CancelPending("新一节课已经开始");
    }

    private void LessonsServiceOnBreakingTime(object? sender, EventArgs eventArgs) =>
        HandleClassEnded(ClassGuardEndEvent.BreakingTime);

    private void LessonsServiceOnAfterSchool(object? sender, EventArgs eventArgs) =>
        HandleClassEnded(ClassGuardEndEvent.AfterSchool);

    private void HandleClassEnded(ClassGuardEndEvent endEvent)
    {
        ClassGuardCourseEndContext endContext;
        lock (_stateLock)
        {
            if (_isStopping)
            {
                return;
            }

            endContext = ClassGuardCourseStateTransitions.EndClass(_courseState, endEvent);
            _courseState = endContext.NextState;
        }

        var wasInClass = endContext.WasInClass;
        var endedSubject = endContext.EndedSubject;

        var settings = _settingsStore.Settings;
        if (!settings.IsEnabled)
        {
            _logger.LogDebug("离班提醒已关闭，本次课程状态变化不安排检查。");
            return;
        }

        if (!ClassGuardTriggerPolicy.ShouldSchedule(settings.ReminderMode, endEvent, wasInClass))
        {
            _logger.LogDebug(
                "课程状态变化不符合当前提醒模式：{ReminderMode}，事件 {EndEvent}。",
                settings.ReminderMode,
                endEvent);
            return;
        }

        if (endedSubject is not null && settings.IsSubjectExcluded(endedSubject.Key))
        {
            _logger.LogInformation(
                "课程 {SubjectName} 已设置为排除，本次离班检查不安排。",
                endedSubject.DisplayName);
            return;
        }

        var triggerDescription = endEvent == ClassGuardEndEvent.AfterSchool
            ? "放学后检查"
            : "下课后检查";

        lock (_stateLock)
        {
            _pendingSubject = endedSubject;
        }

        _pendingCheck.Schedule(
            TimeSpan.FromSeconds(settings.DelaySeconds),
            cancellationToken => CheckAndNotifyAsync(cancellationToken, endedSubject),
            triggerDescription);
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(ClassGuardSettings.IsEnabled) &&
            !_settingsStore.Settings.IsEnabled)
        {
            CancelPending("离班提醒已关闭");
        }

        if (eventArgs.PropertyName == nameof(ClassGuardSettings.ReminderMode))
        {
            CancelPending("提醒时机已改变");
        }

        if (eventArgs.PropertyName == nameof(ClassGuardSettings.ExcludedSubjects))
        {
            ClassGuardSubjectReference? pendingSubject;
            lock (_stateLock)
            {
                pendingSubject = _pendingSubject;
            }

            if (pendingSubject is not null &&
                _settingsStore.Settings.IsSubjectExcluded(pendingSubject.Key))
            {
                CancelPending($"课程 {pendingSubject.DisplayName} 已设置为排除");
            }
        }
    }

    private async Task CheckAndNotifyAsync(
        CancellationToken cancellationToken,
        ClassGuardSubjectReference? subject)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_lessonState.CurrentState == TimeState.OnClass ||
                !_settingsStore.Settings.IsEnabled)
            {
                _logger.LogDebug("执行检查时已上课或提醒已关闭，本次检查结束。");
                return;
            }

            if (subject is not null &&
                _settingsStore.Settings.IsSubjectExcluded(subject.Key))
            {
                _logger.LogInformation(
                    "课程 {SubjectName} 在等待期间被设置为排除，本次不执行系统检查。",
                    subject.DisplayName);
                return;
            }

            var findings = _inspector.FindItemsToRemind(_settingsStore.Settings);
            cancellationToken.ThrowIfCancellationRequested();
            if (findings.Count == 0)
            {
                _logger.LogInformation("离班检查完成，没有发现需要提醒的项目。");
                return;
            }

            var wasShown = await _reminderService.ShowReminderAsync(
                ClassGuardInspector.BuildReminderMessage(findings),
                () => CanStillShowReminder(subject),
                cancellationToken);
            if (!wasShown)
            {
                _logger.LogDebug("提醒在真正显示前已失效，本次不再显示。");
                return;
            }

            _logger.LogInformation("已显示离班提醒：{Findings}。", string.Join("、", findings));
        }
        finally
        {
            lock (_stateLock)
            {
                if (Equals(_pendingSubject, subject))
                {
                    _pendingSubject = null;
                }
            }
        }
    }

    private bool CanStillShowReminder(ClassGuardSubjectReference? subject)
    {
        lock (_stateLock)
        {
            if (_isStopping)
            {
                return false;
            }
        }

        var settings = _settingsStore.Settings;
        return _lessonState.CurrentState != TimeState.OnClass &&
               settings.IsEnabled &&
               (subject is null || !settings.IsSubjectExcluded(subject.Key));
    }

    private void CancelPending(string reason)
    {
        lock (_stateLock)
        {
            _pendingSubject = null;
        }

        _pendingCheck.Cancel(reason);
    }
}
