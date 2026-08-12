using ClassGuard.Models;
using ClassGuard.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGuard.Tests;

public sealed class ClassGuardSettingsTests
{
    [Fact]
    public void Defaults_PreserveOriginalEveryClassBehavior()
    {
        var settings = new ClassGuardSettings();

        Assert.True(settings.IsEnabled);
        Assert.Equal(90, settings.DelaySeconds);
        Assert.Equal(ReminderMode.EveryClassEnd, settings.ReminderMode);
        Assert.True(settings.IsEveryClassEndMode);
        Assert.False(settings.IsAfterSchoolOnlyMode);
        Assert.Empty(settings.CustomProcesses);
        Assert.Empty(settings.ExcludedSubjects);
    }

    [Fact]
    public void Values_AreClampedOrNormalized()
    {
        var settings = new ClassGuardSettings
        {
            DelaySeconds = 7200,
            ReminderMode = (ReminderMode)99
        };

        Assert.Equal(3600, settings.DelaySeconds);
        Assert.Equal(ReminderMode.EveryClassEnd, settings.ReminderMode);
    }

    [Fact]
    public void RadioProperties_UpdateReminderModeAndNotifyBothChoices()
    {
        var settings = new ClassGuardSettings();
        var changedProperties = new List<string?>();
        settings.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        settings.IsAfterSchoolOnlyMode = true;

        Assert.Equal(ReminderMode.AfterSchoolOnly, settings.ReminderMode);
        Assert.False(settings.IsEveryClassEndMode);
        Assert.True(settings.IsAfterSchoolOnlyMode);
        Assert.Contains(nameof(ClassGuardSettings.ReminderMode), changedProperties);
        Assert.Contains(nameof(ClassGuardSettings.IsEveryClassEndMode), changedProperties);
        Assert.Contains(nameof(ClassGuardSettings.IsAfterSchoolOnlyMode), changedProperties);
    }

