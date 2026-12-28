using System.Runtime.InteropServices;
using NetoRemote.Core.Audio;

namespace NetoRemote.Server.Native;

/// <summary>
/// Controle real de volume do Windows via Core Audio COM (IMMDeviceEnumerator / IAudioEndpointVolume),
/// sem pacotes de terceiros.
/// </summary>
public sealed class CoreAudioVolumeService : IVolumeService
{
    private const int ERender = 0;
    private const int EMultimedia = 1;
    private const uint ClsctxAll = 23;

    public VolumeState GetState()
    {
        return ExecuteOnEndpoint(ep =>
        {
            Marshal.ThrowExceptionForHR(ep.GetMasterVolumeLevelScalar(out var scalar));
            Marshal.ThrowExceptionForHR(ep.GetMute(out var muted));
            return new VolumeState((int)Math.Round(scalar * 100f), muted);
        });
    }

    public VolumeState SetVolume(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        return ExecuteOnEndpoint(ep =>
        {
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(ep.SetMasterVolumeLevelScalar(clamped / 100f, ref ctx));
            Marshal.ThrowExceptionForHR(ep.GetMute(out var muted));
            return new VolumeState(clamped, muted);
        });
    }

    public VolumeState AdjustVolume(int deltaPercent)
    {
        return ExecuteOnEndpoint(ep =>
        {
            Marshal.ThrowExceptionForHR(ep.GetMasterVolumeLevelScalar(out var current));
            var next = Math.Clamp((int)Math.Round(current * 100f) + deltaPercent, 0, 100);
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(ep.SetMasterVolumeLevelScalar(next / 100f, ref ctx));
            Marshal.ThrowExceptionForHR(ep.GetMute(out var muted));
            return new VolumeState(next, muted);
        });
    }

    public VolumeState SetMute(bool muted)
    {
        return ExecuteOnEndpoint(ep =>
        {
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(ep.SetMute(muted, ref ctx));
            Marshal.ThrowExceptionForHR(ep.GetMasterVolumeLevelScalar(out var scalar));
            return new VolumeState((int)Math.Round(scalar * 100f), muted);
        });
    }

    public VolumeState ToggleMute()
    {
        return ExecuteOnEndpoint(ep =>
        {
            Marshal.ThrowExceptionForHR(ep.GetMute(out var currentMuted));
            var nextMuted = !currentMuted;
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(ep.SetMute(nextMuted, ref ctx));
            Marshal.ThrowExceptionForHR(ep.GetMasterVolumeLevelScalar(out var scalar));
            return new VolumeState((int)Math.Round(scalar * 100f), nextMuted);
        });
    }

    private static VolumeState ExecuteOnEndpoint(Func<IAudioEndpointVolume, VolumeState> action)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpoint = null;

        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            var hr = enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out device);
            if (hr != 0 || device is null)
                return new VolumeState(0, false);

            var iid = typeof(IAudioEndpointVolume).GUID;
            hr = device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var obj);
            if (hr != 0 || obj is null)
                return new VolumeState(0, false);

            endpoint = (IAudioEndpointVolume)obj;
            return action(endpoint);
        }
        catch
        {
            return new VolumeState(0, false);
        }
        finally
        {
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int NotImpl1();
        int NotImpl2();
        int GetChannelCount(out int pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
