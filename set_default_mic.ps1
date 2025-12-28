
$deviceId = "{0.0.1.00000000}.{ED4045E3-07A8-4660-96B7-642AA15A18AB}"

$code = @"
using System;
using System.Runtime.InteropServices;

namespace AudioSwitcher
{
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(string pszDeviceName, out IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat(string pszDeviceName, int bDefault, out IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat(string pszDeviceName);
        [PreserveSig] int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod(string pszDeviceName, int bDefault, out long pmftDefault, out long pmftMinimum);
        [PreserveSig] int SetProcessingPeriod(string pszDeviceName, long pmftPeriod);
        [PreserveSig] int GetShareMode(string pszDeviceName, out int pMode);
        [PreserveSig] int SetShareMode(string pszDeviceName, int mode);
        [PreserveSig] int GetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, out IntPtr pv);
        [PreserveSig] int SetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint(string pszDeviceName, int role);
        [PreserveSig] int SetEndpointVisibility(string pszDeviceName, int bVisible);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    internal class PolicyConfigClient { }

    public class AudioUtils
    {
        public static void SetDefault(string devId)
        {
            IPolicyConfig policyConfig = (IPolicyConfig)new PolicyConfigClient();
            
            // 0 = eConsole (Default Device)
            // 1 = eMultimedia
            // 2 = eCommunications (Default Communications Device)
            
            // Set as Default Device
            policyConfig.SetDefaultEndpoint(devId, 0);
            
            // Set as Default Communications Device
            policyConfig.SetDefaultEndpoint(devId, 2);
        }
    }
}
"@

try {
    Add-Type -TypeDefinition $code
    [AudioSwitcher.AudioUtils]::SetDefault($deviceId)
    Write-Host "Successfully set device '$deviceId' as default." -ForegroundColor Green
}
catch {
    Write-Error "Failed to set default device. Error: $_"
}
