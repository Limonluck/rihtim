using System;
using System.Text;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;

internal static class Baglanti
{
    private static int Main(string[] args)
    {
        try
        {
            Wait(Radio.RequestAccessAsync());
            var answer = new StringBuilder();
            foreach (var radio in Wait(Radio.GetRadiosAsync()))
            {
                if (args.Length == 2 && radio.Kind.ToString() == args[0])
                {
                    if (Wait(radio.SetStateAsync(args[1] == "On" ? RadioState.On : RadioState.Off)) != RadioAccessStatus.Allowed) return 3;
                }
                answer.Append(radio.Kind).Append('|').Append(radio.State).Append('\n');
            }
            if (args.Length == 0)
            {
                Devices(answer, BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
                Devices(answer, BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
            }
            var bytes = new UTF8Encoding(false).GetBytes(answer.ToString());
            using (var output = Console.OpenStandardOutput()) output.Write(bytes, 0, bytes.Length);
            return 0;
        }
        catch (Exception) { return 1; }
    }

    private static void Devices(StringBuilder answer, string selector)
    {
        foreach (var device in Wait(DeviceInformation.FindAllAsync(selector))) answer.Append("Cihaz|").Append(device.Name).Append('\n');
    }

    private static T Wait<T>(IAsyncOperation<T> work)
    {
        while (work.Status == AsyncStatus.Started) Thread.Sleep(4);
        return work.GetResults();
    }
}
