using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace AudioMirror.App.Services;

/// <summary>
/// Uses the Windows process loopback activation to capture only the audio produced by a specific process.
/// Requires Windows 10 2004+.
/// </summary>
public sealed class ProcessLoopbackCapture : IDisposable
{
    public event EventHandler<byte[]>? AudioData;

    public WaveFormat? Format { get; private set; }
    public bool IsProcessLoopback { get; private set; } = true;

    private const string VirtualAudioDeviceProcessLoopback = "VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK";

    private readonly string _deviceId;
    private readonly int _processId;
    private INativeAudioClient? _audioClient;
    private INativeAudioCaptureClient? _captureClient;
    private EventWaitHandle? _frameEvent;
    private CancellationTokenSource? _cts;

    public ProcessLoopbackCapture(string deviceId, int processId)
    {
        _deviceId = deviceId;
        _processId = processId;
    }

    public void Start()
    {
        if (_cts != null)
            return;
        Log.Info($"ProcessLoopbackCapture.Start for PID {_processId} on device {_deviceId}");
        _cts = new CancellationTokenSource();
        Task.Run(() => CaptureLoop(_cts.Token));
    }

    public void Stop()
    {
        if (_cts == null)
            return;
        Log.Info($"ProcessLoopbackCapture.Stop for PID {_processId}");
        _cts.Cancel();
        _cts = null;
    }

