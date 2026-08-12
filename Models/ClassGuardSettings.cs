using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ClassGuard.Models;

public class ClassGuardSettings : INotifyPropertyChanged
{
    private bool _isEnabled = true;
    private int _delaySeconds = 90;
    private ReminderMode _reminderMode = ReminderMode.EveryClassEnd;
    private bool _checkUsbDrive = true;
    private bool _checkQQ = true;
    private bool _checkWeChat = true;
    private bool _checkWeCom = true;
    private bool _checkFeishu = true;
    private readonly object _customProcessesLock = new();
    private ObservableCollection<CustomProcessSetting> _customProcesses = [];
    private readonly object _excludedSubjectsLock = new();
    private ObservableCollection<ExcludedSubjectSetting> _excludedSubjects = [];

    public ClassGuardSettings()
    {
        SubscribeToCustomProcesses(_customProcesses);
        _excludedSubjects.CollectionChanged += ExcludedSubjectsOnCollectionChanged;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetField(ref _isEnabled, value);
    }

    public int DelaySeconds
    {
        get => _delaySeconds;
        set => SetField(ref _delaySeconds, Math.Clamp(value, 0, 3600));
    }

    public ReminderMode ReminderMode
    {
        get => _reminderMode;
        set
        {
            if (!Enum.IsDefined(value))
            {
                value = ReminderMode.EveryClassEnd;
            }

            if (_reminderMode == value)
            {
                return;
            }

            _reminderMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsEveryClassEndMode));
            OnPropertyChanged(nameof(IsAfterSchoolOnlyMode));
        }
    }

    [JsonIgnore]
    public bool IsEveryClassEndMode
    {
        get => ReminderMode == ReminderMode.EveryClassEnd;
        set
        {
            if (value)
            {
                ReminderMode = ReminderMode.EveryClassEnd;
            }
        }
    }

    [JsonIgnore]
    public bool IsAfterSchoolOnlyMode
    {
        get => ReminderMode == ReminderMode.AfterSchoolOnly;
        set
        {
            if (value)
            {
                ReminderMode = ReminderMode.AfterSchoolOnly;
            }
        }
    }

    public bool CheckUsbDrive
    {
        get => _checkUsbDrive;
        set => SetField(ref _checkUsbDrive, value);
    }

    public bool CheckQQ
    {
        get => _checkQQ;
        set => SetField(ref _checkQQ, value);
    }

    public bool CheckWeChat
    {
        get => _checkWeChat;
        set => SetField(ref _checkWeChat, value);
    }

    public bool CheckWeCom
    {
        get => _checkWeCom;
        set => SetField(ref _checkWeCom, value);
    }

    public bool CheckFeishu
    {
        get => _checkFeishu;
        set => SetField(ref _checkFeishu, value);
    }

    public ObservableCollection<CustomProcessSetting> CustomProcesses
    {
        get => _customProcesses;
        set
        {
            var replacement = value ?? [];
            lock (_customProcessesLock)
            {
                if (ReferenceEquals(_customProcesses, replacement))
                {
                    return;
                }

                UnsubscribeFromCustomProcesses(_customProcesses);
                _customProcesses = replacement;
                SubscribeToCustomProcesses(_customProcesses);
            }

            OnPropertyChanged();
        }
    }

    public ObservableCollection<ExcludedSubjectSetting> ExcludedSubjects
    {
        get => _excludedSubjects;
        set
        {
            var replacement = value ?? [];
            lock (_excludedSubjectsLock)
            {
                if (ReferenceEquals(_excludedSubjects, replacement))
                {
                    return;
                }

                _excludedSubjects.CollectionChanged -= ExcludedSubjectsOnCollectionChanged;
                _excludedSubjects = replacement;
                _excludedSubjects.CollectionChanged += ExcludedSubjectsOnCollectionChanged;
            }

            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal IReadOnlyList<CustomProcessSnapshot> GetCustomProcessesSnapshot(
        CustomProcessSetting? excludedProcess = null)
    {
        lock (_customProcessesLock)
        {
            return _customProcesses
                .OfType<CustomProcessSetting>()
                .Where(process => !ReferenceEquals(process, excludedProcess))
                .Select(process => new CustomProcessSnapshot(
                    process.DisplayName,
                    process.ProcessName,
                    process.IsEnabled))
                .ToArray();
        }
    }

    internal void ReplaceCustomProcesses(IEnumerable<CustomProcessSetting> processes) =>
        CustomProcesses = new ObservableCollection<CustomProcessSetting>(processes);

    internal void AddCustomProcess(CustomProcessSetting process)
    {
        lock (_customProcessesLock)
        {
            _customProcesses.Add(process);
        }
    }

    internal bool UpdateCustomProcess(
        CustomProcessSetting process,
        string displayName,
        string processName)
    {
        lock (_customProcessesLock)
        {
            if (!_customProcesses.Contains(process))
            {
                return false;
            }

            process.PropertyChanged -= CustomProcessOnPropertyChanged;
            try
            {
                process.DisplayName = displayName;
                process.ProcessName = processName;
            }
            finally
            {
                process.PropertyChanged += CustomProcessOnPropertyChanged;
            }
        }

        OnPropertyChanged(nameof(CustomProcesses));
        return true;
    }

    internal bool RemoveCustomProcess(CustomProcessSetting process)
    {
        lock (_customProcessesLock)
        {
            return _customProcesses.Remove(process);
        }
    }

    internal IReadOnlySet<ExcludedSubjectKey> GetExcludedSubjectsSnapshot()
    {
        lock (_excludedSubjectsLock)
        {
            return _excludedSubjects
                .OfType<ExcludedSubjectSetting>()
                .Select(subject => new ExcludedSubjectKey(subject.ProfileId, subject.SubjectId))
                .ToHashSet();
        }
    }

    internal void ReplaceExcludedSubjects(IEnumerable<ExcludedSubjectSetting> subjects) =>
        ExcludedSubjects = new ObservableCollection<ExcludedSubjectSetting>(subjects);

    internal bool IsSubjectExcluded(ExcludedSubjectKey subjectKey)
    {
        lock (_excludedSubjectsLock)
        {
            return _excludedSubjects
                .OfType<ExcludedSubjectSetting>()
                .Any(subject =>
                    subject.ProfileId == subjectKey.ProfileId &&
                    subject.SubjectId == subjectKey.SubjectId);
        }
    }

    internal bool SetSubjectExcluded(ExcludedSubjectKey subjectKey, bool isExcluded)
    {
        lock (_excludedSubjectsLock)
        {
            var existing = _excludedSubjects
                .OfType<ExcludedSubjectSetting>()
                .FirstOrDefault(subject =>
                    subject.ProfileId == subjectKey.ProfileId &&
                    subject.SubjectId == subjectKey.SubjectId);

            if (isExcluded)
            {
                if (existing is not null)
                {
                    return false;
                }

                _excludedSubjects.Add(new ExcludedSubjectSetting
                {
                    ProfileId = subjectKey.ProfileId,
                    SubjectId = subjectKey.SubjectId
                });
                return true;
            }

            return existing is not null && _excludedSubjects.Remove(existing);
        }
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private void SubscribeToCustomProcesses(ObservableCollection<CustomProcessSetting> processes)
    {
        processes.CollectionChanged += CustomProcessesOnCollectionChanged;
        foreach (var process in processes)
        {
            if (process is not null)
            {
                process.PropertyChanged += CustomProcessOnPropertyChanged;
            }
        }
    }

    private void UnsubscribeFromCustomProcesses(ObservableCollection<CustomProcessSetting> processes)
    {
        processes.CollectionChanged -= CustomProcessesOnCollectionChanged;
        foreach (var process in processes)
        {
            if (process is not null)
            {
                process.PropertyChanged -= CustomProcessOnPropertyChanged;
            }
        }
    }

    private void CustomProcessesOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        if (eventArgs.OldItems is not null)
        {
            foreach (var process in eventArgs.OldItems.OfType<CustomProcessSetting>())
            {
                process.PropertyChanged -= CustomProcessOnPropertyChanged;
            }
        }

        if (eventArgs.NewItems is not null)
        {
            foreach (var process in eventArgs.NewItems.OfType<CustomProcessSetting>())
            {
                process.PropertyChanged += CustomProcessOnPropertyChanged;
            }
        }

        OnPropertyChanged(nameof(CustomProcesses));
    }

    private void CustomProcessOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) =>
        OnPropertyChanged(nameof(CustomProcesses));

    private void ExcludedSubjectsOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) =>
        OnPropertyChanged(nameof(ExcludedSubjects));
}
