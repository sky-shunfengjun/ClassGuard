using System.ComponentModel;
using System.Runtime.CompilerServices;
using ClassGuard.Models;

namespace ClassGuard.Views.SettingsPages;

internal sealed class SubjectExclusionOption(
    ExcludedSubjectKey key,
    string displayName,
    bool isExcluded,
    Action<SubjectExclusionOption, bool> changed) : INotifyPropertyChanged
{
    private bool _isExcluded = isExcluded;

    public ExcludedSubjectKey Key { get; } = key;

    public string DisplayName { get; } = displayName;

    public bool IsExcluded
    {
        get => _isExcluded;
        set
        {
            if (_isExcluded == value)
            {
                return;
            }

            _isExcluded = value;
            OnPropertyChanged();
            changed(this, value);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
