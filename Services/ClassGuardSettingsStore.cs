using System.ComponentModel;
using System.Text.Json;
using ClassGuard.Models;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

public sealed class ClassGuardSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly ILogger<ClassGuardSettingsStore> _logger;
    private readonly string _settingsPath;
    private readonly object _saveLock = new();
    private readonly object _customProcessMutationLock = new();
    private readonly object _excludedSubjectMutationLock = new();

    public ClassGuardSettings Settings { get; }

    public ClassGuardSettingsStore(string pluginConfigFolder, ILogger<ClassGuardSettingsStore> logger)
    {
        _logger = logger;
        _settingsPath = Path.Combine(pluginConfigFolder, "settings.json");
        Settings = Load();
        Settings.PropertyChanged += SettingsOnPropertyChanged;
    }

    private ClassGuardSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new ClassGuardSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<ClassGuardSettings>(json, JsonOptions)
                           ?? new ClassGuardSettings();
            SanitizeCustomProcesses(settings);
            SanitizeExcludedSubjects(settings);
            return settings;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "无法读取 ClassGuard 设置，将使用默认设置。");
            return new ClassGuardSettings();
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(ClassGuardSettings.IsEveryClassEndMode) or
            nameof(ClassGuardSettings.IsAfterSchoolOnlyMode))
        {
            return;
        }

        Save();
    }

    internal bool TryAddCustomProcess(
        string? displayName,
        string? processName,
        out string errorMessage)
    {
        lock (_customProcessMutationLock)
        {
            if (!CustomProcessRules.TryNormalize(
                    displayName,
                    processName,
                    Settings.GetCustomProcessesSnapshot(),
                    out var normalized,
                    out errorMessage))
            {
                return false;
            }

            Settings.AddCustomProcess(new CustomProcessSetting
            {
                DisplayName = normalized!.DisplayName,
                ProcessName = normalized.ProcessName,
                IsEnabled = true
            });
            return true;
        }
    }

    internal bool TryUpdateCustomProcess(
        CustomProcessSetting process,
        string? displayName,
        string? processName,
        out string errorMessage)
    {
        lock (_customProcessMutationLock)
        {
            if (!CustomProcessRules.TryNormalize(
                    displayName,
                    processName,
                    Settings.GetCustomProcessesSnapshot(process),
                    out var normalized,
                    out errorMessage))
            {
                return false;
            }

            if (!Settings.UpdateCustomProcess(
                    process,
                    normalized!.DisplayName,
                    normalized.ProcessName))
            {
                errorMessage = "找不到要修改的自定义项目，请关闭设置页后重试。";
                return false;
            }

            return true;
        }
    }

    internal bool RemoveCustomProcess(CustomProcessSetting process)
    {
        lock (_customProcessMutationLock)
        {
            return Settings.RemoveCustomProcess(process);
        }
    }

    internal bool IsSubjectExcluded(ExcludedSubjectKey subjectKey) =>
        Settings.IsSubjectExcluded(subjectKey);

    internal bool SetSubjectExcluded(ExcludedSubjectKey subjectKey, bool isExcluded)
    {
        if (subjectKey.ProfileId == Guid.Empty || subjectKey.SubjectId == Guid.Empty)
        {
            return false;
        }

        lock (_excludedSubjectMutationLock)
        {
            return Settings.SetSubjectExcluded(subjectKey, isExcluded);
        }
    }

    private void Save()
    {
        lock (_saveLock)
        {
            try
            {
                var directory = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var temporaryPath = $"{_settingsPath}.tmp";
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(Settings, JsonOptions));
                File.Move(temporaryPath, _settingsPath, true);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "无法保存 ClassGuard 设置。");
            }
        }
    }

    private void SanitizeCustomProcesses(ClassGuardSettings settings)
    {
        var accepted = new List<CustomProcessSetting>();
        var acceptedSnapshots = new List<CustomProcessSnapshot>();

        foreach (var process in settings.GetCustomProcessesSnapshot())
        {
            if (!CustomProcessRules.TryNormalize(
                    process.DisplayName,
                    process.ProcessName,
                    acceptedSnapshots,
                    out var normalized,
                    out var errorMessage))
            {
                _logger.LogWarning(
                    "忽略无效的自定义软件检查项目 {DisplayName}：{Reason}",
                    process.DisplayName,
                    errorMessage);
                continue;
            }

            var acceptedProcess = new CustomProcessSetting
            {
                DisplayName = normalized!.DisplayName,
                ProcessName = normalized.ProcessName,
                IsEnabled = process.IsEnabled
            };
            accepted.Add(acceptedProcess);
            acceptedSnapshots.Add(new CustomProcessSnapshot(
                acceptedProcess.DisplayName,
                acceptedProcess.ProcessName,
                acceptedProcess.IsEnabled));
        }

        settings.ReplaceCustomProcesses(accepted);
    }

    private void SanitizeExcludedSubjects(ClassGuardSettings settings)
    {
        var acceptedKeys = new HashSet<ExcludedSubjectKey>();
        var accepted = new List<ExcludedSubjectSetting>();

        foreach (var subject in settings.ExcludedSubjects.OfType<ExcludedSubjectSetting>())
        {
            var key = new ExcludedSubjectKey(subject.ProfileId, subject.SubjectId);
            if (key.ProfileId == Guid.Empty || key.SubjectId == Guid.Empty)
            {
                _logger.LogWarning("忽略缺少档案 ID 或课程 ID 的课程排除设置。");
                continue;
            }

            if (!acceptedKeys.Add(key))
            {
                _logger.LogWarning(
                    "忽略重复的课程排除设置：档案 {ProfileId}，课程 {SubjectId}。",
                    key.ProfileId,
                    key.SubjectId);
                continue;
            }

            accepted.Add(new ExcludedSubjectSetting
            {
                ProfileId = key.ProfileId,
                SubjectId = key.SubjectId
            });
        }

        settings.ReplaceExcludedSubjects(accepted);
    }
}