    private void CaptureLoop(CancellationToken token)
    {
        try
        {
            Log.Info($"CaptureLoop initializing for PID {_processId} on device {_deviceId}");
            InitializeClient();
            if (_audioClient == null || _captureClient == null || _frameEvent == null)
                return;

            Check(_audioClient.Start(), "IAudioClient.Start");
            Log.Info($"CaptureLoop started for PID {_processId} with format {DescribeFormat(Format)}");
            while (!token.IsCancellationRequested)
            {
                _frameEvent.WaitOne(25);

                Check(_captureClient.GetNextPacketSize(out var packetSize), "IAudioCaptureClient.GetNextPacketSize");
                while (packetSize > 0 && !token.IsCancellationRequested)
                {
                    var hr = _captureClient.GetBuffer(out var data, out var frames, out var flags, out _, out _);
                    Check(hr, "IAudioCaptureClient.GetBuffer");

                    var bytes = (int)frames * (Format?.BlockAlign ?? 0);
                    if (bytes > 0)
                    {
                        var managed = new byte[bytes];
                        var silent = flags.HasFlag(AudioClientBufferFlags.AUDCLNT_BUFFERFLAGS_SILENT);
                        if (!silent)
                        {
                            Marshal.Copy(data, managed, 0, bytes);
                        }
                        else
                        {
                            Array.Clear(managed, 0, managed.Length);
                        }
                        AudioData?.Invoke(this, managed);
                    }

                    Check(_captureClient.ReleaseBuffer(frames), "IAudioCaptureClient.ReleaseBuffer");
                    Check(_captureClient.GetNextPacketSize(out packetSize), "IAudioCaptureClient.GetNextPacketSize");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Process loopback capture error for PID {_processId}", ex);
        }
        finally
        {
            Log.Info($"CaptureLoop stopped for PID {_processId}");
            _audioClient?.Stop();
        }
    }

    private void InitializeClient()
    {
        var iidAudioClient = typeof(INativeAudioClient).GUID;

        if (!TryActivateProcessLoopback(ref iidAudioClient, out var clientObj))
        {
            Log.Info($"Process loopback activation failed for PID {_processId}; falling back to device loopback on {_deviceId}.");
            ActivateLegacyLoopback(ref iidAudioClient, out clientObj);
            IsProcessLoopback = false;
        }
        else
        {
            IsProcessLoopback = true;
        }

        _audioClient = (INativeAudioClient)clientObj;

        Check(_audioClient.GetMixFormat(out var mixFormatPtr), "IAudioClient.GetMixFormat");
        Format = WaveFormat.MarshalFromPtr(mixFormatPtr);

        long defaultDevicePeriod;
        long minimumDevicePeriod;
        Check(_audioClient.GetDevicePeriod(out defaultDevicePeriod, out minimumDevicePeriod), "IAudioClient.GetDevicePeriod");

        _frameEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
        Check(_audioClient.Initialize(AUDCLNT_SHAREMODE.AUDCLNT_SHAREMODE_SHARED,
            (uint)(AUDCLNT_STREAMFLAGS.AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS.AUDCLNT_STREAMFLAGS_EVENTCALLBACK),
            defaultDevicePeriod,
            0,
            mixFormatPtr,
            Guid.Empty), "IAudioClient.Initialize");

        _audioClient.SetEventHandle(_frameEvent.SafeWaitHandle.DangerousGetHandle());

        var iidCaptureClient = typeof(INativeAudioCaptureClient).GUID;
        Check(_audioClient.GetService(ref iidCaptureClient, out var captureObj), "IAudioClient.GetService");
        _captureClient = (INativeAudioCaptureClient)captureObj;

        Log.Info($"Initialized audio client for PID {_processId}, device {_deviceId}, format {DescribeFormat(Format)}, period {defaultDevicePeriod}.");

        Marshal.FreeCoTaskMem(mixFormatPtr);
    }

    private bool TryActivateProcessLoopback(ref Guid iidAudioClient, out object clientObj)
    {
        clientObj = default!;
        var activationParams = new AUDIOCLIENT_ACTIVATION_PARAMS
        {
            ActivationType = AUDIOCLIENT_ACTIVATION_TYPE.PROCESS_LOOPBACK,
            ProcessLoopbackParams = new AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS
            {
                TargetProcessId = (uint)_processId,
                ProcessLoopbackMode = PROCESS_LOOPBACK_MODE.PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE
            }
        };

        var blobSize = Marshal.SizeOf(activationParams);
        var blobPtr = Marshal.AllocHGlobal(blobSize);
        try
        {
            Marshal.StructureToPtr(activationParams, blobPtr, false);
            var propVariant = new PROPVARIANT
            {
                vt = (ushort)VarEnum.VT_BLOB,
                blob = new BLOB
                {
                    cbSize = blobSize,
                    pBlobData = blobPtr
                }
            };

            var handler = new ActivateAudioInterfaceCompletionHandler();
            var hr = ActivateAudioInterfaceAsync(
                VirtualAudioDeviceProcessLoopback,
                ref iidAudioClient,
                ref propVariant,
                handler,
                out var asyncOperation);

            if (hr != 0)
            {
                Log.Error($"ActivateAudioInterfaceAsync failed HR=0x{hr:X8} for PID {_processId}");
                return false;
            }

            clientObj = handler.WaitForResult();
            Marshal.ReleaseComObject(asyncOperation);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"Process loopback activation failed for PID {_processId}", ex);
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    private void ActivateLegacyLoopback(ref Guid iidAudioClient, out object clientObj)
    {
        var clsidDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        var enumeratorType = Type.GetTypeFromCLSID(clsidDeviceEnumerator, throwOnError: true)!;
        var enumerator = (INativeDeviceEnumerator)Activator.CreateInstance(enumeratorType)!;
        Check(enumerator.GetDevice(_deviceId, out var device), "IMMDeviceEnumerator.GetDevice");
        try
        {
            var emptyParams = default(PROPVARIANT);
            Check(device.Activate(ref iidAudioClient, CLSCTX.CLSCTX_ALL, ref emptyParams, out clientObj), "IMMDevice.Activate");
        }
        finally
        {
            Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    private sealed class ActivateAudioInterfaceCompletionHandler : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        private readonly TaskCompletionSource<object> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation)
        {
            var hr = activateOperation.GetActivateResult(out var activateResult, out var activatedInterface);
            if (hr != 0)
            {
                _tcs.TrySetException(new COMException("GetActivateResult failed", hr));
                return hr;
            }

            if (activateResult != 0)
            {
                _tcs.TrySetException(new COMException("ActivateAudioInterfaceAsync failed", activateResult));
                return activateResult;
            }

            _tcs.TrySetResult(activatedInterface);
            return 0;
        }

        public object WaitForResult() => _tcs.Task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Log.Info($"ProcessLoopbackCapture.Dispose for PID {_processId}");
        Stop();
        if (_captureClient != null)
        {
            Marshal.ReleaseComObject(_captureClient);
            _captureClient = null;
        }

        if (_audioClient != null)
        {
            Marshal.ReleaseComObject(_audioClient);
            _audioClient = null;
        }
        _frameEvent?.Dispose();
    }

    private static void Check(int hr, string source)
    {
        if (hr != 0)
        {
            throw new COMException($"{source} failed", hr);
        }
    }

    private static string DescribeFormat(WaveFormat? format)
    {
        if (format == null)
            return "unknown";
        return $"{format.SampleRate}Hz {format.BitsPerSample}bit {format.Channels}ch";
    }

    #region Interop

    [DllImport("Mmdevapi.dll", ExactSpelling = true)]
    private static extern int ActivateAudioInterfaceAsync(
        [MarshalAs(UnmanagedType.LPWStr)] string deviceInterfacePath,
        [MarshalAs(UnmanagedType.LPStruct)] ref Guid riid,
        ref PROPVARIANT activationParams,
        IActivateAudioInterfaceCompletionHandler completionHandler,
        out IActivateAudioInterfaceAsyncOperation activationOperation);

    private enum AUDCLNT_SHAREMODE
    {
        AUDCLNT_SHAREMODE_SHARED,
        AUDCLNT_SHAREMODE_EXCLUSIVE
    }

    [Flags]
    private enum AUDCLNT_STREAMFLAGS : uint
    {
        AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000,
        AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000,
    }

    [Flags]
    private enum AudioClientBufferFlags
    {
        None = 0,
        AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY = 0x1,
        AUDCLNT_BUFFERFLAGS_SILENT = 0x2,
        AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR = 0x4
    }

    private enum AUDIOCLIENT_ACTIVATION_TYPE
    {
        DEFAULT = 0,
        PROCESS_LOOPBACK = 1
    }

    private enum PROCESS_LOOPBACK_MODE : uint
    {
        PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE = 0,
        PROCESS_LOOPBACK_MODE_EXCLUDE_TARGET_PROCESS_TREE = 1
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS
    {
        public uint TargetProcessId;
        public PROCESS_LOOPBACK_MODE ProcessLoopbackMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AUDIOCLIENT_ACTIVATION_PARAMS
    {
        public AUDIOCLIENT_ACTIVATION_TYPE ActivationType;
        public AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS ProcessLoopbackParams;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLOB
    {
        public int cbSize;
        public IntPtr pBlobData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public BLOB blob;
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeDeviceEnumerator
    {
        int EnumAudioEndpoints(EDataFlow dataFlow, DeviceState dwStateMask, out INativeDeviceCollection? ppDevices);
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out INativeDevice ppDevice);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out INativeDevice ppDevice);
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeDevice
    {
        int Activate(ref Guid iid, CLSCTX dwClsCtx, ref PROPVARIANT pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out INativePropertyStore ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        int GetState(out DeviceState pdwState);
    }

    [ComImport]
    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativePropertyStore
    {
        int GetCount(out int cProps);
        int GetAt(int iProp, out PROPERTYKEY pkey);
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
        int Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public int pid;
    }

    private enum EDataFlow
    {
        eRender,
        eCapture,
        eAll,
    }

    private enum ERole
    {
        eConsole,
        eMultimedia,
        eCommunications,
    }

    [Flags]
    private enum DeviceState
    {
        Active = 0x00000001,
        Disabled = 0x00000002,
        NotPresent = 0x00000004,
        Unplugged = 0x00000008,
        All = 0x0000000F
    }

    [ComImport]
    [Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeDeviceCollection
    {
        int GetCount(out int pcDevices);
        int Item(int nDevice, out INativeDevice ppDevice);
    }

    [ComImport]
    [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeAudioClient
    {
        int Initialize(AUDCLNT_SHAREMODE ShareMode, uint StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, [MarshalAs(UnmanagedType.LPStruct)] Guid AudioSessionGuid);
        int GetBufferSize(out uint NumBufferFrames);
        int GetStreamLatency(out long phnsLatency);
        int GetCurrentPadding(out uint NumPaddingFrames);
        int IsFormatSupported(AUDCLNT_SHAREMODE ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
        int GetMixFormat(out IntPtr ppDeviceFormat);
        int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        int Start();
        int Stop();
        int Reset();
        int SetEventHandle(IntPtr eventHandle);
        int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [ComImport]
    [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeAudioCaptureClient
    {
        int GetBuffer(out IntPtr data, out uint numFramesToRead, out AudioClientBufferFlags dwFlags, out ulong pu64DevicePosition, out ulong pu64QpcPosition);
        int ReleaseBuffer(uint numFramesRead);
        int GetNextPacketSize(out uint numFramesInNextPacket);
    }

    private enum CLSCTX
    {
        CLSCTX_INPROC_SERVER = 0x1,
        CLSCTX_INPROC_HANDLER = 0x2,
        CLSCTX_LOCAL_SERVER = 0x4,
        CLSCTX_REMOTE_SERVER = 0x10,
        CLSCTX_ALL = CLSCTX_INPROC_SERVER | CLSCTX_INPROC_HANDLER | CLSCTX_LOCAL_SERVER | CLSCTX_REMOTE_SERVER
    }

    [ComImport]
    [Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAgileObject
    {
    }

    [ComImport]
    [Guid("41D949AB-9862-444A-80F6-C261334DA5EB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceCompletionHandler
    {
        int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation);
    }

    [ComImport]
    [Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceAsyncOperation
    {
        int GetActivateResult(out int activateResult, [MarshalAs(UnmanagedType.IUnknown)] out object activatedInterface);
    }

    #endregion
}
