using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Rihtim;

public static class OpenWindows
{
    private delegate bool Each(IntPtr h, IntPtr p);

    [DllImport("user32.dll")] private static extern bool EnumWindows(Each f, IntPtr p);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, int how);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);

    public static List<Node> List()
    {
        var found = new List<Node>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero || (GetLong(h, -20).ToInt64() & 0x80) != 0) return true;
            if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
            var text = new StringBuilder(260);
            if (GetClassName(h, text, 260) > 0 && text.ToString() is "Progman" or "WorkerW") return true;
            if (GetWindowText(h, text, 260) == 0) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId) return true;
            var path = PathOf(pid);
            found.Add(new Node(text.ToString(), path, false, DateTime.MinValue, 0, (IsIconic(h) ? "Aşağı indirilmiş · " : "") + NameOf(path), h));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);

    public static bool Spared(Node n) => System.IO.Path.GetFileName(n.Path).ToLowerInvariant() is "claude.exe" or "cmd.exe" or "conhost.exe" or "openconsole.exe" or "windowsterminal.exe";

    public static async Task<bool> Close(IntPtr h)
    {
        PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);
        for (var i = 0; i < 16; i++)
        {
            await Task.Delay(120);
            if (!IsWindowVisible(h)) return true;
        }
        return false;
    }

    public static void Bring(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9);
        Native.SetForegroundWindow(h);
    }

    private static string PathOf(uint pid)
    {
        var process = OpenProcess(0x1000, false, pid);
        if (process == IntPtr.Zero) return "";
        var text = new StringBuilder(1024);
        var n = text.Capacity;
        var ok = QueryFullProcessImageName(process, 0, text, ref n);
        CloseHandle(process);
        return ok ? text.ToString() : "";
    }

    private static string NameOf(string path)
    {
        if (path.Length == 0) return "Program";
        if (path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return "Windows uygulaması";
        try { return FileVersionInfo.GetVersionInfo(path).FileDescription is { Length: > 0 } name ? name.Trim() : System.IO.Path.GetFileNameWithoutExtension(path); }
        catch (System.IO.FileNotFoundException) { return "Program"; }
    }
}
