namespace ClassGuard.Services;

internal interface IClassGuardSystemProbe
{
    bool HasReadyRemovableDrive();

    IReadOnlySet<string> GetRunningProcessNames();
}
