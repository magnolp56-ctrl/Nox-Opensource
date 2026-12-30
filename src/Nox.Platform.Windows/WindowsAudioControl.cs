using System.Runtime.InteropServices;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Dokumentierte Core-Audio-COM-Steuerung für Systemlautstärke, Stummschaltung und Ausgabegeräte.
/// </summary>
public sealed class WindowsAudioControl : IAudioControlService
{
    private const int DataFlowRender = 0;
    private const int RoleMultimedia = 1;
    private const int DeviceStateActive = 1;
    private const int ClsCtxAll = 0x17;
    private static readonly Guid AudioEndpointVolumeIid = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly PropertyKey DeviceFriendlyNameKey = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);

    public AudioStateSnapshot GetState()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? defaultDevice = null;
        IAudioEndpointVolume? volume = null;
        List<AudioDeviceInfo> devices = [];

        try
        {
            enumerator = CreateEnumerator();
            string defaultId = string.Empty;

            if (enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleMultimedia, out defaultDevice) == 0 && defaultDevice is not null)
            {
                defaultDevice.GetId(out defaultId);
                volume = ActivateVolume(defaultDevice);
            }

            if (enumerator.EnumAudioEndpoints(DataFlowRender, DeviceStateActive, out IMMDeviceCollection? collection) == 0 && collection is not null)
            {
                try
                {
                    collection.GetCount(out uint count);
                    for (uint i = 0; i < count; i++)
                    {
                        if (collection.Item(i, out IMMDevice? dev) != 0 || dev is null) continue;
                        try
                        {
                            dev.GetId(out string id);
                            string name = ReadFriendlyName(dev);
                            devices.Add(new AudioDeviceInfo(id, name, string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)));
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(dev);
                        }
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(collection);
                }
            }

            if (volume is null)
            {
                return new AudioStateSnapshot(false, 0, false, devices, "Kein Standard-Audioausgabegerät verfügbar.");
            }

            volume.GetMasterVolumeLevelScalar(out float level);
            volume.GetMute(out bool muted);
            int percent = (int)Math.Round(Math.Clamp(level, 0f, 1f) * 100f);
            return new AudioStateSnapshot(true, percent, muted, devices, "Bereit (Core Audio).");
        }
        catch (Exception ex)
        {
            return new AudioStateSnapshot(false, 0, false, devices, $"Audio-Status nicht verfügbar: {ex.Message}");
        }
        finally
        {
            if (volume is not null) Marshal.ReleaseComObject(volume);
            if (defaultDevice is not null) Marshal.ReleaseComObject(defaultDevice);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public bool TrySetVolume(int volumePercent)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? defaultDevice = null;
        IAudioEndpointVolume? volume = null;
        try
        {
            enumerator = CreateEnumerator();
            if (enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleMultimedia, out defaultDevice) != 0 || defaultDevice is null)
                return false;
            volume = ActivateVolume(defaultDevice);
            if (volume is null) return false;
            float scalar = Math.Clamp(volumePercent, 0, 100) / 100f;
            return volume.SetMasterVolumeLevelScalar(scalar, Guid.Empty) == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (volume is not null) Marshal.ReleaseComObject(volume);
            if (defaultDevice is not null) Marshal.ReleaseComObject(defaultDevice);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public bool TrySetMuted(bool muted)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? defaultDevice = null;
        IAudioEndpointVolume? volume = null;
        try
        {
            enumerator = CreateEnumerator();
            if (enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleMultimedia, out defaultDevice) != 0 || defaultDevice is null)
                return false;
            volume = ActivateVolume(defaultDevice);
            if (volume is null) return false;
            return volume.SetMute(muted, Guid.Empty) == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (volume is not null) Marshal.ReleaseComObject(volume);
            if (defaultDevice is not null) Marshal.ReleaseComObject(defaultDevice);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private static IMMDeviceEnumerator CreateEnumerator() =>
        (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();

    private static IAudioEndpointVolume? ActivateVolume(IMMDevice device)
    {
        Guid iid = AudioEndpointVolumeIid;
        return device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out object obj) == 0
            ? obj as IAudioEndpointVolume
            : null;
    }

    private static string ReadFriendlyName(IMMDevice device)
    {
        IPropertyStore? store = null;
        try
        {
            if (device.OpenPropertyStore(0, out store) != 0 || store is null) return "Ausgabegerät";
            PropertyKey key = DeviceFriendlyNameKey;
            if (store.GetValue(ref key, out PropVariant pv) != 0) return "Ausgabegerät";
            try
            {
                if (pv.vt == 31 && pv.ptr != IntPtr.Zero) // VT_LPWSTR
                {
                    return Marshal.PtrToStringUni(pv.ptr) ?? "Ausgabegerät";
                }
                return "Ausgabegerät";
            }
            finally
            {
                _ = PropVariantClear(ref pv);
            }
        }
        catch
        {
            return "Ausgabegerät";
        }
        finally
        {
            if (store is not null) Marshal.ReleaseComObject(store);
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection? ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? ppEndpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice? ppDevice);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr pClient);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint pcDevices);
        [PreserveSig] int Item(uint nDevice, out IMMDevice? ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore? ppProperties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        [PreserveSig] int GetState(out int pdwState);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint cProps);
        [PreserveSig] int GetAt(uint iProp, out PropertyKey pkey);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant pv);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);
        [PreserveSig] int GetChannelCount(out uint pnChannelCount);
        [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
        [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
        [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid fmtid, uint pid)
    {
        public Guid fmtid = fmtid;
        public uint pid = pid;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr ptr;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant pvar);
}
