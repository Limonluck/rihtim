using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace Rihtim;

public sealed record Links(bool? Wifi, bool? Bluetooth, string Network, List<string> Devices);

public static class Network
{
    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface ILink
    {
        [return: MarshalAs(UnmanagedType.IDispatch)] object GetNetwork();
        bool Online { get; }
        bool Joined { get; }
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }

    public static Task<Links> Read() => Task.Run(() =>
    {
        bool? wifi = null, tooth = null;
        var devices = new List<string>();
        foreach (var line in Ask().Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = line.IndexOf('|');
            if (at < 0) continue;
            var value = line[(at + 1)..].Trim();
            switch (line[..at])
            {
                case "WiFi": wifi = value == "On"; break;
                case "Bluetooth": tooth = value == "On"; break;
                case "Cihaz" when value.Length > 0 && !devices.Contains(value): devices.Add(value); break;
            }
        }
        return new Links(wifi, tooth, wifi == true ? Connected() : "", devices);
    });

    public static Task Switch(string radio, bool on) => Task.Run(() => Ask(radio, on ? "On" : "Off"));

    private static string Ask(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Baglanti.exe")) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) start.ArgumentList.Add(a);
        try
        {
            using var run = Process.Start(start)!;
            var answer = run.StandardOutput.ReadToEnd();
            run.WaitForExit(8000);
            return answer;
        }
        catch (System.ComponentModel.Win32Exception) { return ""; }
    }

    private static string Connected()
    {
        try
        {
            var air = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up).Select(n => Guid.Parse(n.Id)).ToHashSet();
            dynamic manager = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))!)!;
            foreach (ILink link in (System.Collections.IEnumerable)manager.GetNetworkConnections())
                if (air.Contains(link.GetAdapterId())) return (string)((dynamic)link.GetNetwork()).GetName();
        }
        catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or FormatException or ArgumentException or InvalidCastException or NetworkInformationException) { }
        return "";
    }
}
