
$code = @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AudioTools
{
    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, out IntPtr ppInterface);
        [PreserveSig]
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        [PreserveSig]
        int GetState(out int pdwState);
    }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [Guid("0BD7A1BE-7A1A-44DB-8397-CC539238725E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig]
        int GetCount(out int pcDevices);
        [PreserveSig]
        int Item(int nDevice, out IMMDevice ppDevice);
    }

    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out int cProps);
        [PreserveSig]
        int GetAt(int iProp, out PropertyKey pkey);
        [PreserveSig]
        int GetValue(ref PropertyKey key, out PropVariant pv);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct PropertyKey
    {
        public Guid fmtid;
        public int pid;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct PropVariant
    {
        [FieldOffset(0)]
        public short vt;
        [FieldOffset(2)]
        public short wReserved1;
        [FieldOffset(4)]
        public short wReserved2;
        [FieldOffset(6)]
        public short wReserved3;
        [FieldOffset(8)]
        public IntPtr pwszVal;
    }

    public class AudioDeviceManager
    {
        private static Guid MMDeviceEnumeratorGuid = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static Guid MMDeviceEnumeratorType = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
        private static Guid PKEY_Device_FriendlyName = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0");
        private const int PKEY_PID_Device_FriendlyName = 14;

        public static List<string> ListCaptureDevices()
        {
            var devices = new List<string>();
            Type type = Type.GetTypeFromCLSID(MMDeviceEnumeratorGuid);
            IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(type);
            
            IntPtr pCollection;
            // eCapture = 1, DEVICE_STATE_ACTIVE = 1
            enumerator.EnumAudioEndpoints(1, 1, out pCollection);
            
            IMMDeviceCollection collection = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(pCollection);
            int count;
            collection.GetCount(out count);

            for (int i = 0; i < count; i++)
            {
                IMMDevice device;
                collection.Item(i, out device);
                string id;
                device.GetId(out id);
                string name = GetDeviceName(device);
                devices.Add($"{name}|{id}");
            }
            return devices;
        }

        private static string GetDeviceName(IMMDevice device)
        {
            IntPtr pPropertyStore;
            device.OpenPropertyStore(0, out pPropertyStore);
            IPropertyStore store = (IPropertyStore)Marshal.GetObjectForIUnknown(pPropertyStore);
            
            PropertyKey key = new PropertyKey { fmtid = PKEY_Device_FriendlyName, pid = PKEY_PID_Device_FriendlyName };
            PropVariant var;
            store.GetValue(ref key, out var);
            
            string name = Marshal.PtrToStringUni(var.pwszVal);
            return name;
        }
    }
}
"@

Add-Type -TypeDefinition $code
[AudioTools.AudioDeviceManager]::ListCaptureDevices()
