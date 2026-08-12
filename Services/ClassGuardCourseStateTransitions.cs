using ClassGuard.Models;

namespace ClassGuard.Services;

internal readonly record struct ClassGuardCourseState(
    bool WasInClass,
    ClassGuardSubjectReference? LastClassSubject);

internal readonly record struct ClassGuardCourseEndContext(
    ClassGuardCourseState NextState,
    bool WasInClass,
    ClassGuardSubjectReference? EndedSubject);

internal static class ClassGuardCourseStateTransitions
{
    public static ClassGuardCourseState Initialize(
        bool isInClass,
        ClassGuardSubjectReference? currentSubject) =>
        new(isInClass, isInClass ? currentSubject : null);

    public static ClassGuardCourseState StartClass(ClassGuardSubjectReference? currentSubject) =>
        new(true, currentSubject);

    public static ClassGuardCourseEndContext EndClass(
        ClassGuardCourseState state,
        ClassGuardEndEvent endEvent)
    {
        var nextState = new ClassGuardCourseState(
            false,
            endEvent == ClassGuardEndEvent.AfterSchool
                ? null
                : state.LastClassSubject);
        return new ClassGuardCourseEndContext(
            nextState,
            state.WasInClass,
            state.LastClassSubject);
    }
}
