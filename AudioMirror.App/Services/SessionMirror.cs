using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using AudioMirror.App.Models;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace AudioMirror.App.Services;

/// <summary>
/// Mirrors audio from a single process to one or more output devices.
/// </summary>
public sealed class SessionMirror : IDisposable
{
    private readonly AudioSessionInfo _session;
    private readonly ProcessLoopbackCapture _capture;
    private readonly List<RenderTarget> _targets = new();
    private readonly object _targetsLock = new();
    private readonly MMDeviceEnumerator _deviceEnumerator = new();

    public SessionMirror(AudioSessionInfo session)
    {
        _session = session;
        _capture = new ProcessLoopbackCapture(session.DeviceId, session.ProcessId);
        _capture.AudioData += OnAudioData;
    }

    public void Start(IEnumerable<AudioDeviceInfo> outputs)
    {
        lock (_targetsLock)
        {
            if (_targets.Count > 0)
                return;
        }

        var targetsList = outputs.ToList();
        Log.Info($"SessionMirror.Start for PID {_session.ProcessId} ({_session.DisplayName}) with {targetsList.Count} targets.");

        _capture.Start();

        var sw = Stopwatch.StartNew();
        while (_capture.Format == null && sw.Elapsed < TimeSpan.FromSeconds(2))
        {
            Thread.Sleep(10);
        }

        var format = _capture.Format;
        if (format == null)
        {
            Log.Error($"No audio format detected for PID {_session.ProcessId}, cannot start.");
            throw new InvalidOperationException("Audio format was not detected for the capture source.");
        }

        var newTargets = new List<RenderTarget>();
        foreach (var deviceInfo in targetsList)
        {
            Log.Info($"Adding render target '{deviceInfo.Name}' ({deviceInfo.Id})");
            var targetDevice = _deviceEnumerator.GetDevice(deviceInfo.Id);
            var target = new RenderTarget(targetDevice);
            newTargets.Add(target);
        }

        lock (_targetsLock)
        {
            _targets.AddRange(newTargets);
        }

        foreach (var target in newTargets)
        {
            target.Configure(format);
            target.Start();
        }
    }

    public void Stop()
    {
        Log.Info($"SessionMirror.Stop for PID {_session.ProcessId}");
        _capture.Stop();
        RenderTarget[] targets;
        lock (_targetsLock)
        {
            targets = _targets.ToArray();
            _targets.Clear();
        }

        foreach (var target in targets)
        {
            target.Dispose();
        }
    }

    private void OnAudioData(object? sender, byte[] buffer)
    {
        RenderTarget[] targets;
        lock (_targetsLock)
        {
            if (_targets.Count == 0)
                return;
            targets = _targets.ToArray();
        }

        foreach (var target in targets)
        {
            target.Push(buffer);
        }
    }

    public void Dispose()
    {
        Log.Info($"SessionMirror.Dispose for PID {_session.ProcessId}");
        Stop();
        _capture.AudioData -= OnAudioData;
        _capture.Dispose();
        _deviceEnumerator.Dispose();
    }

    private sealed class RenderTarget : IDisposable
    {
        private readonly MMDevice _device;
        private WasapiOut? _output;
        private BufferedWaveProvider? _buffer;
        private IWaveProvider? _pipeline;

        public RenderTarget(MMDevice device)
        {
            _device = device;
        }

        public void Configure(WaveFormat sourceFormat)
        {
            Log.Info($"Configuring render target '{_device.FriendlyName}' ({_device.ID}) source {FormatString(sourceFormat)} mix {FormatString(_device.AudioClient.MixFormat)}");
            _buffer = new BufferedWaveProvider(sourceFormat)
            {
                DiscardOnBufferOverflow = true
            };

            var targetFormat = _device.AudioClient.MixFormat;
            if (!targetFormat.Equals(sourceFormat))
            {
                var resampler = new MediaFoundationResampler(_buffer, targetFormat)
                {
                    ResamplerQuality = 60
                };
                _pipeline = resampler;
            }
            else
            {
                _pipeline = _buffer;
            }

            _output = new WasapiOut(_device, AudioClientShareMode.Shared, false, 100);
            _output.Init(_pipeline);
        }

        public void Start()
        {
            Log.Info($"Render target '{_device.FriendlyName}' starting playback.");
            _output?.Play();
        }

        public void Push(byte[] data)
        {
            if (_buffer == null)
                return;
            _buffer.AddSamples(data, 0, data.Length);
        }

        public void Dispose()
        {
            _output?.Stop();
            _output?.Dispose();
            if (_pipeline is IDisposable disposable && disposable != _buffer)
            {
                disposable.Dispose();
            }
            _buffer = null;
        }

        private static string FormatString(WaveFormat format)
        {
            return $"{format.SampleRate}Hz {format.BitsPerSample}bit {format.Channels}ch";
        }
    }
}
