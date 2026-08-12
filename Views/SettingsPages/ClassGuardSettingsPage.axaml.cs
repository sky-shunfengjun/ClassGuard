using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Controls;
using ClassIsland.Shared;
using ClassIsland.Shared.Models.Profile;
using ClassGuard.Models;
using ClassGuard.Services;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Views.SettingsPages;

[SettingsPageInfo("classguard.settings", "ClassGuard 离班提醒", "\uef4f", "\uef4e")]
public partial class ClassGuardSettingsPage : SettingsPageBase
{
    private readonly ClassGuardSettingsStore _settingsStore;
    private readonly ClassGuardInspector _inspector;
    private readonly IClassGuardReminderService _reminderService;
    private readonly ClassGuardSubjectCatalog _subjectCatalog;
    private readonly IProfileService _profileService;
    private readonly ILessonsService _lessonsService;
    private readonly ILogger<ClassGuardSettingsPage> _logger;
    private readonly ObservableCollection<SubjectExclusionOption> _subjectOptions = [];
    private Profile? _observedProfile;
    private INotifyCollectionChanged? _observedSubjects;
    private readonly List<Subject> _observedSubjectItems = [];
    private bool _isObservingProfile;

    public ClassGuardSettingsPage()
    {
        InitializeComponent();
        _settingsStore = IAppHost.GetService<ClassGuardSettingsStore>();
        _inspector = IAppHost.GetService<ClassGuardInspector>();
        _reminderService = IAppHost.GetService<IClassGuardReminderService>();
        _subjectCatalog = IAppHost.GetService<ClassGuardSubjectCatalog>();
        _profileService = IAppHost.GetService<IProfileService>();
        _lessonsService = IAppHost.GetService<ILessonsService>();
        _logger = IAppHost.GetService<ILogger<ClassGuardSettingsPage>>();
        DataContext = _settingsStore.Settings;
        ExcludedSubjectsItemsControl.ItemsSource = _subjectOptions;
        ResetExpanderStates();
        RefreshSubjectOptions();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
    {
        base.OnAttachedToVisualTree(eventArgs);
        if (_isObservingProfile)
        {
            return;
        }

        _isObservingProfile = true;
        ResetExpanderStates();
        _lessonsService.PropertyChanged += LessonsServiceOnPropertyChanged;
        ObserveCurrentProfile(force: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
    {
        if (_isObservingProfile)
        {
            _lessonsService.PropertyChanged -= LessonsServiceOnPropertyChanged;
            StopObservingProfile();
            _isObservingProfile = false;
        }

        base.OnDetachedFromVisualTree(eventArgs);
    }

    private async void TestNotificationButton_OnClick(object? sender, RoutedEventArgs eventArgs)
    {
        var testButton = sender as Button;
        if (testButton is not null)
        {
            testButton.IsEnabled = false;
        }

        try
        {
            var findings = await Task.Run(() =>
                _inspector.FindItemsToRemind(_settingsStore.Settings));
            var wasShown = await _reminderService.ShowReminderAsync(
                ClassGuardInspector.BuildTestReminderMessage(findings),
                static () => true,
                CancellationToken.None);
            if (!wasShown)
            {
                await CommonTaskDialogs.ShowDialog(
                    "测试提醒暂时不可用",
                    "ClassGuard 的提醒服务尚未启动，请稍后再试。",
                    this);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "发送 ClassGuard 测试提醒时发生错误。");
            await CommonTaskDialogs.ShowDialog(
                "测试提醒发送失败",
                "检查或显示提醒时发生错误，请稍后重试并查看 ClassIsland 日志。",
                this);
        }
        finally
        {
            if (testButton is not null)
            {
                testButton.IsEnabled = true;
            }
        }
    }

    private async void AddCustomProcessButton_OnClick(object? sender, RoutedEventArgs eventArgs) =>
        await ShowCustomProcessDialogAsync(null);

    private async void EditCustomProcessButton_OnClick(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { DataContext: CustomProcessSetting process })
        {
            await ShowCustomProcessDialogAsync(process);
        }
    }

    private async void DeleteCustomProcessButton_OnClick(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is not Button { DataContext: CustomProcessSetting process })
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "删除自定义软件",
            Content = $"确定要删除“{process.DisplayName}”吗？删除后需要重新添加才能恢复。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消"
        };

        var result = await dialog.ShowAsync(TopLevel.GetTopLevel(this));
        if (result == ContentDialogResult.Primary && !_settingsStore.RemoveCustomProcess(process))
        {
            await CommonTaskDialogs.ShowDialog(
                "删除失败",
                "找不到这个自定义项目，请关闭设置页后重试。",
                this);
        }
    }

