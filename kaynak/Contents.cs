using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

namespace Rihtim;

public sealed class Contents
{
    [StructLayout(LayoutKind.Sequential)] private struct Chunk { public uint Id; public int Break; public uint Flags, Locale; public Guid Set; public uint Kind; public IntPtr Property; public uint Source, Start, Length; }

    [ComImport, Guid("89BCB740-6119-101A-BCB7-00DD010655AF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFilter
    {
        [PreserveSig] int Init(uint flags, uint count, IntPtr attributes, out uint result);
        [PreserveSig] int GetChunk(out Chunk chunk);
        [PreserveSig] int GetText(ref uint size, [Out, MarshalAs(UnmanagedType.LPArray)] char[] buffer);
    }

    [DllImport("query.dll", CharSet = CharSet.Unicode)] private static extern int LoadIFilter(string path, IntPtr outer, [MarshalAs(UnmanagedType.IUnknown)] out object filter);

    private sealed record Page(string Path, DateTime Changed, byte[] Text, int Weight);

    private const int Longest = 60_000, Room = 48 << 20;
    private static readonly HashSet<string> Plain = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv" };
    private static readonly Dictionary<string, string> Office = new(StringComparer.OrdinalIgnoreCase) { [".docx"] = "word/document", [".xlsx"] = "xl/sharedStrings", [".xlsm"] = "xl/sharedStrings", [".pptx"] = "ppt/slides/slide" };

    private volatile Page[] pages = [];

    static Contents() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static bool Reads(string name) => Path.GetExtension(name) is var e && (Plain.Contains(e) || Office.ContainsKey(e) || e.Equals(".pdf", StringComparison.OrdinalIgnoreCase));

    public void Build(IEnumerable<(string Path, DateTime Changed, int Weight)> files)
    {
        var known = pages.ToDictionary(p => p.Path, StringComparer.OrdinalIgnoreCase);
        var next = new List<Page>();
        var used = 0L;
        foreach (var (path, changed, weight) in files.OrderByDescending(f => f.Weight / 20).ThenByDescending(f => f.Changed))
        {
            if (!known.TryGetValue(path, out var page) || page.Changed != changed)
            {
                var text = Index.Plain(Read(path));
                page = new Page(path, changed, Encoding.Latin1.GetBytes(text), weight);
            }
            used += page.Text.Length;
            next.Add(page);
            if (used > Room) break;
            if (pages.Length < next.Count && next.Count % 500 == 0) pages = [.. next];
        }
        pages = [.. next];
    }

    public List<Node> Search(string text, int take)
    {
        var words = Index.Plain(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 1).Select(Encoding.Latin1.GetBytes).ToArray();
        if (words.Length == 0 || words.Sum(w => w.Length) < 3) return [];
        var now = DateTime.Now;
        return [.. pages.AsParallel().Where(p => words.All(w => p.Text.AsSpan().IndexOf(w) >= 0))
            .OrderByDescending(p => p.Weight + Math.Max(0, 40 - (now - p.Changed).TotalDays / 3) + Math.Min(20, Times(p.Text, words[0]) * 4)).Take(take).AsEnumerable()
            .Where(p => File.Exists(p.Path)).Select(p => new Node(Path.GetFileName(p.Path), p.Path, false, p.Changed, new FileInfo(p.Path).Length, Quote(p, words[0])))];
    }

    private static int Times(ReadOnlySpan<byte> text, ReadOnlySpan<byte> word)
    {
        var n = 0;
        for (var at = text.IndexOf(word); at >= 0 && n < 6; at = text.IndexOf(word))
        {
            n++;
            text = text[(at + word.Length)..];
        }
        return n;
    }

    private static string Quote(Page p, byte[] word)
    {
        var text = Read(p.Path);
        var at = p.Text.AsSpan().IndexOf(word);
        if (at < 0 || at >= text.Length) return "İçinde geçiyor";
        var from = text.LastIndexOfAny(['\r', '\n'], at) + 1;
        var to = text.IndexOfAny(['\r', '\n'], at);
        if (to < 0) to = text.Length;
        var cut = at - from > 60;
        if (cut) from = at - 32;
        var line = string.Join(' ', text[from..Math.Min(to, from + 160)].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return cut ? "…" + line : line;
    }

    private static string Read(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var ext = info.Extension;
            if (info.Length > 12 << 20 || info.Length == 0) return "";
            var text = Plain.Contains(ext) ? Words(path) : Office.TryGetValue(ext, out var part) ? Zipped(path, part) : Filtered(path);
            text = Index.Whole(text.Replace('\uFFFD', ' '));
            return text.Length > Longest ? text[..Longest] : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or XmlException or COMException or InvalidCastException or ArgumentException) { return ""; }
    }

    private static string Words(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bytes = new byte[Math.Min(stream.Length, Longest * 2)];
        bytes = bytes[..stream.ReadAtLeast(bytes, bytes.Length, false)];
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes);
        var text = Encoding.UTF8.GetString(bytes);
        return text.AsSpan(0, Math.Max(0, text.Length - 3)).Contains('\uFFFD') ? Encoding.GetEncoding(1254).GetString(bytes) : text;
    }

    private static string Zipped(string path, string part)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var text = new StringBuilder();
        foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith(part) && e.FullName.EndsWith(".xml")))
        {
            using var content = entry.Open();
            using var xml = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            while (xml.Read() && text.Length < Longest)
            {
                if (xml.NodeType == XmlNodeType.Text) text.Append(xml.Value);
                else if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName is "p" or "si") text.Append(' ');
            }
        }
        return text.ToString();
    }

    private static string Filtered(string path)
    {
        if (LoadIFilter(path, IntPtr.Zero, out var loaded) != 0) return "";
        try
        {
            var filter = (IFilter)loaded;
            if (filter.Init(0x1F, 0, IntPtr.Zero, out _) != 0) return "";
            var text = new StringBuilder();
            var buffer = new char[4096];
            while (text.Length < Longest && filter.GetChunk(out var chunk) >= 0)
            {
                if ((chunk.Flags & 1) == 0) continue;
                while (true)
                {
                    var size = (uint)buffer.Length;
                    var result = filter.GetText(ref size, buffer);
                    if (result < 0) break;
                    text.Append(buffer, 0, (int)Math.Min(size, (uint)buffer.Length));
                    if (result != 0) break;
                }
                text.Append(' ');
            }
            return text.ToString();
        }
        finally { Marshal.ReleaseComObject(loaded); }
    }
}
