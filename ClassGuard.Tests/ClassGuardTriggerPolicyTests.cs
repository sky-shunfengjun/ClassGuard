using ClassGuard.Models;
using ClassGuard.Services;

namespace ClassGuard.Tests;

public sealed class ClassGuardTriggerPolicyTests
{
    [Theory]
    [InlineData(0, 0, true, true)]
    [InlineData(0, 1, true, true)]
    [InlineData(0, 0, false, false)]
    [InlineData(0, 1, false, false)]
    [InlineData(1, 0, true, false)]
    [InlineData(1, 1, true, true)]
    [InlineData(1, 1, false, true)]
    public void SelectsExpectedClassEndEvents(
        int reminderMode,
        int endEvent,
        bool wasInClass,
        bool expected)
    {
        Assert.Equal(
            expected,
            ClassGuardTriggerPolicy.ShouldSchedule(
                (ReminderMode)reminderMode,
                (ClassGuardEndEvent)endEvent,
                wasInClass));
    }
}
