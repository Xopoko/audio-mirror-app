using System;
using System.Collections.Generic;
using System.Linq;
using AudioMirror.App.Models;
using NAudio.CoreAudioApi;

namespace AudioMirror.App.Services;

/// <summary>
/// Manages the lifetime of mirroring pipelines per process.
/// </summary>
public sealed class AudioRoutingService : IDisposable
{
    private readonly Dictionary<int, IDisposable> _mirrors = new();
    // Endpoint/volume enforcement are disabled to avoid side effects (BT profile switches, etc.).

    public bool StartMirroring(AudioSessionInfo session, IEnumerable<AudioDeviceInfo> outputs)
    {
        if (_mirrors.ContainsKey(session.ProcessId))
        {
            Log.Info($"StartMirroring skipped: mirror already running for PID {session.ProcessId} ({session.DisplayName}).");
            return false;
        }

        var selected = outputs.GroupBy(o => o.Id).Select(g => g.First()).ToList();
        var mirrorTargets = selected
            .Where(o => o.Id != session.DeviceId) // ignore source device for mirroring to avoid self-loop
            .ToList();

        if (selected.Count == 0)
        {
            Log.Info($"StartMirroring skipped: no outputs selected for PID {session.ProcessId} ({session.DisplayName}).");
            return false;
        }

        Log.Info($"Starting routing for PID {session.ProcessId} ({session.DisplayName}) from '{session.DeviceName}' with {mirrorTargets.Count} mirror target(s) (selected outputs: {string.Join(", ", selected.Select(o => $"{o.Name} ({o.Id})"))})");
        if (mirrorTargets.Count == 0)
        {
            Log.Info($"No non-source targets for PID {session.ProcessId}; skipping mirroring.");
            _mirrors[session.ProcessId] = new NullMirror();
            return true;
        }

        var mirror = new SessionMirror(session);
        try
        {
            mirror.Start(mirrorTargets);
            _mirrors[session.ProcessId] = mirror;
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"Failed to start mirroring for PID {session.ProcessId}", ex);
            mirror.Dispose();
            return false;
        }
    }

    public bool UpdateMirroring(AudioSessionInfo session, IEnumerable<AudioDeviceInfo> outputs)
    {
        Log.Info($"Updating mirroring for PID {session.ProcessId}");
        StopMirroring(session.ProcessId);
        return StartMirroring(session, outputs);
    }

    public void StopMirroring(int processId)
    {
        if (_mirrors.TryGetValue(processId, out var mirror))
        {
            Log.Info($"Stopping mirroring for PID {processId}");
            mirror.Dispose();
            _mirrors.Remove(processId);
        }
    }

    public void Dispose()
    {
        StopAllMirroring();
    }

    public void StopAllMirroring()
    {
        foreach (var mirror in _mirrors.Values)
        {
            mirror.Dispose();
        }
        _mirrors.Clear();
    }

    private sealed class NullMirror : IDisposable
    {
        public void Dispose()
        {
            // no-op
        }
    }

    // Volume/endpoint enforcement removed to avoid system-level side effects.
}
