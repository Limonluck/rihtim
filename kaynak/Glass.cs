using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace Rihtim;

public sealed record Backdrop(byte[] Pixels, int Width, int Height, double Light)
{
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, int[] header, int usage, out IntPtr bits, IntPtr section, int offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int op);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();

    private static readonly object Turn = new();

    public static Task<Backdrop?> Later(Area area, int blur, Window without, double from = 0)
    {
        var self = Handle(without);
        return Task.Run(() => Take(area, blur, self, from));
    }

    public static Backdrop? Take(Area area, int blur, Window? without = null, double from = 0) => Take(area, blur, Handle(without), from);

    private static IntPtr Handle(Window? w) => w is { IsVisible: true } ? new WindowInteropHelper(w).Handle : IntPtr.Zero;

    private static Backdrop? Take(Area area, int blur, IntPtr self, double from)
    {
        lock (Turn) return Hidden(area, blur, self, from);
    }

    private static Backdrop? Hidden(Area area, int blur, IntPtr self, double from)
    {
        if (self != IntPtr.Zero)
        {
            if (!SetWindowDisplayAffinity(self, 0x11)) return null;
            DwmFlush();
            DwmFlush();
        }
        try { return Read(area, blur, from); }
        finally { if (self != IntPtr.Zero) SetWindowDisplayAffinity(self, 0); }
    }

    private static Backdrop Read(Area area, int blur, double from)
    {
        int w = Math.Max(1, area.Width / 2), h = Math.Max(1, area.Height / 2);
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateDIBSection(memory, [40, w, -h, 1 | 32 << 16, 0, 0, 0, 0, 0, 0, 0], 0, out var bits, IntPtr.Zero, 0);
        var old = SelectObject(memory, bitmap);
        SetStretchBltMode(memory, 4);
        StretchBlt(memory, 0, 0, w, h, screen, area.Left, area.Top, area.Width, area.Height, 0x00CC0020);
        var pixels = new byte[w * h * 4];
        Marshal.Copy(bits, pixels, 0, pixels.Length);
        SelectObject(memory, old);
        DeleteObject(bitmap);
        DeleteDC(memory);
        ReleaseDC(IntPtr.Zero, screen);

        var spare = new byte[pixels.Length];
        for (var i = 0; i < 3 && blur > 0; i++)
        {
            Smooth(pixels, spare, h, w, 4, w * 4, blur);
            Smooth(spare, pixels, w, h, w * 4, 4, blur);
        }
        long sum = 0, n = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (i % 64 != 0 || i < pixels.Length * from) continue;
            sum += (pixels[i] * 29 + pixels[i + 1] * 150 + pixels[i + 2] * 77) >> 8;
            n++;
        }
        return new Backdrop(pixels, w, h, sum / 255.0 / Math.Max(1, n));
    }

    private static void Smooth(byte[] from, byte[] to, int lines, int length, int step, int jump, int r) => Parallel.For(0, lines, line =>
    {
        var start = line * jump;
        for (var c = 0; c < 3; c++)
        {
            var sum = 0;
            for (var i = -r; i <= r; i++) sum += from[start + Math.Clamp(i, 0, length - 1) * step + c];
            for (var i = 0; i < length; i++)
            {
                to[start + i * step + c] = (byte)(sum / (2 * r + 1));
                sum += from[start + Math.Min(i + r + 1, length - 1) * step + c] - from[start + Math.Max(i - r, 0) * step + c];
            }
        }
    });
}

public sealed class Glass
{
    private const float Merge = 26, Reach = 36;

    public readonly Image Face = new() { IsHitTestVisible = false, Stretch = Stretch.Fill };

    private WriteableBitmap? canvas;
    private byte[] plain = [];
    private Backdrop? behind;
    private Rect part;
    private double scale = 1;
    private int wide, tall;
    private bool dirty, stale;
    private Point4D plate, blob = new(-900, -900, 1, 0), tint, look;
    private Point light = new(0.45, 0.89);

