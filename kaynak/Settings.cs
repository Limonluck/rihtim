using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Rihtim;

public enum Kind { Folder, File, App, Site, Search, Recent, Sites, Gap, Windows, Control, Battery, Clock }

public sealed class Entry
{
    public Kind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Glyph { get; set; } = "";
    public string Color { get; set; } = "";
    public string Label { get; set; } = "";
    public string Icon { get; set; } = "";
    public bool Opens => Kind is Kind.Folder or Kind.Recent or Kind.Sites or Kind.Windows || Boards.Has(Kind);
}

public sealed class Settings
{
    public List<Entry> Items { get; set; } = [];
    public List<Entry> Sites { get; set; } = [];
    public int Version { get; set; }
    public double Size { get; set; } = 38;
    public bool Names { get; set; } = true;
    public bool Fixed { get; set; } = true;
    public bool HideTaskbar { get; set; }
    public bool TaskbarSlid { get; set; }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    private static readonly string File = System.IO.Path.Combine(AppContext.BaseDirectory, "ayarlar.json");

    public static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string Downloads => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public static Settings Load()
    {
        try
        {
            if (System.IO.File.Exists(File) && JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File), Json) is { Items.Count: > 0 } saved) return saved.Grow();
        }
        catch (JsonException) { System.IO.File.Copy(File, File + ".bozuk", true); }
        return Default().Grow();
    }

    private Settings Grow()
    {
        if (Version >= 3) return this;
        if (Version < 2) Items.AddRange(
        [
            new() { Kind = Kind.Gap },
            new() { Kind = Kind.Windows, Name = "Açık pencereler", Glyph = "\uE7C4", Color = "#2B8A9E" },
            new() { Kind = Kind.Control, Name = "Ses, Wi‑Fi, Bluetooth", Glyph = "\uE9E9", Color = "#5563C9" },
            new() { Kind = Kind.Battery, Name = "Pil", Color = "#2C8F5B" },
            new() { Kind = Kind.Clock, Name = "Saat", Color = "#20242E" },
        ]);
        Version = 3;
        var brief = new Dictionary<string, string>
        {
            ["Son dosyalar"] = "Son açılan", ["Microsoft Edge"] = "Edge", ["Ekran görüntüsü al"] = "Ekran al",
            ["Hesap makinesi"] = "Hesap", ["Açık pencereler"] = "Pencereler", ["Ses, Wi‑Fi, Bluetooth"] = "Ses, Wi‑Fi",
        };
        foreach (var e in Items) if (brief.TryGetValue(e.Name, out var label)) e.Label = label;
        Save();
        return this;
    }

    public void Save()
    {
        System.IO.File.WriteAllText(File + ".yeni", JsonSerializer.Serialize(this, Json));
        System.IO.File.Move(File + ".yeni", File, true);
    }

    private static Settings Default()
    {
        Entry Folder(string name, string glyph, string color, string path) => new() { Kind = Kind.Folder, Name = name, Glyph = glyph, Color = color, Path = path };
        string Special(Environment.SpecialFolder which) => Environment.GetFolderPath(which);
        Entry App(string name, string id) => new() { Kind = Kind.App, Name = name, Path = "shell:AppsFolder\\" + id };
        Entry Site(string name, string url) => new() { Kind = Kind.Site, Name = name, Path = url };

        return new Settings
        {
            Items =
            [
                new() { Kind = Kind.Search, Name = "Ara", Glyph = "\uE721", Color = "#5B6B8C" },
                new() { Kind = Kind.Recent, Name = "Son dosyalar", Glyph = "\uE81C", Color = "#7C5CFC" },
                new() { Kind = Kind.Gap },
                Folder("Masaüstü", "\uE8FC", "#2F7DF6", Desktop),
                Folder("Belgeler", "\uE8A5", "#F08A24", Special(Environment.SpecialFolder.MyDocuments)),
                Folder("Resimler", "\uE91B", "#E6447D", Special(Environment.SpecialFolder.MyPictures)),
                Folder("Videolar", "\uE714", "#1FA971", Special(Environment.SpecialFolder.MyVideos)),
                Folder("İndirilenler", "\uE896", "#0EA5B7", Downloads),
                new() { Kind = Kind.Sites, Name = "Siteler", Glyph = "\uE774", Color = "#3B4BD8" },
                new() { Kind = Kind.Gap },
                App("Dosya Gezgini", "Microsoft.Windows.Explorer"),
                App("Microsoft Edge", "MSEdge"),
                App("Ekran görüntüsü al", "Microsoft.ScreenSketch_8wekyb3d8bbwe!App"),
                App("Hesap makinesi", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            ],
            Sites = [Site("Google", "https://www.google.com"), Site("YouTube", "https://www.youtube.com"), Site("Vikipedi", "https://tr.wikipedia.org")],
        };
    }
}
