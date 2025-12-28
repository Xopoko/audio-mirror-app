using System;
using System.Collections.Generic;
using System.Linq;
using AudioMirror.App.Models;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace AudioMirror.App.Services;

public sealed class CoreAudioService : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();

    public IReadOnlyList<AudioDeviceInfo> GetRenderDevices()
    {
        var defaultId = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).ID;
        var devices = _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .Select(d => new AudioDeviceInfo(d.ID, d.FriendlyName, d.ID == defaultId))
            .ToList();
        return devices;
    }

    public IReadOnlyList<AudioSessionInfo> GetActiveSessions()
    {
        var results = new List<AudioSessionInfo>();
        var currentPid = System.Diagnostics.Process.GetCurrentProcess().Id;
        foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            var sessions = device.AudioSessionManager.Sessions;
            if (sessions == null)
                continue;

            for (int i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                if (session.State != AudioSessionState.AudioSessionStateActive)
                    continue;

                if ((int)session.GetProcessID == currentPid)
                    continue;

                string display;
                string processName;
                try
                {
                    var proc = System.Diagnostics.Process.GetProcessById((int)session.GetProcessID);
                    processName = proc.ProcessName;
                    display = !string.IsNullOrWhiteSpace(session.DisplayName)
                        ? session.DisplayName
                        : processName;
                }
                catch
                {
                    processName = "Unknown";
                    display = session.DisplayName ?? "Unknown";
                }

                results.Add(new AudioSessionInfo(
                    session.GetSessionIdentifier,
                    display,
                    processName,
                    (int)session.GetProcessID,
                    device.ID,
                    device.FriendlyName,
                    session.IsSystemSoundsSession,
                    session.State));
            }
        }
        return results;
    }

    public MMDevice GetDevice(string id) => _enumerator.GetDevice(id);

    public void Dispose()
    {
        _enumerator.Dispose();
    }
}
