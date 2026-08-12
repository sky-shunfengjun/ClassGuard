namespace ClassGuard.Models;

public sealed class ExcludedSubjectSetting
{
    public Guid ProfileId { get; set; }

    public Guid SubjectId { get; set; }
}

internal readonly record struct ExcludedSubjectKey(Guid ProfileId, Guid SubjectId);

internal sealed record ClassGuardSubjectReference(
    ExcludedSubjectKey Key,
    string DisplayName);

internal sealed record ClassGuardAvailableSubject(
    ExcludedSubjectKey Key,
    string DisplayName);
