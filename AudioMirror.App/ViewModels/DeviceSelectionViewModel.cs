using AudioMirror.App.Models;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AudioMirror.App.ViewModels;

public sealed class DeviceSelectionViewModel : INotifyPropertyChanged
{
    public AudioDeviceInfo Device { get; }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public string Name => Device.Name + (Device.IsDefault ? " (default)" : string.Empty);

    public DeviceSelectionViewModel(AudioDeviceInfo device)
    {
        Device = device;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
