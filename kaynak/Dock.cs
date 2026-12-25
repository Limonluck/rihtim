using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Rihtim;

public sealed class Dock : Window
{
    private const double GapWidth = 14, Smallest = 24, Largest = 64, Foot = 10, Side = 60;

    private double Base = 50, Peak = 80, Space = 10;

    private double Pad => Math.Round(Base * 0.22);
    private double Caption => Settings.Names ? 15 : 0;
    private double Tall => Math.Ceiling(Foot + Caption + Pad * 2 + Peak + 46);
    private double Rise => Foot + Pad + Caption;
    private double PlateHeight => Base + Pad * 2 + Caption;
    private double Reach => Base * 3;

    private sealed class Slot
    {
        public required Entry Entry;
        public required FrameworkElement Face;
        public readonly ScaleTransform Zoom = new(1, 1);
        public readonly TranslateTransform Move = new();
        public double Scale = 1, X;
        public DateTime Jump = DateTime.MinValue;
        public required double Width;
        public TextBlock? Name;
        public readonly TranslateTransform Place = new();
    }

    private readonly Canvas stage = new();
    private readonly Glass glass = new(28, 52, 0.2, 24);
    private readonly TextBlock bubbleText = Ui.Label("", 13, weight: FontWeights.SemiBold);
    private readonly Border bubble;
    private readonly TranslateTransform slide = new(0, 0);
    private readonly List<Slot> slots = [];
    private Display display = Native.DisplayAt(new Px(0, 0));
    private double natural, plateLeft, plateWidth, swell, swellX;
    private Slot? hovered;
    private Brush ink = Brushes.White;
    private bool menuOpen, looking, within, stale;
    private TimeSpan beat;
    private int calm;
    private bool awake;

    public event Action<Entry, double>? Pointed;
    public event Action<Entry>? Clicked;
    public event Action? BarAsked;
    public event Action? Changed;

    public bool Shown { get; private set; }
    public bool Busy => menuOpen;
    public Display Display => display;
    public required Settings Settings { get; init; }
    public required Px Home { get; init; }

    private double Room => natural + (Peak - Base) * 4 + Side * 2;
    private int Origin => display.Work.Left + (display.Work.Width - (int)(Room * display.Scale)) / 2;
    public int Footprint(Display d) => (int)((PlateHeight + Foot + 6) * d.Scale);
    public double TopEdge => display.Work.Bottom - (PlateHeight + Foot + Peak - Base + 4) * display.Scale;

