using System.Diagnostics;
using System.IO;

namespace Rihtim;

public sealed record Node(string Name, string Path, bool Folder, DateTime Changed, long Size, string? Note = null, IntPtr Window = default);

public static class Files
{
    private static readonly HashSet<string> Noise = new(StringComparer.OrdinalIgnoreCase) { "node_modules", "vendor", "__pycache__", "desktop.ini", "Thumbs.db" };
    private static readonly EnumerationOptions Quiet = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };

    public static bool Skip(string name) => name.StartsWith('.') || name.StartsWith("~$") || Noise.Contains(name);

    public static IEnumerable<FileSystemInfo> Children(string folder) => new DirectoryInfo(folder).EnumerateFileSystemInfos("*", Quiet).Where(f => !Skip(f.Name));

    public static List<Node> List(string folder)
    {
        try
        {
            var all = Children(folder).Select(Read).ToList();
            return [.. all.Where(n => n.Folder).OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase), .. all.Where(n => !n.Folder).OrderByDescending(n => n.Changed)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public static Node Read(FileSystemInfo f)
    {
        var folder = (f.Attributes & FileAttributes.Directory) != 0;
        return new Node(f.Name, f.FullName, folder, f.LastWriteTime, folder ? 0 : ((FileInfo)f).Length);
    }

    public static List<Node> Opened(int take)
    {
        var found = new List<Node>();
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if (!Directory.Exists(folder)) return found;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        foreach (var link in new DirectoryInfo(folder).EnumerateFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(80))
        {
            try
            {
                string target = shell.CreateShortcut(link.FullName).TargetPath;
                if (target.Length == 0 || !File.Exists(target) || found.Any(n => n.Path == target)) continue;
                var info = new FileInfo(target);
                found.Add(new Node(info.Name, target, false, link.LastWriteTime, info.Length));
                if (found.Count == take) break;
            }
            catch (Exception e) when (e is IOException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
        }
        return found;
    }

    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = File.Exists(path) ? Path.GetDirectoryName(path)! : "" }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { System.Windows.MessageBox.Show("Açılamadı: " + path, "Rıhtım"); }
    }

    public static void Reveal(string path) => Process.Start("explorer.exe", $"/select,\"{path}\"");

    public static string Detail(Node n)
    {
        var when = n.Changed.Date == DateTime.Today ? "bugün " + n.Changed.ToString("HH:mm") : n.Changed.Date == DateTime.Today.AddDays(-1) ? "dün " + n.Changed.ToString("HH:mm") : n.Changed.ToString("d MMM yyyy");
        return n.Folder ? when : $"{when} · {SizeOf(n.Size)}";
    }

    private static string SizeOf(long b) => b < 1024 ? b + " B" : b < 1 << 20 ? b / 1024 + " KB" : b < 1L << 30 ? (b / 1048576.0).ToString("0.#") + " MB" : (b / 1073741824.0).ToString("0.##") + " GB";
}
