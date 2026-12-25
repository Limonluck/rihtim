using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rihtim;

public static class Icons
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAP { public int Type, Width, Height, Stride; public short Planes, Bits; public IntPtr Data; }
    [StructLayout(LayoutKind.Sequential)] private struct HEADER { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] private static extern void SHCreateItemFromParsingName(string path, IntPtr ctx, [MarshalAs(UnmanagedType.LPStruct)] Guid id, out IImageFactory item);
    [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr h, int size, out BITMAP b);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr h, int start, int lines, byte[] bits, ref HEADER info, int usage);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);

    private static readonly string[] Own = [".exe", ".lnk", ".ico", ".url", ".appref-ms"];
    public static readonly string[] Pictures = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"];
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new();
    private static readonly BlockingCollection<Action> Work = [];

    static Icons()
    {
        for (var i = 0; i < 2; i++)
        {
            var t = new Thread(() => { foreach (var job in Work.GetConsumingEnumerable()) job(); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }
    }

    public static Task<ImageSource?> Get(string path, int size, bool folder = false, bool preview = false)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var single = preview || path.StartsWith("shell:") || (!folder && (Own.Contains(ext) || Pictures.Contains(ext)));
        var key = $"{size}|{preview}|" + (single ? path : folder ? "<klasor>" : ext);
        if (Cache.TryGetValue(key, out var known)) return Task.FromResult(known);
        var done = new TaskCompletionSource<ImageSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Work.Add(() =>
        {
            if (!Cache.TryGetValue(key, out var image))
            {
                image = preview && ext == ".pdf" ? Page(path) : null;
                image ??= Load(folder && !single ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : path, size, preview || Pictures.Contains(ext) ? 0 : 4);
                if (Cache.Count > 1500) Cache.Clear();
                Cache[key] = image;
            }
            done.SetResult(image);
        });
        return done.Task;
    }

    private static ImageSource? Page(string path)
    {
        var target = Path.Combine(Path.GetTempPath(), $"rihtim-{Guid.NewGuid():N}.png");
        try
        {
            using var run = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "PdfOnizle.exe")) { ArgumentList = { path, target }, CreateNoWindow = true, UseShellExecute = false });
            if (run == null || !run.WaitForExit(6000) || run.ExitCode != 0) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(target);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or NotSupportedException) { return null; }
        finally { File.Delete(target); }
    }

    private static ImageSource? Load(string path, int size, int flags)
    {
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IImageFactory).GUID, out var factory);
            if (factory.GetImage(new SIZE { W = size, H = size }, flags, out var bitmap) != 0 || bitmap == IntPtr.Zero) return null;
            try { return Convert(bitmap); }
            finally { DeleteObject(bitmap); }
        }
        catch { return null; }
    }

    private static ImageSource? Convert(IntPtr bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<BITMAP>(), out var b) == 0) return null;
        var bits = new byte[b.Width * b.Height * 4];
        var header = new HEADER { Size = 40, Width = b.Width, Height = -b.Height, Planes = 1, Bits = 32 };
        var dc = GetDC(IntPtr.Zero);
        GetDIBits(dc, bitmap, 0, b.Height, bits, ref header, 0);
        ReleaseDC(IntPtr.Zero, dc);
        var solid = true;
        for (var i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { solid = false; break; }
        if (solid) for (var i = 3; i < bits.Length; i += 4) bits[i] = 255;
        var image = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, bits, b.Width * 4);
        image.Freeze();
        return image;
    }
}