    public Dock()
    {
        Title = "Rıhtım";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        AllowDrop = true;
        bubble = Ui.Card(bubbleText, 10);
        bubble.Padding = new Thickness(12, 6, 12, 7);
        bubble.Opacity = 0;
        bubble.IsHitTestVisible = false;
        stage.RenderTransform = slide;
        Content = stage;
        MouseLeftButtonUp += (_, _) => { if (SlotAt() is { } s) Launch(s); };
        MouseRightButtonUp += (_, _) => Menu(SlotAt());
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || Address(e.Data) != null ? DragDropEffects.Link | DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) =>
        {
            var at = IndexAtCursor();
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) Pin(paths, at);
            else if (Address(e.Data) is { } site) Add(site, at);
        };
        MouseWheel += (_, e) => { if (Native.ControlDown) Grow(e.Delta > 0 ? 2 : -2); else if (SlotAt()?.Entry.Kind == Kind.Control) Sound.Nudge(e.Delta > 0 ? 0.04 : -0.04); };
        SourceInitialized += (_, _) => Native.Quiet(this);
    }

    public void Fill()
    {
        slots.Clear();
        hovered = null;
        stage.Children.Clear();
        stage.Children.Add(glass.Face);
        Fit();
        foreach (var e in Settings.Items)
        {
            var gap = e.Kind == Kind.Gap;
            var s = new Slot { Entry = e, Width = gap ? GapWidth : Base, Face = gap ? new Border { Width = 1.5, Height = Base * 0.68, Background = Ui.Paint("#7096A0B4") } : Ui.Tile(e, Base) };
            if (!gap)
            {
                s.Face.CacheMode = new BitmapCache(2) { SnapsToDevicePixels = false };
                s.Face.RenderTransformOrigin = new Point(0.5, 1);
                s.Face.RenderTransform = new TransformGroup { Children = { s.Zoom, s.Move } };
            }
            stage.Children.Add(s.Face);
            if (!gap && Settings.Names) stage.Children.Add(Sign(s));
            slots.Add(s);
        }
        stage.Children.Add(bubble);
        natural = slots.Sum(s => s.Width) + Space * (slots.Count - 1);
        Step(true);
    }

    private double Between(double size) => Settings.Names ? Math.Max(size * 1.2, Math.Min(57, size * 1.5)) - size : size / 5;

    private void Fit()
    {
        var d = Native.DisplayAt(Home);
        var gaps = Settings.Items.Count(i => i.Kind == Kind.Gap);
        double Need(double size) => (Settings.Items.Count - gaps) * size + gaps * GapWidth + (Settings.Items.Count - 1) * Between(size) + 24 + size * 1.7;
        Base = Math.Clamp(Settings.Size, Smallest, Largest);
        while (Base > Smallest && Need(Base) > d.Full.Width / d.Scale) Base--;
        Peak = Base * 1.6;
        Space = Between(Base);
        var part = Math.Min(1, Base / 50);
        glass.Look = new Point4D(Math.Min(PlateHeight * 0.39, 26), 52 * part, 0.2, 24 * part);
    }

    private void Dye(TextBlock sign)
    {
        sign.Foreground = ink;
        sign.Effect = ink == Brushes.White ? new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0.5, Opacity = 0.75, Color = Colors.Black } : null;
    }

    private Grid Sign(Slot s)
    {
        var sign = Ui.Label(s.Entry.Label.Length > 0 ? s.Entry.Label : s.Entry.Name, 9.4, ink, FontWeights.SemiBold);
        sign.Width = Base + Space;
        sign.TextAlignment = TextAlignment.Center;
        sign.Padding = new Thickness(1, 0, 1, 0);
        Dye(sign);
        s.Name = sign;
        var plaque = new Grid { IsHitTestVisible = false, CacheMode = new BitmapCache(2), RenderTransform = s.Place, Children = { sign } };
        Canvas.SetTop(plaque, Tall - Foot - Pad - Caption + 4);
        return plaque;
    }

    public void ShowOn(Display d)
    {
        if (Shown && d == display) return;
        if (!IsVisible || d != display || glass.Face.Width != Room) See(d);
        display = d;
        Width = Room;
        Height = Tall;
        Shown = true;
        Step(true);
        Show();
        Native.Place(this, Whole(d));
        Wake();
        Ui.Animate(slide, TranslateTransform.YProperty, 0, 220, null, PlateHeight + Foot + 20);
    }

    public async void Refresh()
    {
        stale = looking || within;
        if (stale) return;
        looking = true;
        var d = display;
        var behind = await Backdrop.Later(Whole(d), 6, this, 1 - (PlateHeight + Foot) / Tall);
        looking = false;
        if (behind != null && Shown && d == display) Wear(behind);
    }

    private Area Whole(Display d)
    {
        var w = (int)(Room * d.Scale);
        var left = d.Work.Left + (d.Work.Width - w) / 2;
        return new Area(left, d.Work.Bottom - (int)(Tall * d.Scale), left + w, d.Work.Bottom);
    }

    private void See(Display d)
    {
        glass.Resize(Room, Tall, d.Scale);
        if (Backdrop.Take(Whole(d), 6, this, 1 - (PlateHeight + Foot) / Tall) is { } behind) Wear(behind);
    }

    private void Wear(Backdrop behind)
    {
        glass.Behind(behind, new Rect(0, 0, 1, 1));
        glass.Tint = behind.Light > 0.5 ? new Point4D(0.9, 0.92, 0.97, 0.62) : new Point4D(0.12, 0.145, 0.2, 0.64);
        ink = behind.Light > 0.5 ? Ui.Paint("#1C2330") : Brushes.White;
        foreach (var s in slots) if (s.Name != null) Dye(s.Name);
    }

    public void Slip()
    {
        if (!Shown) return;
        Shown = false;
        hovered = null;
        bubble.BeginAnimation(OpacityProperty, null);
        Ui.Animate(slide, TranslateTransform.YProperty, PlateHeight + Foot + 20, 180, () =>
        {
            if (Shown) return;
            Sleep();
            Hide();
        });
    }

    public Area Resting(Display d)
    {
        var w = (int)((natural + 24) * d.Scale);
        var left = d.Work.Left + (d.Work.Width - w) / 2;
        return new Area(left, d.Work.Bottom - (int)((PlateHeight + Foot) * d.Scale), left + w, d.Work.Bottom);
    }

    public bool Holds(Px p)
    {
        if (!Shown) return false;
        var s = display.Scale;
        var rise = PlateHeight + Foot + (within ? Peak - Base + 14 : 0);
        return new Area(Origin + (int)((plateLeft - 6) * s), display.Work.Bottom - (int)(rise * s), Origin + (int)((plateLeft + plateWidth + 6) * s), display.Full.Bottom).Has(p);
    }

    public void Pin(IEnumerable<string> paths, int at)
    {
        foreach (var path in paths)
        {
            if (Settings.Items.Any(i => i.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;
            var folder = Directory.Exists(path);
            var name = folder ? new DirectoryInfo(path).Name : Path.GetFileNameWithoutExtension(path);
            Settings.Items.Insert(Math.Min(at, Settings.Items.Count), new Entry { Kind = folder ? Kind.Folder : Kind.File, Name = name, Path = path });
        }
        Rebuild();
    }

    private static Entry? Address(IDataObject data)
    {
        if (data.GetDataPresent(DataFormats.FileDrop)) return null;
        return data.GetData(DataFormats.UnicodeText) is string text && text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? SiteForm.From(text.Split('\r', '\n')[0]) : null;
    }

    private void Add(Entry e, int at)
    {
        Settings.Items.Insert(Math.Min(at, Settings.Items.Count), e);
        Rebuild();
    }

    private void AddSite()
    {
        var form = new SiteForm();
        form.ShowDialog();
        if (form.Result != null) Add(form.Result, After(Kind.App));
    }

    private void Rename(Entry e)
    {
        var form = new SiteForm(e.Label.Length > 0 ? e.Label : e.Name);
        form.ShowDialog();
        if (form.Label.Length == 0) return;
        e.Label = form.Label;
        Rebuild();
    }

    private void AddFolder()
    {
        var ask = new Microsoft.Win32.OpenFolderDialog { Title = "Rıhtıma eklenecek klasörü seçin", InitialDirectory = Settings.Desktop };
        if (ask.ShowDialog() == true) Pin([ask.FolderName], After(Kind.Folder));
    }

    private void AddProgram()
    {
        var ask = new Microsoft.Win32.OpenFileDialog { Title = "Rıhtıma eklenecek programı ya da dosyayı seçin", InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"), DereferenceLinks = false, Filter = "Bütün dosyalar|*.*" };
        if (ask.ShowDialog() == true) Pin([ask.FileName], After(Kind.App));
    }

    private int After(Kind kind)
    {
        var at = Settings.Items.FindLastIndex(i => i.Kind == kind);
        return at < 0 ? Settings.Items.Count : at + 1;
    }

    private void Repaint(Entry e)
    {
        var ask = new Microsoft.Win32.OpenFileDialog { Title = "Yeni simge için resim seçin", InitialDirectory = Settings.Downloads, Filter = "Resimler|*.png;*.jpg;*.jpeg;*.webp;*.ico;*.bmp" };
        if (ask.ShowDialog() != true) return;
        try { e.Icon = Pictures.Import(ask.FileName); }
        catch (Exception x) when (x is IOException or NotSupportedException or FormatException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show("Bu resim açılamadı. PNG ya da JPG deneyin.", "Rıhtım");
            return;
        }
        Rebuild();
    }

    private Point Mouse()
    {
        var p = Native.Cursor();
        return new Point((p.X - Origin) / display.Scale, (p.Y - (display.Work.Bottom - Tall * display.Scale)) / display.Scale);
    }

    public void Wake()
    {
        calm = 0;
        if (awake) return;
        awake = true;
        CompositionTarget.Rendering += Frame;
    }

    private void Sleep()
    {
        if (!awake) return;
        awake = false;
        CompositionTarget.Rendering -= Frame;
    }

    private void Frame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == beat) return;
        var past = Math.Clamp((now - beat).TotalMilliseconds, 1, 50);
        beat = now;
        Step(false, past);
    }

    private static double Ease(double past, double calm) => 1 - Math.Exp(-past / calm);

    private void Step(bool jump, double past = 16)
    {
        var m = Mouse();
        var inside = within = Shown && Holds(Native.Cursor());
        if (stale && !within && !looking) Refresh();
        var x = (Room - natural) / 2;
        var changed = jump;
        foreach (var s in slots)
        {
            var near = inside && !menuOpen ? Math.Max(0, 1 - Math.Abs(m.X - x - s.Width / 2) / Reach) : 0;
            var wanted = s.Entry.Kind == Kind.Gap ? 1 : 1 + (Peak / Base - 1) * (1 - Math.Cos(near * Math.PI)) / 2;
            var next = jump ? wanted : s.Scale + (wanted - s.Scale) * Ease(past, 58);
            if (Math.Abs(next - wanted) < 0.001) next = wanted;
            changed |= next != s.Scale || s.Jump != DateTime.MinValue;
            s.Scale = next;
            x += s.Width + Space;
        }
        var lift = inside && !menuOpen ? 1 : 0;
        var x0 = Math.Max(plateLeft + 40, Math.Min(m.X, plateLeft + plateWidth - 40));
        if (swell < 0.02 && lift == 1) swellX = x0;
        if (Math.Abs(lift - swell) > 0.002 || (lift == 1 && Math.Abs(x0 - swellX) > 0.1))
        {
            swell += (lift - swell) * Ease(past, 92);
            if (lift == 0 && swell < 0.004) swell = 0;
            if (lift == 1) swellX += (x0 - swellX) * Ease(past, 50);
            changed = true;
        }
        if (changed) Arrange();
        Notice(inside ? SlotAt() : null);
        calm = changed || within || stale || looking ? 0 : calm + 1;
        if (calm > 20) Sleep();
    }

    private void Arrange()
    {
        var total = slots.Sum(s => s.Width * s.Scale) + Space * (slots.Count - 1);
        var x = (Room - total) / 2;
        plateLeft = x - 12;
        plateWidth = total + 24;
        foreach (var s in slots)
        {
            var w = s.Width * s.Scale;
            s.X = x + w / 2;
            if (s.Entry.Kind == Kind.Gap)
            {
                Canvas.SetLeft(s.Face, s.X - 0.75);
                Canvas.SetTop(s.Face, Tall - Foot - PlateHeight / 2 - Base * 0.34);
            }
            else
            {
                Canvas.SetTop(s.Face, Tall - Rise - Base);
                s.Zoom.ScaleX = s.Zoom.ScaleY = s.Scale;
                s.Place.X = s.X - (Base + Space) / 2;
                s.Move.X = s.X - Base / 2;
                s.Move.Y = Bounce(s);
            }
            x += w + Space;
        }
        var half = Peak / 2 + Pad;
        glass.Plate = new Point4D(plateLeft + plateWidth / 2, Tall - Foot - PlateHeight / 2, plateWidth / 2, PlateHeight / 2);
        glass.Blob = new Point4D(swellX, Tall - Foot - Caption - half - 8, half, swell);
        var turn = Math.PI / 2 - (swell > 0.01 ? (swellX - Room / 2) / Room * 1.7 * swell : 0) - 0.35;
        glass.Light = new Point(Math.Cos(turn), Math.Sin(turn));
        glass.Draw();
    }

    private static double Bounce(Slot s)
    {
        if (s.Jump == DateTime.MinValue) return 0;
        var t = (DateTime.Now - s.Jump).TotalSeconds;
        if (t < 1.1) return -Math.Abs(Math.Sin(t * Math.PI / 0.37)) * 24 * (1.1 - t) / 1.1;
        s.Jump = DateTime.MinValue;
        return 0;
    }

    private Slot? SlotAt()
    {
        var m = Mouse();
        return slots.FirstOrDefault(s => s.Entry.Kind != Kind.Gap && Math.Abs(m.X - s.X) <= s.Width * s.Scale / 2 + Space / 2);
    }

    private void Notice(Slot? s)
    {
        if (menuOpen) s = null;
        if (s != hovered)
        {
            hovered = s;
            var label = s is { Entry.Opens: false };
            if (label) bubbleText.Text = s!.Entry.Name;
            Ui.Animate(bubble, OpacityProperty, label ? 1 : 0, 110);
            if (s != null) Announce(s);
        }
        if (hovered is not { Entry.Opens: false } on) return;
        if (!bubble.IsMeasureValid) bubble.Measure(new Size(400, 60));
        Canvas.SetLeft(bubble, on.X - bubble.DesiredSize.Width / 2);
        Canvas.SetTop(bubble, Tall - Rise - Base * on.Scale - bubble.DesiredSize.Height - 9);
    }

    private async void Announce(Slot s)
    {
        await Task.Delay(90);
        if (hovered == s && !Native.MouseDown) Pointed?.Invoke(s.Entry, Origin + s.X * display.Scale);
    }

    private void Launch(Slot s)
    {
        if (!s.Entry.Opens && s.Entry.Kind != Kind.Search) { s.Jump = DateTime.Now; Wake(); }
        Clicked?.Invoke(s.Entry);
    }

    private int IndexAtCursor()
    {
        var m = Mouse();
        var at = slots.FindIndex(s => m.X < s.X);
        return at < 0 ? slots.Count : at;
    }

    private void Grow(double by)
    {
        Settings.Size = Math.Clamp(Base + by, Smallest, Largest);
        Rebuild();
    }

    private void Rebuild()
    {
        Settings.Save();
        Changed?.Invoke();
    }

    public void Retire()
    {
        Sleep();
        Close();
    }

    public void Refit()
    {
        Fill();
        if (!Shown) return;
        Width = Room;
        Native.Place(this, Whole(display));
        See(display);
        Step(true);
    }

    private void Menu(Slot? s)
    {
        var menu = new ContextMenu { Resources = Ui.MenuLook };
        void Add(string text, Action run, bool on = true, bool stays = false)
        {
            var item = new MenuItem { Header = text, IsEnabled = on, StaysOpenOnClick = stays };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }
        if (s != null)
        {
            var at = Settings.Items.IndexOf(s.Entry);
            void Shift(int by)
            {
                Settings.Items.RemoveAt(at);
                Settings.Items.Insert(at + by, s.Entry);
                Rebuild();
            }
            if (s.Entry.Kind is Kind.Folder or Kind.File) Add("Yerini göster", () => Files.Reveal(s.Entry.Path));
            if (s.Entry.Kind is not (Kind.Clock or Kind.Battery)) Add("Simgesini değiştir", () => Repaint(s.Entry));
            if (s.Entry.Icon.Length > 0) Add("Eski simgesine dön", () => { s.Entry.Icon = ""; Rebuild(); });
            Add("Adını değiştir", () => Rename(s.Entry));
            Add("Sola al", () => Shift(-1), at > 0);
            Add("Sağa al", () => Shift(1), at < Settings.Items.Count - 1);
            if (s.Entry.Kind != Kind.Search) Add("Rıhtımdan çıkar (dosya silinmez)", () => { Settings.Items.RemoveAt(at); Rebuild(); });
            menu.Items.Add(new Separator());
        }
        Add("Klasör ekle", AddFolder);
        Add("Program ya da dosya ekle", AddProgram);
        Add("Site ekle", AddSite);
        menu.Items.Add(new Separator());
        Add(Settings.Names ? "Adları gizle" : "Adları göster", () => { Settings.Names = !Settings.Names; Rebuild(); });
        Add("Simgeleri küçült", () => Grow(-3), stays: true);
        Add("Simgeleri büyüt", () => Grow(3), stays: true);
        menu.Items.Add(new Separator());
        Add(Settings.Fixed ? "Pencere gelince saklansın" : "Hep görünsün", () =>
        {
            Settings.Fixed = !Settings.Fixed;
            Settings.Save();
            Changed?.Invoke();
        });
        Add(Settings.HideTaskbar ? "Windows çubuğunu geri getir" : "Windows çubuğunu gizle", () => BarAsked?.Invoke());
        Add("Rıhtımı kapat", () => Application.Current.Shutdown());
        menuOpen = true;
        menu.Closed += (_, _) => menuOpen = false;
        Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        menu.IsOpen = true;
    }
}
