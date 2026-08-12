using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ClassGuard.Models;

public sealed class CustomProcessSetting : INotifyPropertyChanged
{
    private string _displayName = string.Empty;
    private string _processName = string.Empty;
    private bool _isEnabled = true;

    public string DisplayName
    {
        get => _displayName;
        set => SetField(ref _displayName, value ?? string.Empty);
    }

    public string ProcessName
    {
        get => _processName;
        set => SetField(ref _processName, value ?? string.Empty);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetField(ref _isEnabled, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
