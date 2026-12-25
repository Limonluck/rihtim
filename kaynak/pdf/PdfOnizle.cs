using System;
using System.IO;
using System.Threading;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;

internal static class PdfOnizle
{
    private static int Main(string[] args)
    {
        try
        {
            var document = Wait(PdfDocument.LoadFromFileAsync(Wait(StorageFile.GetFileFromPathAsync(args[0]))));
            if (document.PageCount == 0) return 2;
            var page = document.GetPage(0);
            var memory = new InMemoryRandomAccessStream();
            var options = new PdfPageRenderOptions();
            if (page.Size.Width > page.Size.Height) options.DestinationWidth = 640; else options.DestinationHeight = 640;
            var render = page.RenderToStreamAsync(memory, options);
            while (render.Status == AsyncStatus.Started) Thread.Sleep(4);
            render.GetResults();
            var bytes = new byte[memory.Size];
            var reader = new DataReader(memory.GetInputStreamAt(0));
            Wait(reader.LoadAsync((uint)memory.Size));
            reader.ReadBytes(bytes);
            File.WriteAllBytes(args[1], bytes);
            return 0;
        }
        catch (Exception) { return 1; }
    }

    private static T Wait<T>(IAsyncOperation<T> work)
    {
        while (work.Status == AsyncStatus.Started) Thread.Sleep(4);
        return work.GetResults();
    }
}
