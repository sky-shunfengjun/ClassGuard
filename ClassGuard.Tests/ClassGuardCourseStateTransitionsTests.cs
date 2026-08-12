using ClassGuard.Models;
using ClassGuard.Services;

namespace ClassGuard.Tests;

public sealed class ClassGuardCourseStateTransitionsTests
{
    [Fact]
    public void InitializesWithCurrentSubjectWhenPluginStartsDuringClass()
    {
        var subject = CreateSubject("当前课程");

        var state = ClassGuardCourseStateTransitions.Initialize(true, subject);

        Assert.True(state.WasInClass);
        Assert.Equal(subject, state.LastClassSubject);
    }

    [Fact]
    public void BreakingTimeKeepsLastSubjectForLaterAfterSchoolDecision()
    {
        var subject = CreateSubject("最后一节课");
        var onClass = ClassGuardCourseStateTransitions.StartClass(subject);

        var breaking = ClassGuardCourseStateTransitions.EndClass(
            onClass,
            ClassGuardEndEvent.BreakingTime);
        var afterSchool = ClassGuardCourseStateTransitions.EndClass(
            breaking.NextState,
            ClassGuardEndEvent.AfterSchool);

        Assert.True(breaking.WasInClass);
        Assert.Equal(subject, breaking.EndedSubject);
        Assert.Equal(subject, breaking.NextState.LastClassSubject);
        Assert.False(afterSchool.WasInClass);
        Assert.Equal(subject, afterSchool.EndedSubject);
        Assert.Null(afterSchool.NextState.LastClassSubject);
    }

    [Fact]
    public void NewClassOverwritesPreviouslyRememberedSubject()
    {
        var first = CreateSubject("第一节课");
        var second = CreateSubject("第二节课");
        var afterFirst = ClassGuardCourseStateTransitions.EndClass(
            ClassGuardCourseStateTransitions.StartClass(first),
            ClassGuardEndEvent.BreakingTime);

        var secondClass = ClassGuardCourseStateTransitions.StartClass(second);
        var afterSecond = ClassGuardCourseStateTransitions.EndClass(
            secondClass,
            ClassGuardEndEvent.BreakingTime);

        Assert.Equal(first, afterFirst.EndedSubject);
        Assert.Equal(second, afterSecond.EndedSubject);
    }

    [Fact]
    public void UnresolvedSubjectDoesNotCreateFalseExclusionIdentity()
    {
        var state = ClassGuardCourseStateTransitions.Initialize(true, null);

        var ended = ClassGuardCourseStateTransitions.EndClass(
            state,
            ClassGuardEndEvent.AfterSchool);

        Assert.True(ended.WasInClass);
        Assert.Null(ended.EndedSubject);
    }

    private static ClassGuardSubjectReference CreateSubject(string displayName) =>
        new(
            new ExcludedSubjectKey(Guid.NewGuid(), Guid.NewGuid()),
            displayName);
}
