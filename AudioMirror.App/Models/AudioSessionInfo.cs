using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace AudioMirror.App.Models;

public sealed record AudioSessionInfo(
    string SessionId,
    string DisplayName,
    string ProcessName,
    int ProcessId,
    string DeviceId,
    string DeviceName,
    bool IsSystemSounds,
    AudioSessionState State);