    [Fact]
    public void Store_LoadsOldSettingsWithoutReminderMode()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "settings.json"),
                """
                {
                  "IsEnabled": true,
                  "DelaySeconds": 135,
                  "CheckQQ": false
                }
                """);

            var store = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            Assert.Equal(135, store.Settings.DelaySeconds);
            Assert.False(store.Settings.CheckQQ);
            Assert.Equal(ReminderMode.EveryClassEnd, store.Settings.ReminderMode);
            Assert.Empty(store.Settings.CustomProcesses);
            Assert.Empty(store.Settings.ExcludedSubjects);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Store_PersistsSubjectExclusionsSeparatelyForEachProfile()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var profileOne = Guid.NewGuid();
            var profileTwo = Guid.NewGuid();
            var sharedSubjectId = Guid.NewGuid();
            var profileOneKey = new ExcludedSubjectKey(profileOne, sharedSubjectId);
            var profileTwoKey = new ExcludedSubjectKey(profileTwo, sharedSubjectId);
            var firstStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            Assert.True(firstStore.SetSubjectExcluded(profileOneKey, true));
            Assert.True(firstStore.SetSubjectExcluded(profileTwoKey, true));
            Assert.False(firstStore.SetSubjectExcluded(profileOneKey, true));

            var secondStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            Assert.True(secondStore.IsSubjectExcluded(profileOneKey));
            Assert.True(secondStore.IsSubjectExcluded(profileTwoKey));
            Assert.True(secondStore.SetSubjectExcluded(profileOneKey, false));
            Assert.False(secondStore.IsSubjectExcluded(profileOneKey));
            Assert.True(secondStore.IsSubjectExcluded(profileTwoKey));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Store_SanitizesEmptyAndDuplicateSubjectExclusions()
    {
        var directory = CreateTemporaryDirectory();
        var profileId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "settings.json"),
                $$"""
                {
                  "ExcludedSubjects": [
                    { "ProfileId": "{{profileId}}", "SubjectId": "{{subjectId}}" },
                    null,
                    { "ProfileId": "{{profileId}}", "SubjectId": "{{subjectId}}" },
                    { "ProfileId": "00000000-0000-0000-0000-000000000000", "SubjectId": "{{Guid.NewGuid()}}" },
                    { "ProfileId": "{{profileId}}", "SubjectId": "00000000-0000-0000-0000-000000000000" }
                  ]
                }
                """);

            var store = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            var exclusion = Assert.Single(store.Settings.ExcludedSubjects);
            Assert.Equal(profileId, exclusion.ProfileId);
            Assert.Equal(subjectId, exclusion.SubjectId);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Store_PersistsAddUpdateToggleAndDeleteForCustomProcesses()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var firstStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            Assert.True(firstStore.TryAddCustomProcess(
                "  记事本  ",
                "notepad.exe",
                out var addError), addError);
            var process = Assert.Single(firstStore.Settings.CustomProcesses);
            Assert.True(process.IsEnabled);
            Assert.Equal("记事本", process.DisplayName);
            Assert.Equal("notepad", process.ProcessName);

            process.IsEnabled = false;
            Assert.True(firstStore.TryUpdateCustomProcess(
                process,
                "文本编辑器",
                "notepad.EXE",
                out var updateError), updateError);

            var secondStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);
            var reloaded = Assert.Single(secondStore.Settings.CustomProcesses);
            Assert.Equal("文本编辑器", reloaded.DisplayName);
            Assert.Equal("notepad", reloaded.ProcessName);
            Assert.False(reloaded.IsEnabled);

            Assert.True(secondStore.RemoveCustomProcess(reloaded));
            var thirdStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);
            Assert.Empty(thirdStore.Settings.CustomProcesses);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Store_SanitizesLoadedCustomProcessesAndKeepsFirstValidDuplicate()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "settings.json"),
                """
                {
                  "CustomProcesses": [
                    { "DisplayName": "  教学软件  ", "ProcessName": "Teaching.EXE", "IsEnabled": false },
                    null,
                    { "DisplayName": "教学软件", "ProcessName": "Other" },
                    { "DisplayName": "聊天软件", "ProcessName": "WeChat" },
                    { "DisplayName": "", "ProcessName": "Invalid" }
                  ]
                }
                """);

            var store = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            var process = Assert.Single(store.Settings.CustomProcesses);
            Assert.Equal("教学软件", process.DisplayName);
            Assert.Equal("Teaching", process.ProcessName);
            Assert.False(process.IsEnabled);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void CustomProcessSnapshotDoesNotChangeAfterSettingsAreEdited()
    {
        var settings = new ClassGuardSettings();
        var process = new CustomProcessSetting
        {
            DisplayName = "原名称",
            ProcessName = "Original",
            IsEnabled = true
        };
        settings.AddCustomProcess(process);

        var snapshot = Assert.Single(settings.GetCustomProcessesSnapshot());
        settings.UpdateCustomProcess(process, "新名称", "Changed");
        process.IsEnabled = false;

        Assert.Equal("原名称", snapshot.DisplayName);
        Assert.Equal("Original", snapshot.ProcessName);
        Assert.True(snapshot.IsEnabled);
    }

    [Fact]
    public void Store_PersistsAndReloadsReminderMode()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var firstStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);
            firstStore.Settings.ReminderMode = ReminderMode.AfterSchoolOnly;
            firstStore.Settings.DelaySeconds = 42;

            var savedJson = File.ReadAllText(Path.Combine(directory, "settings.json"));
            Assert.Contains("\"ReminderMode\": 1", savedJson);
            Assert.DoesNotContain(nameof(ClassGuardSettings.IsEveryClassEndMode), savedJson);

            var secondStore = new ClassGuardSettingsStore(
                directory,
                NullLogger<ClassGuardSettingsStore>.Instance);

            Assert.Equal(ReminderMode.AfterSchoolOnly, secondStore.Settings.ReminderMode);
            Assert.Equal(42, secondStore.Settings.DelaySeconds);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ClassGuard.Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
