using System;
using System.Runtime.InteropServices;
namespace Parallox;
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumeratorCom {}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator {
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection {
    [PreserveSig] int GetCount(out uint pcDevices);
    [PreserveSig] int Item(uint nDevice, out IMMDevice ppDevice);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice {
    [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
}

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionManager2 {
    [PreserveSig] int GetAudioSessionControl(IntPtr AudioSessionGuid, uint StreamFlags, out IntPtr SessionControl);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr AudioSessionGuid, uint StreamFlags, out IntPtr AudioVolume);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEnumerator {
    [PreserveSig] int GetCount(out int SessionCount);
    [PreserveSig] int GetSession(int SessionCount, out IAudioSessionControl Session);
}

[ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl {}

[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl2 {
    [PreserveSig] int GetState(out int pRetVal);
    [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
    [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
    [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
    [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
    [PreserveSig] int GetGroupingParam(out Guid pRetVal);
    [PreserveSig] int SetGroupingParam(ref Guid Override, ref Guid EventContext);
    [PreserveSig] int RegisterAudioSessionNotification(IntPtr NewNotifications);
    [PreserveSig] int UnregisterAudioSessionNotification(IntPtr NewNotifications);
    [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
    [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
    [PreserveSig] int GetProcessId(out uint pRetVal);
    [PreserveSig] int IsSystemSoundsSession();
    [PreserveSig] int SetDuckingPreference(bool optOut);
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISimpleAudioVolume {
    [PreserveSig] int SetMasterVolume(float fLevel, ref Guid EventContext);
    [PreserveSig] int GetMasterVolume(out float pfLevel);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
}

public static class AudioHelper {
    public static bool SetProcessMute(int pid, bool mute) {
        IMMDeviceEnumerator enumerator = null;
        IMMDeviceCollection collection = null;
        bool applied = false;
        try {
            enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
            if (enumerator.EnumAudioEndpoints(0, 1, out collection) != 0 || collection == null) return false;
            uint deviceCount = 0;
            if (collection.GetCount(out deviceCount) != 0) return false;

            for (uint d = 0; d < deviceCount; d++) {
                IMMDevice device = null;
                object mgrObj = null;
                IAudioSessionEnumerator sessionEnum = null;
                try {
                    if (collection.Item(d, out device) != 0 || device == null) continue;

                    Guid iidMgr = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
                    if (device.Activate(ref iidMgr, 23, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) continue;

                    IAudioSessionManager2 mgr = (IAudioSessionManager2)mgrObj;
                    if (mgr.GetSessionEnumerator(out sessionEnum) != 0 || sessionEnum == null) continue;

                    int count = 0;
                    sessionEnum.GetCount(out count);
                    for (int i = 0; i < count; i++) {
                        IAudioSessionControl ctl = null;
                        try {
                            if (sessionEnum.GetSession(i, out ctl) == 0 && ctl != null) {
                                IAudioSessionControl2 ctl2 = ctl as IAudioSessionControl2;
                                if (ctl2 != null) {
                                    uint spid = 0;
                                    if (ctl2.GetProcessId(out spid) == 0 && (int)spid == pid) {
                                        ISimpleAudioVolume vol = ctl as ISimpleAudioVolume;
                                        if (vol != null) {
                                            Guid ctx = Guid.Empty;
                                            if (vol.SetMute(mute, ref ctx) == 0) {
                                                applied = true;
                                            }
                                        }
                                    }
                                }
                            }
                        } finally {
                            if (ctl != null) Marshal.ReleaseComObject(ctl);
                        }
                    }
                } finally {
                    if (sessionEnum != null) Marshal.ReleaseComObject(sessionEnum);
                    if (mgrObj != null) Marshal.ReleaseComObject(mgrObj);
                    if (device != null) Marshal.ReleaseComObject(device);
                }
            }
        } catch {
            return false;
        } finally {
            if (collection != null) Marshal.ReleaseComObject(collection);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
        return applied;
    }
}
