using System.IO;

namespace Rihtim;

public sealed class Index
{
    private sealed record Item(string Name, string Home, bool Folder, DateTime Changed, string Plain, string Around, int Weight)
    {
        public string Path => System.IO.Path.Combine(Home, Name);
    }

    private const int Limit = 250_000;
    private static readonly HashSet<string> Deep = new(StringComparer.OrdinalIgnoreCase) { "dist", "build", "storage", "cache", "Cache", "bin", "obj", "Lib", "site-packages", "edge-policies" };
    private static readonly HashSet<string> Personal = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".xlsx", ".xls", ".docx", ".doc", ".pptx", ".csv", ".jpg", ".jpeg", ".png", ".webp", ".mp4", ".mov", ".mp3", ".zip", ".rar", ".apk", ".aab", ".stl", ".3mf", ".txt", ".exe" };
    private static readonly HashSet<string> Useful = new(Personal, StringComparer.OrdinalIgnoreCase) { ".lnk", ".url", ".appref-ms", ".md", ".html", ".bat", ".ps1", ".psd", ".ai", ".svg", ".ico", ".m4a", ".wav", ".avi", ".mkv", ".webm", ".7z", ".ipa", ".sql", ".rtf", ".xml", ".jks", ".heic", ".gif", ".pptm", ".xlsm" };

    public readonly Contents Contents = new();
    private volatile Item[] items = [];
    private DateTime built = DateTime.MinValue;
    private int busy;

    public int Count => items.Length;

    public void Refresh(bool force = false)
    {
        if (!force && DateTime.Now - built < TimeSpan.FromMinutes(5)) return;
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        var t = new Thread(() => { try { Build(); } finally { busy = 0; } }) { IsBackground = true, Priority = ThreadPriority.Lowest };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    private void Build()
    {
        var found = new List<Item>(items.Length > 0 ? items.Length : 65536);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(string Path, int Depth, string Around, int Weight)>();
        foreach (var root in new[] { Settings.Desktop, Settings.Downloads, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }) queue.Enqueue((root, 0, "", 0));
        foreach (var menu in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu }) queue.Enqueue((Environment.GetFolderPath(menu), 0, "uygulama", 30));

        while (queue.Count > 0 && found.Count < Limit)
        {
            var (path, depth, around, weight) = queue.Dequeue();
            if (!seen.Add(Real(path))) continue;
            try
            {
                foreach (var f in Files.Children(path))
                {
                    var folder = (f.Attributes & FileAttributes.Directory) != 0;
                    if (!folder && !Useful.Contains(Path.GetExtension(f.Name))) continue;
                    var plain = Plain(f.Name);
                    var own = weight - depth * 4 + (folder ? 8 : 0) - (depth == 0 && f.Name == "Arşiv" ? 40 : 0);
                    found.Add(new Item(f.Name, path, folder, f.LastWriteTime, plain == f.Name ? f.Name : plain, around, own));
                    if (folder && depth < 12 && !Deep.Contains(f.Name)) queue.Enqueue((f.FullName, depth + 1, around + " " + plain, weight - (depth == 0 && f.Name == "Arşiv" ? 40 : 0)));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (items.Length == 0 && depth == 3) items = [.. found];
        }
        items = [.. found];
        built = DateTime.Now;
        Contents.Build(items.Where(i => !i.Folder && Contents.Reads(i.Name)).Select(i => (i.Path, i.Changed, i.Weight)));
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
    }

    public List<Node> Search(string text, int take)
    {
        var words = Plain(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        var now = DateTime.Now;
        return [.. items.AsParallel().Select(i => (Item: i, Score: Score(i, words, now))).Where(x => x.Score > 0).OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.Changed).Take(take).Select(x => ToNode(x.Item))];
    }

    public List<Node> Everything(string text)
    {
        var named = Search(text, 9);
        var inside = Contents.Search(text, 12).Where(c => named.All(n => n.Path != c.Path)).ToList();
        var keep = Math.Max(5, 9 - inside.Count);
        return [.. named.Take(keep), .. inside.Take(9 - Math.Min(keep, named.Count))];
    }

    public List<Node> Newest(int take)
    {
        var since = DateTime.Now.AddDays(-14);
        return [.. items.AsParallel().Where(i => !i.Folder && i.Changed > since && i.Weight > -26 && Personal.Contains(Path.GetExtension(i.Name)) && !i.Plain.EndsWith(".log.txt")).OrderByDescending(i => i.Changed).Take(take * 3).AsEnumerable().Where(i => File.Exists(i.Path)).Take(take).Select(ToNode)];
    }

    private static double Score(Item i, string[] words, DateTime now)
    {
        double score = 200 + i.Weight;
        var direct = 0;
        foreach (var w in words)
        {
            var at = i.Plain.IndexOf(w, StringComparison.Ordinal);
            if (at == 0) score += 60;
            else if (at > 0) score += char.IsLetterOrDigit(i.Plain[at - 1]) ? 15 : 40;
            else if (i.Around.Contains(w, StringComparison.Ordinal)) { score -= 10; continue; }
            else return 0;
            direct++;
        }
        if (direct == 0) return 0;
        var days = (now - i.Changed).TotalDays;
        score += days < 2 ? 30 : days < 14 ? 18 : days < 60 ? 6 : 0;
        return score - Math.Min(30, i.Plain.Length / 4.0);
    }

    private static Node ToNode(Item i) => new(i.Name, i.Path, i.Folder, i.Changed, i.Folder || !File.Exists(i.Path) ? 0 : new FileInfo(i.Path).Length);

    private static string Real(string path)
    {
        try { return Directory.ResolveLinkTarget(path, true)?.FullName ?? path; }
        catch (IOException) { return path; }
    }

    public static string Whole(string s) => s.Normalize(System.Text.NormalizationForm.FormC).Replace("\u0307", "");

    public static string Plain(string s) => Whole(s) is var whole ? string.Create(whole.Length, whole, (to, from) =>
    {
        for (var i = 0; i < from.Length; i++)
            to[i] = from[i] switch { 'İ' or 'I' or 'ı' or 'Î' or 'î' => 'i', 'Ş' or 'ş' => 's', 'Ğ' or 'ğ' => 'g', 'Ü' or 'ü' or 'Û' or 'û' => 'u', 'Ö' or 'ö' => 'o', 'Ç' or 'ç' => 'c', 'Â' or 'â' => 'a', '_' or '-' => ' ', _ => char.ToLowerInvariant(from[i]) };
    }) : "";
}
