using System.Runtime.InteropServices;
using WislandUI.Application.Ports.Outbound;

namespace WislandUI.Adapters.Desktop;

public sealed class WindowsAudioVolume : IAudioVolume
{
    public int? Read() => Access(null);

    public int? Write(int percentage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percentage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percentage, 100);
        return Access(percentage);
    }

    private static int? Access(int? value)
    {
        object? enumeratorObject = null;
        IMMDevice? device = null;
        object? volumeObject = null;
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!;
            enumeratorObject = Activator.CreateInstance(type);
            if (enumeratorObject is not IMMDeviceEnumerator enumerator) return null;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) < 0 || device is null) return null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out volumeObject) < 0 ||
                volumeObject is not IAudioEndpointVolume volume) return null;
            if (value.HasValue && volume.SetMasterVolumeLevelScalar(value.Value / 100f, IntPtr.Zero) < 0) return null;
            if (volume.GetMasterVolumeLevelScalar(out float scalar) < 0 || !float.IsFinite(scalar)) return null;
            return Math.Clamp((int)Math.Round(scalar * 100), 0, 100);
        }
        catch (Exception error) when (error is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (volumeObject is not null && Marshal.IsComObject(volumeObject)) Marshal.ReleaseComObject(volumeObject);
            if (device is not null && Marshal.IsComObject(device)) Marshal.ReleaseComObject(device);
            if (enumeratorObject is not null && Marshal.IsComObject(enumeratorObject)) Marshal.ReleaseComObject(enumeratorObject);
        }
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint clsctx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object? instance);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float decibels, IntPtr context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);
        [PreserveSig] int GetMasterVolumeLevel(out float decibels);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    }
}
