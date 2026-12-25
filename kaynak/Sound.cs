using System.Runtime.InteropServices;

namespace Rihtim;

public static class Sound
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class Enumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice { [PreserveSig] int Activate(ref Guid id, int context, IntPtr options, out IVolume volume); }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        [PreserveSig] int Register(IntPtr p);
        [PreserveSig] int Unregister(IntPtr p);
        [PreserveSig] int GetChannelCount(out int n);
        [PreserveSig] int SetLevel(float db, IntPtr context);
        [PreserveSig] int SetScalar(float level, IntPtr context);
        [PreserveSig] int GetLevel(out float db);
        [PreserveSig] int GetScalar(out float level);
        [PreserveSig] int SetChannelLevel(int n, float db, IntPtr context);
        [PreserveSig] int SetChannelScalar(int n, float level, IntPtr context);
        [PreserveSig] int GetChannelLevel(int n, out float db);
        [PreserveSig] int GetChannelScalar(int n, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, IntPtr context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
    }

    private static T Use<T>(Func<IVolume, T> work, T none)
    {
        var devices = (IEnumerator)new Enumerator();
        try
        {
            if (devices.GetDefaultAudioEndpoint(0, 1, out var device) != 0) return none;
            var id = typeof(IVolume).GUID;
            if (device.Activate(ref id, 23, IntPtr.Zero, out var volume) != 0) return none;
            try { return work(volume); }
            finally
            {
                Marshal.ReleaseComObject(volume);
                Marshal.ReleaseComObject(device);
            }
        }
        finally { Marshal.ReleaseComObject(devices); }
    }

    public static (double Level, bool Muted)? Read() => Use<(double, bool)?>(v =>
    {
        v.GetScalar(out var level);
        v.GetMute(out var muted);
        return (level, muted);
    }, null);

    public static void Set(double level) => Use(v =>
    {
        if (level > 0) v.SetMute(false, IntPtr.Zero);
        return v.SetScalar((float)Math.Clamp(level, 0, 1), IntPtr.Zero);
    }, 0);

    public static void Nudge(double by)
    {
        if (Read() is { } now) Set(now.Level + by);
    }

    public static void Mute(bool on) => Use(v => v.SetMute(on, IntPtr.Zero), 0);
}
