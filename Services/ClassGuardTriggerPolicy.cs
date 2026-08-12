using ClassGuard.Models;

namespace ClassGuard.Services;

internal enum ClassGuardEndEvent
{
    BreakingTime,
    AfterSchool
}

internal static class ClassGuardTriggerPolicy
{
    public static bool ShouldSchedule(
        ReminderMode reminderMode,
        ClassGuardEndEvent endEvent,
        bool wasInClass) =>
        reminderMode switch
        {
            ReminderMode.EveryClassEnd => wasInClass,
            ReminderMode.AfterSchoolOnly => endEvent == ClassGuardEndEvent.AfterSchool,
            _ => false
        };
}
