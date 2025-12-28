using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AudioMirror.App.Models;
using AudioMirror.App.Services;

namespace AudioMirror.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly CoreAudioService _audioService = new();
    private readonly AudioRoutingService _routingService = new();

    public ObservableCollection<SessionViewModel> Sessions { get; } = new();

    public RelayCommand RefreshCommand { get; }

    public MainViewModel()
    {
        RefreshCommand = new RelayCommand(Refresh);
        Refresh();
    }

    private void Refresh()
    {
        // Stop any running mirrors so UI state matches reality after refresh.
        _routingService.StopAllMirroring();
        Sessions.Clear();
        var devices = _audioService.GetRenderDevices();
        var sessions = _audioService.GetActiveSessions();
        foreach (var session in sessions)
        {
            // Skip system sound session to avoid noise.
            if (session.IsSystemSounds)
                continue;

            var vm = new SessionViewModel(session, devices, _routingService);
            Sessions.Add(vm);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _routingService.Dispose();
        _audioService.Dispose();
    }
}
