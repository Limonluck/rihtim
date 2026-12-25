using System.Runtime.InteropServices;

namespace Rihtim;

public static class Taskbar
{
    [StructLayout(LayoutKind.Sequential)] private struct Data { public int Size; public IntPtr Window; public uint Message, Edge; public int L, T, R, B; public IntPtr State; }

    [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(int message, ref Data data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string? title);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

    public static void Hide()
    {
        Slide(true);
        Again();
    }

    public static void Again()
    {
        foreach (var h in Bars()) if (IsWindowVisible(h)) ShowWindow(h, 0);
    }

    public static void Show(bool slides)
    {
        foreach (var h in Bars()) ShowWindow(h, 5);
        Slide(slides);
    }

    private static readonly Dictionary<IntPtr, Area> Held = [];

    public static IEnumerable<Area> Reserved => Held.Values;

    public static void Reserve(IntPtr owner, uint message, Area full, int height)
    {
        var data = new Data { Size = Marshal.SizeOf<Data>(), Window = owner, Message = message };
        SHAppBarMessage(0, ref data);
        data.Edge = 3;
        (data.L, data.T, data.R, data.B) = (full.Left, full.Bottom - height, full.Right, full.Bottom);
        SHAppBarMessage(2, ref data);
        data.T = data.B - height;
        var wanted = new Area(data.L, data.T, data.R, data.B);
        if (Held.TryGetValue(owner, out var now) && now == wanted) return;
        Held[owner] = wanted;
        SHAppBarMessage(3, ref data);
        Held[owner] = new Area(data.L, data.T, data.R, data.B);
    }

    public static void Release(IntPtr owner)
    {
        if (!Held.Remove(owner)) return;
        var data = new Data { Size = Marshal.SizeOf<Data>(), Window = owner };
        SHAppBarMessage(1, ref data);
    }

    public static bool Slides
    {
        get
        {
            var data = new Data { Size = Marshal.SizeOf<Data>() };
            return (SHAppBarMessage(4, ref data).ToInt64() & 1) != 0;
        }
    }

    private static void Slide(bool on)
    {
        var data = new Data { Size = Marshal.SizeOf<Data>(), Window = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null), State = on ? 1 : 0 };
        SHAppBarMessage(10, ref data);
    }

    private static List<IntPtr> Bars()
    {
        var found = new List<IntPtr>();
        foreach (var name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (var h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, name, null); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, name, null)) found.Add(h);
        return found;
    }
}
