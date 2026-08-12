using ClassIsland.Shared.Models.Profile;
using ClassGuard.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGuard.Tests;

public sealed class ClassGuardSubjectCatalogTests
{
    [Fact]
    public void ResolvesSubjectByStableProfileAndSubjectIds()
    {
        var profileId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var subject = new Subject { Name = "体育", TeacherName = "李老师" };
        var profile = new Profile { Id = profileId };
        profile.Subjects.Add(subjectId, subject);
        var catalog = CreateCatalog(profile);

        var resolved = catalog.TryResolve(subject);

        Assert.NotNull(resolved);
        Assert.Equal(profileId, resolved.Key.ProfileId);
        Assert.Equal(subjectId, resolved.Key.SubjectId);
        Assert.Equal("体育（李老师）", resolved.DisplayName);
    }

    [Fact]
    public void DoesNotResolveDifferentSubjectObjectWithTheSameName()
    {
        var profile = new Profile();
        profile.Subjects.Add(Guid.NewGuid(), new Subject { Name = "数学" });
        var catalog = CreateCatalog(profile);

        var resolved = catalog.TryResolve(new Subject { Name = "数学" });

        Assert.Null(resolved);
    }

    [Fact]
    public void ListsSubjectsByDisplayNameAndIncludesTeacherForDisambiguation()
    {
        var profile = new Profile();
        profile.Subjects.Add(Guid.NewGuid(), new Subject { Name = "语文", TeacherName = "王老师" });
        profile.Subjects.Add(Guid.NewGuid(), new Subject { Name = "数学" });
        var catalog = CreateCatalog(profile);

        var subjects = catalog.GetCurrentProfileSubjects();

        Assert.Equal(["数学", "语文（王老师）"], subjects.Select(subject => subject.DisplayName));
    }

    private static ClassGuardSubjectCatalog CreateCatalog(Profile profile) =>
        new(() => profile, NullLogger<ClassGuardSubjectCatalog>.Instance);
}
