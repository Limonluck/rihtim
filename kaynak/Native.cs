using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;

namespace Rihtim;

public readonly record struct Px(int X, int Y);

public readonly record struct Area(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool Has(Px p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;
    public bool Touches(Area o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;
}

public sealed record Display(IntPtr Handle, Area Full, Area Work, double Scale);

public static class Native
{
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; public Area ToArea() => new(L, T, R, B); }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int Size; public RECT Full, Work; public int Flags; }

    private delegate bool EnumProc(IntPtr hwnd, IntPtr p);

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, int flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    private static readonly string[] Desktops = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow"];

    public static bool ControlDown => (GetAsyncKeyState(17) & 0x8000) != 0;

    public static bool MouseDown => (GetAsyncKeyState(1) & 0x8000) != 0;

    public static Px Cursor()
    {
        GetCursorPos(out var p);
        return new Px(p.X, p.Y);
    }

    public static Display DisplayAt(Px at)
    {
        var m = MonitorFromPoint(new POINT { X = at.X, Y = at.Y }, 2);
        var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(m, ref i);
        GetDpiForMonitor(m, 0, out var dpi, out _);
        Area full = i.Full.ToArea(), work = i.Work.ToArea();
        foreach (var own in Taskbar.Reserved)
            if (own.Left == full.Left && own.Right == full.Right && work.Bottom == own.Top) work = work with { Bottom = own.Bottom };
        return new Display(m, full, work, dpi / 96.0);
    }

    public static void Quiet(System.Windows.Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        SetLong(h, -20, (IntPtr)(GetLong(h, -20).ToInt64() | 0x08000000 | 0x00000080));
    }

    public static void Place(System.Windows.Window w, Area a, bool activate = false)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        var flags = activate ? 0 : 0x0010;
        SetWindowPos(h, new IntPtr(-1), a.Left, a.Top, 0, 0, flags | 0x0001);
        SetWindowPos(h, new IntPtr(-1), a.Left, a.Top, a.Width, a.Height, flags);
    }

    public static bool FullScreenOn(Display d)
    {
        var full = false;
        EnumWindows((h, _) =>
        {
            if (!Real(h) || !GetWindowRect(h, out var r)) return true;
            var a = r.ToArea();
            var wide = Math.Min(a.Right, d.Full.Right) - Math.Max(a.Left, d.Full.Left);
            var tall = Math.Min(a.Bottom, d.Full.Bottom) - Math.Max(a.Top, d.Full.Top);
            if (wide < d.Full.Width * 0.7 || tall < d.Full.Height * 0.7) return true;
            var framed = IsZoomed(h) && (GetLong(h, -16).ToInt64() & 0x00C00000) == 0x00C00000;
            full = !framed && wide >= d.Full.Width && tall >= d.Full.Height;
            return false;
        }, IntPtr.Zero);
        return full;
    }

    private static bool Real(IntPtr h)
    {
        if (!IsWindowVisible(h) || IsIconic(h)) return false;
        GetWindowThreadProcessId(h, out var pid);
        if (pid == (uint)Environment.ProcessId) return false;
        if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
        return (GetLong(h, -20).ToInt64() & 0x000000A0) == 0 && !Desktops.Contains(ClassOf(h));
    }

    public static bool Covered(Area zone)
    {
        var hit = false;
        EnumWindows((h, _) =>
        {
            if (!Real(h)) return true;
            if (DwmGetWindowAttribute(h, 9, out RECT r, 16) != 0 && !GetWindowRect(h, out r)) return true;
            var a = r.ToArea();
            if (a.Width < 60 || a.Height < 60 || !a.Touches(zone)) return true;
            hit = true;
            return false;
        }, IntPtr.Zero);
        return hit;
    }

    private static string ClassOf(IntPtr h)
    {
        var s = new StringBuilder(128);
        GetClassName(h, s, 128);
        return s.ToString();
    }
}
