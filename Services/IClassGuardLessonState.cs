using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Profile;

namespace ClassGuard.Services;

internal interface IClassGuardLessonState
{
    TimeState CurrentState { get; }

    Subject? CurrentSubject { get; }

    event EventHandler? OnClass;

    event EventHandler? OnBreakingTime;

    event EventHandler? OnAfterSchool;
}

internal sealed class ClassIslandLessonState(ILessonsService lessonsService) : IClassGuardLessonState
{
    public TimeState CurrentState => lessonsService.CurrentState;

    public Subject? CurrentSubject => lessonsService.CurrentSubject;

    public event EventHandler? OnClass
    {
        add => lessonsService.OnClass += value;
        remove => lessonsService.OnClass -= value;
    }

    public event EventHandler? OnBreakingTime
    {
        add => lessonsService.OnBreakingTime += value;
        remove => lessonsService.OnBreakingTime -= value;
    }

    public event EventHandler? OnAfterSchool
    {
        add => lessonsService.OnAfterSchool += value;
        remove => lessonsService.OnAfterSchool -= value;
    }
}
