using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rihtim;

public static class Pictures
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "simgeler");

    public static string Import(string path)
    {
        BitmapSource image = new FormatConvertedBitmap(Read(path), PixelFormats.Bgra32, null, 0);
        image = Trim(image);
        var scale = 256.0 / Math.Max(image.PixelWidth, image.PixelHeight);
        if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        Directory.CreateDirectory(Folder);
        var target = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".png");
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var file = File.Create(target);
        encoder.Save(file);
        return target;
    }

    public static BitmapSource Read(string path)
    {
        using var file = File.OpenRead(path);
        var frame = BitmapDecoder.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
        frame.Freeze();
        return frame;
    }

    public static bool Shaped(BitmapSource image)
    {
        var corner = new byte[4];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, 1, 1), corner, 4, 0);
        return corner[3] < 128;
    }

    private static BitmapSource Trim(BitmapSource image)
    {
        int w = image.PixelWidth, h = image.PixelHeight;
        var p = new byte[w * h * 4];
        image.CopyPixels(p, w * 4, 0);
        bool Clear(int i) => p[i + 3] < 16;
        bool White(int i) => p[i] > 243 && p[i + 1] > 243 && p[i + 2] > 243;
        var clear = Clear(0);
        if (!clear && !White(0)) return image;
        int l = w, t = h, r = -1, b = -1;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = (y * w + x) * 4;
                if (clear ? Clear(i) : White(i)) continue;
                l = Math.Min(l, x);
                r = Math.Max(r, x);
                t = Math.Min(t, y);
                b = Math.Max(b, y);
            }
        int nw = r - l + 1, nh = b - t + 1;
        if (nw < 16 || nh < 16) return image;
        var square = Math.Abs(nw - nh) < Math.Max(nw, nh) * 0.08 && nw > w * 0.55;
        return clear || square ? new CroppedBitmap(image, new Int32Rect(l, t, nw, nh)) : image;
    }
}
