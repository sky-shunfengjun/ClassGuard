namespace ClassGuard.Models;

internal sealed record CustomProcessSnapshot(
    string DisplayName,
    string ProcessName,
    bool IsEnabled);