    private async Task ShowCustomProcessDialogAsync(CustomProcessSetting? process)
    {
        var displayNameBox = new TextBox
        {
            MaxLength = CustomProcessRules.MaximumDisplayNameLength,
            Text = process?.DisplayName ?? string.Empty,
            Watermark = "例如：希沃白板"
        };
        var processNameBox = new TextBox
        {
            MaxLength = CustomProcessRules.MaximumProcessNameLength + 4,
            Text = process is null ? string.Empty : $"{process.ProcessName}.exe",
            Watermark = "例如：EasiNote.exe"
        };
        var errorText = new TextBlock
        {
            Foreground = Brushes.IndianRed,
            IsVisible = false,
            TextWrapping = TextWrapping.Wrap
        };

        var content = new StackPanel
        {
            MinWidth = 360,
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "显示名称" },
                displayNameBox,
                new TextBlock
                {
                    Margin = new Avalonia.Thickness(0, 6, 0, 0),
                    Text = "进程名称"
                },
                processNameBox,
                new TextBlock
                {
                    Opacity = 0.65,
                    Text = "可在任务管理器的“详细信息”中查看。",
                    TextWrapping = TextWrapping.Wrap
                },
                errorText
            }
        };

        var dialog = new ContentDialog
        {
            Title = process is null ? "添加自定义软件" : "修改自定义软件",
            Content = content,
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary
        };

        dialog.PrimaryButtonClick += (_, args) =>
        {
            var succeeded = process is null
                ? _settingsStore.TryAddCustomProcess(
                    displayNameBox.Text,
                    processNameBox.Text,
                    out var errorMessage)
                : _settingsStore.TryUpdateCustomProcess(
                    process,
                    displayNameBox.Text,
                    processNameBox.Text,
                    out errorMessage);

            if (succeeded)
            {
                return;
            }

            args.Cancel = true;
            errorText.Text = errorMessage;
            errorText.IsVisible = true;
        };

        await dialog.ShowAsync(TopLevel.GetTopLevel(this));
    }

    private void LessonsServiceOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) =>
        ObserveCurrentProfile();

    private void ObserveCurrentProfile(bool force = false)
    {
        var currentProfile = _profileService.Profile;
        if (!force &&
            ReferenceEquals(_observedProfile, currentProfile) &&
            ReferenceEquals(_observedSubjects, currentProfile.Subjects))
        {
            return;
        }

        StopObservingProfile();
        _observedProfile = currentProfile;
        _observedProfile.PropertyChanged += ProfileOnPropertyChanged;
        _observedSubjects = currentProfile.Subjects;
        _observedSubjects.CollectionChanged += SubjectsOnCollectionChanged;
        ObserveSubjectItems(currentProfile.Subjects.Values);
        RefreshSubjectOptions();
    }

    private void StopObservingProfile()
    {
        if (_observedProfile is not null)
        {
            _observedProfile.PropertyChanged -= ProfileOnPropertyChanged;
        }

        if (_observedSubjects is not null)
        {
            _observedSubjects.CollectionChanged -= SubjectsOnCollectionChanged;
        }

        foreach (var subject in _observedSubjectItems)
        {
            subject.PropertyChanged -= SubjectOnPropertyChanged;
        }

        _observedSubjectItems.Clear();
        _observedProfile = null;
        _observedSubjects = null;
    }

    private void ObserveSubjectItems(IEnumerable<Subject> subjects)
    {
        foreach (var subject in _observedSubjectItems)
        {
            subject.PropertyChanged -= SubjectOnPropertyChanged;
        }

        _observedSubjectItems.Clear();
        foreach (var subject in subjects)
        {
            subject.PropertyChanged += SubjectOnPropertyChanged;
            _observedSubjectItems.Add(subject);
        }
    }

    private void ProfileOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(Profile.Subjects) or nameof(Profile.Id))
        {
            ObserveCurrentProfile(force: true);
        }
    }

    private void SubjectsOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        if (_observedProfile is not null)
        {
            ObserveSubjectItems(_observedProfile.Subjects.Values);
        }

        RefreshSubjectOptions();
    }

    private void SubjectOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(Subject.Name) or nameof(Subject.TeacherName))
        {
            RefreshSubjectOptions();
        }
    }

    private void RefreshSubjectOptions()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(RefreshSubjectOptions);
            return;
        }

        var subjects = _subjectCatalog.GetCurrentProfileSubjects();
        _subjectOptions.Clear();
        foreach (var subject in subjects)
        {
            _subjectOptions.Add(new SubjectExclusionOption(
                subject.Key,
                subject.DisplayName,
                _settingsStore.IsSubjectExcluded(subject.Key),
                SubjectExclusionOptionOnChanged));
        }

        var hasSubjects = _subjectOptions.Count > 0;
        ExcludedSubjectsEmptyText.IsVisible = !hasSubjects;
        ExcludedSubjectsItemsControl.IsVisible = hasSubjects;
    }

    private void SubjectExclusionOptionOnChanged(
        SubjectExclusionOption option,
        bool isExcluded) =>
        _settingsStore.SetSubjectExcluded(option.Key, isExcluded);

    private void ResetExpanderStates()
    {
        ReminderModeExpander.IsExpanded = true;
        CheckTimeExpander.IsExpanded = true;
        CheckItemsExpander.IsExpanded = true;
        ExcludedSubjectsExpander.IsExpanded = false;
    }
}