    public Glass(double radius, double bend, double shadow, double edge) => look = new Point4D(radius, bend, shadow, edge);

    public Point4D Plate { get => plate; set => Set(ref plate, value); }
    public Point4D Blob { get => blob; set => Set(ref blob, value); }
    public Point4D Look { get => look; set => Set(ref look, value); }
    public Point Light { get => light; set => Set(ref light, value); }

    public Point4D Tint
    {
        get => tint;
        set
        {
            stale = true;
            Set(ref tint, value);
        }
    }

    public void Resize(double w, double h, double pixels)
    {
        Face.Width = w;
        Face.Height = h;
        scale = pixels;
        wide = (int)Math.Ceiling(w * pixels);
        tall = (int)Math.Ceiling(h * pixels);
        stale = true;
        Mark();
    }

    public void Behind(Backdrop b, Rect area)
    {
        behind = b;
        part = area;
        stale = true;
        Mark();
    }

    private void Set<T>(ref T slot, T value)
    {
        if (Equals(slot, value)) return;
        slot = value;
        Mark();
    }

    private void Mark()
    {
        if (dirty) return;
        dirty = true;
        Face.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, Draw);
    }

    public unsafe void Draw()
    {
        if (!dirty || behind == null || wide < 2 || tall < 2) return;
        dirty = false;
        if (stale) Spread(behind);
        stale = false;
        if (canvas == null || canvas.PixelWidth != wide || canvas.PixelHeight != tall)
        {
            canvas = new WriteableBitmap(wide, tall, 96, 96, PixelFormats.Pbgra32, null);
            Face.Source = canvas;
        }
        canvas.Lock();
        var start = canvas.BackBuffer;
        var stride = canvas.BackBufferStride;
        var shape = new Shape((float)plate.X, (float)plate.Y, (float)plate.Z, (float)plate.W, (float)look.X, (float)blob.X, (float)blob.Y, (float)blob.Z, (float)blob.W);
        Parallel.For(0, tall, y => Row((uint*)(start + y * stride), y, shape));
        canvas.AddDirtyRect(new Int32Rect(0, 0, wide, tall));
        canvas.Unlock();
    }

    private readonly record struct Shape(float X, float Y, float W, float H, float R, float Bx, float By, float Bh, float On)
    {
        private static float Box(float x, float y, float w, float h, float r)
        {
            float qx = Math.Abs(x) - w + r, qy = Math.Abs(y) - h + r;
            if (qx <= 0 || qy <= 0) return Math.Max(qx, qy) - r;
            return MathF.Sqrt(qx * qx + qy * qy) - r;
        }

        public float At(float x, float y)
        {
            var a = Box(x - X, y - Y, W, H, R);
            if (On <= 0) return a;
            var b = Box(x - Bx, y - By, Bh, Bh, Bh * 0.5f) + (1 - On) * 46;
            var h = Math.Clamp(0.5f + 0.5f * (b - a) / Merge, 0, 1);
            return b + (a - b) * h - Merge * h * (1 - h);
        }
    }

    private unsafe void Row(uint* row, int y, Shape shape)
    {
        float per = (float)(1 / scale), py = (y + 0.5f) * per;
        float bend = (float)(look.Y * scale), dark = (float)look.Z, edge = (float)look.W, lx = (float)light.X, ly = (float)light.Y;
        fixed (byte* source = plain)
        {
            for (var x = 0; x < wide; x++)
            {
                var px = (x + 0.5f) * per;
                var d = shape.At(px, py);
                if (d > 0.7f)
                {
                    if (d > Reach + 6)
                    {
                        row[x] = 0;
                        continue;
                    }
                    var gap = Math.Max(shape.At(px, py - 6), 0);
                    var shade = dark * MathF.Exp(-gap / 9) * Math.Clamp(1 - gap / Reach, 0, 1);
                    row[x] = (uint)(shade * 255) << 24;
                    continue;
                }
                var depth = Math.Max(-d, 0);
                if (depth >= edge && depth > 2.4f)
                {
                    row[x] = ((uint*)source)[y * wide + x];
                    continue;
                }
                float nx = shape.At(px + 1, py) - shape.At(px - 1, py), ny = shape.At(px, py + 1) - shape.At(px, py - 1);
                var length = Math.Max(MathF.Sqrt(nx * nx + ny * ny), 0.0001f);
                nx /= length;
                ny /= length;
                var t = Math.Clamp(1 - depth / edge, 0, 1);
                var pull = (1 - MathF.Sqrt(Math.Max(1 - t * t, 0))) * bend;
                var facing = nx * lx + ny * ly;
                var shine = Math.Abs(facing * facing * facing) * (facing < 0 ? 1 : 0.62f);
                var rim = Math.Clamp((2.4f - depth) / 1.9f, 0, 1);
                rim = rim * rim * (3 - 2 * rim);
                var add = (rim * (0.14f + 0.9f * shine) + t * t * t * 0.16f * (0.35f + shine)) * 255;
                var a = Math.Clamp((0.7f - d) / 1.4f, 0, 1);
                a = a * a * (3 - 2 * a);
                uint r = Lit(source, x, y, nx, ny, pull * 1.14f, 2, add, a), g = Lit(source, x, y, nx, ny, pull, 1, add, a), b = Lit(source, x, y, nx, ny, pull * 0.86f, 0, add, a);
                var alpha = a >= 1 ? 1 : a + dark * (1 - a);
                row[x] = (uint)(alpha * 255) << 24 | r << 16 | g << 8 | b;
            }
        }
    }

    private unsafe uint Lit(byte* source, int x, int y, float nx, float ny, float pull, int channel, float add, float a)
    {
        int sx = Math.Clamp((int)(x - nx * pull), 0, wide - 1), sy = Math.Clamp((int)(y - ny * pull), 0, tall - 1);
        return (uint)(Math.Min(255, source[(sy * wide + sx) * 4 + channel] + add) * a);
    }

    private void Spread(Backdrop from)
    {
        if (plain.Length != wide * tall * 4) plain = new byte[wide * tall * 4];
        float tr = (float)tint.X * 255, tg = (float)tint.Y * 255, tb = (float)tint.Z * 255, ta = (float)tint.W;
        Parallel.For(0, tall, y =>
        {
            var fy = Math.Clamp((float)((part.Y + (y + 0.5) / tall * part.Height) * from.Height) - 0.5f, 0, from.Height - 1.001f);
            var y0 = Math.Max(0, Math.Min((int)fy, from.Height - 2));
            var my = fy - y0;
            for (var x = 0; x < wide; x++)
            {
                var fx = Math.Clamp((float)((part.X + (x + 0.5) / wide * part.Width) * from.Width) - 0.5f, 0, from.Width - 1.001f);
                var x0 = Math.Max(0, Math.Min((int)fx, from.Width - 2));
                var mx = fx - x0;
                int p = (y0 * from.Width + x0) * 4, q = p + from.Width * 4;
                float Mix(int c) => (from.Pixels[p + c] * (1 - mx) + from.Pixels[p + 4 + c] * mx) * (1 - my) + (from.Pixels[q + c] * (1 - mx) + from.Pixels[q + 4 + c] * mx) * my;
                float b = Mix(0), g = Mix(1), r = Mix(2), grey = r * 0.299f + g * 0.587f + b * 0.114f;
                var i = (y * wide + x) * 4;
                plain[i] = Tone(b, grey, tb, ta);
                plain[i + 1] = Tone(g, grey, tg, ta);
                plain[i + 2] = Tone(r, grey, tr, ta);
                plain[i + 3] = 255;
            }
        });
    }

    private static byte Tone(float c, float grey, float to, float amount)
    {
        c = Math.Clamp(grey + (c - grey) * 1.35f, 0, 255);
        return (byte)(c + (to - c) * amount);
    }
}
