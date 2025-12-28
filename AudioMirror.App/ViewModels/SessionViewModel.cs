using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using AudioMirror.App.Models;
using AudioMirror.App.Services;

namespace AudioMirror.App.ViewModels;

public sealed class SessionViewModel : INotifyPropertyChanged
{
    private readonly AudioSessionInfo _session;
    private readonly AudioRoutingService _routingService;

    public string DisplayName => _session.DisplayName;
    public string ProcessName => _session.ProcessName;
    public int ProcessId => _session.ProcessId;
    public string DeviceName => _session.DeviceName;

    public Brush StateColor => _session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive
        ? new SolidColorBrush(Color.FromRgb(80, 205, 137))
        : new SolidColorBrush(Color.FromRgb(200, 164, 69));

    public ObservableCollection<DeviceSelectionViewModel> Devices { get; } = new();

    private bool _isRouting;
    public bool IsRouting
    {
        get => _isRouting;
        private set
        {
            if (_isRouting == value) return;
            _isRouting = value;
            OnPropertyChanged();
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
        }
    }

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }

    public bool CanStart => !IsRouting && Devices.Any(d => d.IsSelected);

    public SessionViewModel(AudioSessionInfo session, IEnumerable<AudioDeviceInfo> devices, AudioRoutingService routingService)
    {
        _session = session;
        _routingService = routingService;

        foreach (var device in devices)
        {
            var vm = new DeviceSelectionViewModel(device);
            vm.PropertyChanged += DeviceSelectionChanged;
            Devices.Add(vm);
        }

        StartCommand = new RelayCommand(Start, () => !IsRouting && Devices.Any(d => d.IsSelected));
        StopCommand = new RelayCommand(Stop, () => IsRouting);
    }

    private void Start()
    {
        var targets = Devices.Where(d => d.IsSelected).Select(d => d.Device).ToList();
        try
        {
            Log.Info($"Starting routing for PID {_session.ProcessId} to {targets.Count} targets.");
            var started = _routingService.StartMirroring(_session, targets);
            IsRouting = started;
        }
        catch (Exception ex)
        {
            Log.Error($"Start routing failed for PID {_session.ProcessId}", ex);
            IsRouting = false;
        }
    }

    private void Stop()
    {
        Log.Info($"Stopping routing for PID {_session.ProcessId}");
        _routingService.StopMirroring(_session.ProcessId);
        IsRouting = false;
    }

    private void DeviceSelectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceSelectionViewModel.IsSelected))
        {
            StartCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(CanStart));

            if (IsRouting)
            {
                var targets = Devices.Where(d => d.IsSelected).Select(d => d.Device).ToList();
                try
                {
                    Log.Info($"Updating routing selection for PID {_session.ProcessId} to {targets.Count} target(s) while running.");
                    var updated = _routingService.UpdateMirroring(_session, targets);
                    IsRouting = updated;
                }
                catch (Exception ex)
                {
                    Log.Error($"Failed to update routing for PID {_session.ProcessId}", ex);
                    IsRouting = false;
                }
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
