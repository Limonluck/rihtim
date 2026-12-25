using System.Runtime.InteropServices;

namespace Rihtim;

public sealed record Charge(int Percent, bool Plugged, bool Filling, int Seconds)
{
    public string Glyph => ((char)((Plugged ? 0xEBAB : 0xEBA0) + Math.Clamp((Percent + 5) / 10, 0, 10))).ToString();

    public string Story => Filling ? "Şarj oluyor" : Plugged ? "Fişe takılı" : Seconds > 0 ? $"Yaklaşık {Seconds / 3600} saat {Seconds % 3600 / 60} dakika gider" : "Pilden çalışıyor";
}

public static class Battery
{
    [StructLayout(LayoutKind.Sequential)] private struct Status { public byte Line, Flag, Percent, Saver; public int Left, Full; }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out Status status);

    public static Charge? Read() => GetSystemPowerStatus(out var s) && s.Percent <= 100 && (s.Flag & 128) == 0 ? new Charge(s.Percent, s.Line == 1, (s.Flag & 8) != 0, s.Left) : null;
}
