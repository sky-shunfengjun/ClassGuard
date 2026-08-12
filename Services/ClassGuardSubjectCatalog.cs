using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Models.Profile;
using ClassGuard.Models;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

internal sealed class ClassGuardSubjectCatalog
{
    private readonly Func<Profile> _getProfile;
    private readonly ILogger<ClassGuardSubjectCatalog> _logger;

    public ClassGuardSubjectCatalog(
        IProfileService profileService,
        ILogger<ClassGuardSubjectCatalog> logger)
        : this(() => profileService.Profile, logger)
    {
    }

    internal ClassGuardSubjectCatalog(
        Func<Profile> getProfile,
        ILogger<ClassGuardSubjectCatalog> logger)
    {
        _getProfile = getProfile;
        _logger = logger;
    }

    public ClassGuardSubjectReference? TryResolve(Subject? subject)
    {
        if (subject is null ||
            ReferenceEquals(subject, Subject.Fallback) ||
            ReferenceEquals(subject, Subject.Empty) ||
            ReferenceEquals(subject, Subject.Breaking))
        {
            return null;
        }

        try
        {
            var profile = _getProfile();
            if (profile.Id == Guid.Empty)
            {
                _logger.LogWarning("当前 ClassIsland 档案缺少有效 ID，无法应用课程排除设置。");
                return null;
            }

            foreach (var (subjectId, profileSubject) in profile.Subjects)
            {
                if (ReferenceEquals(profileSubject, subject))
                {
                    return new ClassGuardSubjectReference(
                        new ExcludedSubjectKey(profile.Id, subjectId),
                        BuildDisplayName(profileSubject));
                }
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "无法读取当前课程标识，本次不会应用课程排除设置。");
        }

        return null;
    }

    public IReadOnlyList<ClassGuardAvailableSubject> GetCurrentProfileSubjects()
    {
        try
        {
            var profile = _getProfile();
            if (profile.Id == Guid.Empty)
            {
                return [];
            }

            return profile.Subjects
                .Select(pair => new ClassGuardAvailableSubject(
                    new ExcludedSubjectKey(profile.Id, pair.Key),
                    BuildDisplayName(pair.Value)))
                .OrderBy(subject => subject.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(subject => subject.Key.SubjectId)
                .ToArray();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "无法读取当前档案的课程列表。");
            return [];
        }
    }

    private static string BuildDisplayName(Subject subject)
    {
        var subjectName = string.IsNullOrWhiteSpace(subject.Name)
            ? "未命名课程"
            : subject.Name.Trim();
        return string.IsNullOrWhiteSpace(subject.TeacherName)
            ? subjectName
            : $"{subjectName}（{subject.TeacherName.Trim()}）";
    }
}
