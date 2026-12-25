using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Side = System.Windows.Controls.Dock;

namespace Rihtim;

public sealed class Panels : Window
{
    private const double Wide = 318, Tall = 640, Row = 42, Gap = 10, Head = 48, Halo = 40;
    private const int Most = 150, First = 17;

    private sealed class Column
    {
        public required Grid Body;
        public required string Key;
        public required Glass Glass;
        public double Left, Top, Height;
        public Border? Open;
    }

    private readonly Canvas stage = new();
    private readonly TranslateTransform shift = new();
    private readonly List<Column> columns = [];
    private Display display = Native.DisplayAt(new Px(0, 0));
    private Area area;
    private Backdrop? behind;
    private double width, scroll;
    private int ticket;
    private bool closing;
    private DateTime taken = DateTime.MinValue;
    private Px last;

    public required Settings Settings { get; init; }
    public required Index Index { get; init; }
    public event Action<string>? PinAsked;
    public event Action? Leaving;

    public bool Dragging { get; private set; }

    public Panels()
    {
        Title = "Rıhtım klasörleri";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        stage.RenderTransform = shift;
        Content = stage;
        SourceInitialized += (_, _) => Native.Quiet(this);
    }

    public async void OpenRoot(Entry e, double anchor, Display d, double dockTop)
    {
        var key = "kok:" + e.Name;
        closing = false;
        var mine = ++ticket;
        if (IsVisible && columns.Count > 0 && columns[0].Key == key && display.Handle == d.Handle) { Reset(); return; }
        var bottom = (int)dockTop;
        var place = new Area(d.Work.Left, Math.Max(d.Work.Top, bottom - (int)(Tall * d.Scale)), d.Work.Right, bottom);
        var fresh = place.Equals(area) && DateTime.Now - taken < TimeSpan.FromSeconds(IsVisible ? 20 : 1.5);
        var view = fresh ? null : Backdrop.Later(place, 14, this);
        if (Boards.Has(e.Kind))
        {
            var got = view == null ? null : await view;
            if (mine != ticket) return;
            Open(d, place, got);
            var board = Boards.For(e.Kind, () => Leaving?.Invoke());
            board.Measure(new Size(Wide, double.PositiveInfinity));
            Seat(Frame(board, board.DesiredSize.Height + 2, key), anchor);
            return;
        }
        var sections = e.Kind switch
        {
            Kind.Recent => await Recent(),
            Kind.Windows => [("", await Task.Run(OpenWindows.List))],
            Kind.Sites => [("", Settings.Sites.Select(s => new Node(s.Name, s.Path, false, DateTime.MinValue, 0)).ToList())],
            _ => new List<(string, List<Node>)> { ("", await Task.Run(() => Files.List(e.Path))) },
        };
        var seen = view == null ? null : await view;
        if (mine != ticket) return;
        Open(d, place, seen);
        Seat(Build(e.Name, e.Kind == Kind.Folder ? e.Path : null, sections, key, 0), anchor);
    }

    private void Open(Display d, Area place, Backdrop? seen)
    {
        display = d;
        if (seen != null)
        {
            behind = seen;
            taken = DateTime.Now;
        }
        Trim(0);
        scroll = 0;
        shift.BeginAnimation(TranslateTransform.XProperty, null);
        shift.X = 0;
        width = d.Work.Width / d.Scale;
        area = place;
        Width = width;
        Height = area.Height / d.Scale;
        if (!IsVisible) Show();
        Native.Place(this, area);
    }

    private void Seat(Column column, double anchor)
    {
        column.Left = Math.Clamp((anchor - area.Left) / display.Scale - Wide / 2, 10, width - Wide - 10);
        column.Top = Height - column.Height - 14;
        Put(column, 0, 14);
    }

    public void CloseAll()
    {
        if (closing) return;
        var mine = ++ticket;
        if (!IsVisible) return;
        closing = true;
        Ui.Animate(stage, OpacityProperty, 0, 110, () =>
        {
            if (mine != ticket || !closing) return;
            closing = false;
            Trim(0);
            Hide();
        });
    }

    public bool Holds(Px p)
    {
        if (!IsVisible || columns.Count == 0) return false;
        var x = (p.X - area.Left) / display.Scale - scroll;
        var y = (p.Y - area.Top) / display.Scale;
        return columns.Any(c => x >= c.Left - 14 && x <= c.Left + Wide + 14 && y >= c.Top - 14 && y <= c.Top + c.Height + 22);
    }

    private void Reset()
    {
        closing = false;
        stage.BeginAnimation(OpacityProperty, null);
        stage.Opacity = 1;
    }

    private async Task<List<(string, List<Node>)>> Recent()
    {
        var opened = Files.Opened(12);
        var newest = await Task.Run(() => Index.Newest(25));
        return [("Son açtıklarınız", opened), ("Yeni gelen dosyalar", newest.Where(n => opened.All(o => o.Path != n.Path)).ToList())];
    }

    private void Trim(int keep)
    {
        while (columns.Count > keep)
        {
            stage.Children.Remove(columns[^1].Body);
            columns.RemoveAt(columns.Count - 1);
        }
    }

    private void Put(Column c, double dx, double dy)
    {
        columns.Add(c);
        Canvas.SetLeft(c.Body, c.Left);
        Canvas.SetTop(c.Body, c.Top);
        var move = new TranslateTransform(dx, dy);
        c.Body.RenderTransform = move;
        stage.Children.Add(c.Body);
        Reset();
        Ui.Animate(c.Body, OpacityProperty, 1, 130, null, 0);
        Ui.Animate(move, TranslateTransform.XProperty, 0, 170);
        Ui.Animate(move, TranslateTransform.YProperty, 0, 170);
        var wanted = Math.Min(0, width - (c.Left + Wide + 10));
        if (behind != null)
        {
            foreach (var each in columns) each.Glass.Behind(behind, new Rect((each.Left + wanted - Halo) / width, (each.Top - Halo) / Height, (Wide + Halo * 2) / width, (each.Height + Halo * 2) / Height));
            c.Glass.Tint = new Point4D(0.1, 0.118, 0.16, 0.9 + 0.04 * behind.Light);
        }
        if (Math.Abs(wanted - scroll) < 1) return;
        scroll = wanted;
        Ui.Animate(shift, TranslateTransform.XProperty, scroll, 200);
    }

    private Column Frame(FrameworkElement inside, double height, string key)
    {
        var body = new Grid { Width = Wide, Height = height };
        var glass = new Glass(20, 34, 0.26, 18);
        glass.Face.Margin = new Thickness(-Halo);
        glass.Resize(Wide + Halo * 2, height + Halo * 2, display.Scale);
        glass.Plate = new Point4D(Wide / 2 + Halo, height / 2 + Halo, Wide / 2, height / 2);
        body.Children.Add(glass.Face);
        body.Children.Add(inside);
        return new Column { Body = body, Key = key, Height = height, Glass = glass };
    }

    private Column Build(string title, string? path, List<(string Title, List<Node> Nodes)> sections, string key, int level)
    {
        var count = sections.Sum(s => s.Nodes.Count);
        var list = new StackPanel { Margin = new Thickness(6, 0, 6, 6) };
        var frame = new DockPanel();
        var steps = new List<Action>();
        var early = new List<(Node Node, Border Line)>();
        Column? column = null;
        var shown = 0;
        foreach (var (name, nodes) in sections.Where(s => s.Nodes.Count > 0))
        {
            if (name.Length > 0)
            {
                var label = Ui.Label(name, 11.5, Ui.Soft, FontWeights.SemiBold);
                label.Margin = new Thickness(10, shown == 0 ? 0 : 10, 0, 4);
                steps.Add(() => list.Children.Add(label));
            }
            foreach (var n in nodes.Take(Most - shown))
            {
                shown++;
                steps.Add(() =>
                {
                    var line = Look(n);
                    list.Children.Add(line);
                    early.Add((n, line));
                    if (column != null) Wire(n, line, column, level);
                    if (n.Window != IntPtr.Zero) Cross(n, line, early);
                });
            }
        }
        if (count == 0)
        {
            var empty = Ui.Label("Burada dosya yok", 13, Ui.Soft);
            empty.Margin = new Thickness(10, 6, 0, 12);
            list.Children.Add(empty);
        }
        if (count > shown && path != null)
        {
            var more = Ui.Button("\uE8A7", "", () => { Files.Open(path); Leaving?.Invoke(); }, $"{count - shown} tane daha var, klasörü aç");
            more.Margin = new Thickness(4, 6, 4, 2);
            steps.Add(() => list.Children.Add(more));
        }
        var head = Header(title, count, path, level);
        if (sections.Any(s => s.Nodes.Any(n => n.Window != IntPtr.Zero))) ((StackPanel)head.Children[0]).Children.Add(Sweep(early));
        DockPanel.SetDock(head, Side.Top);
        var scroller = Ui.Scroller(list);
        scroller.Margin = new Thickness(0, 0, 3, 8);
        frame.Children.Add(head);
        frame.Children.Add(scroller);
        foreach (var step in steps.Take(First)) step();
        list.Measure(new Size(Wide, double.PositiveInfinity));
        column = Frame(frame, Math.Min(Height - 34, Head + list.DesiredSize.Height + 12), key);
        foreach (var (n, line) in early) Wire(n, line, column, level);
        if (steps.Count > First) Finish(steps, column);
        return column;
    }

    private async void Finish(List<Action> steps, Column column)
    {
        await Task.Delay(190);
        for (var i = First; i < steps.Count; i++)
        {
            if ((i - First) % 3 == 0) await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if (!columns.Contains(column)) return;
            steps[i]();
        }
    }

    private void Cross(Node n, Border line, List<(Node Node, Border Line)> all)
    {
        var cross = Ui.Button("\uE711", "Kapat", () => Shut(n, line, all, true));
        cross.VerticalAlignment = VerticalAlignment.Center;
        cross.Margin = new Thickness(0, 0, -6, 0);
        Grid.SetColumn(cross, 2);
        ((Grid)line.Child).Children.Add(cross);
    }

    private static async void Shut(Node n, Border line, List<(Node Node, Border Line)> all, bool ask)
    {
        if (!line.IsEnabled) return;
        line.IsEnabled = false;
        line.Opacity = 0.4;
        if (await OpenWindows.Close(n.Window))
        {
            all.Remove((n, line));
            (line.Parent as Panel)?.Children.Remove(line);
            return;
        }
        line.IsEnabled = true;
        line.Opacity = 1;
        if (ask) OpenWindows.Bring(n.Window);
    }

    private static Border Sweep(List<(Node Node, Border Line)> all)
    {
        const string calm = "Tümünü kapat";
        var armed = false;
        Border button = null!;
        TextBlock Words() => (TextBlock)((StackPanel)button.Child).Children[1];
        button = Ui.Button("\uE711", "", async () =>
        {
            if (armed)
            {
                armed = false;
                Words().Text = calm;
                foreach (var (n, line) in all.Where(x => !OpenWindows.Spared(x.Node)).ToList()) Shut(n, line, all, false);
                return;
            }
            armed = true;
            Words().Text = "Emin misiniz?";
            await Task.Delay(3000);
            armed = false;
            Words().Text = calm;
        }, calm);
        return button;
    }

    private DockPanel Header(string title, int count, string? path, int level)
    {
        var head = new DockPanel { Height = Head, Margin = new Thickness(16, 0, 8, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (path != null)
        {
            if (level > 0) buttons.Children.Add(Ui.Button("\uE718", "Rıhtıma sabitle", () => PinAsked?.Invoke(path)));
            buttons.Children.Add(Ui.Button("\uE8A7", "Klasörü pencerede aç", () => { Files.Open(path); Leaving?.Invoke(); }));
        }
        DockPanel.SetDock(buttons, Side.Right);
        head.Children.Add(buttons);
        var caption = new StackPanel { Orientation = Orientation.Horizontal };
        var name = Ui.Label(title, 14.5, weight: FontWeights.SemiBold);
        name.MaxWidth = 178;
        caption.Children.Add(name);
        var number = Ui.Label(count.ToString(), 12, Ui.Soft);
        number.Margin = new Thickness(8, 1, 0, 0);
        caption.Children.Add(number);
        head.Children.Add(caption);
        return head;
    }

    private static bool IsSite(Node n) => n.Path.StartsWith("http");

    private static bool Loose(Node n) => IsSite(n) || n.Window != IntPtr.Zero;

    private static Border Look(Node n)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (IsSite(n)) grid.Children.Add(Ui.Symbol("\uE774", 18, Ui.Paint("#8FB2FF")));
        else
        {
            var icon = new Image { Width = 26, Height = 26, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            Ui.Fill(icon, n.Path, 48, n.Folder);
            grid.Children.Add(icon);
        }
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0) };
        texts.Children.Add(Ui.Label(n.Name, 13.2));
        if (!n.Folder) texts.Children.Add(Ui.Label(n.Note ?? (IsSite(n) ? new Uri(n.Path).Host : Files.Detail(n)), 11, Ui.Soft));
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        if (n.Folder)
        {
            var arrow = Ui.Symbol("\uE76C", 10, Ui.Soft);
            Grid.SetColumn(arrow, 2);
            grid.Children.Add(arrow);
        }
        return new Border { Height = Row, CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Padding = new Thickness(2, 0, 10, 0), Child = grid, Cursor = Cursors.Hand };
    }

    private void Wire(Node n, Border line, Column owner, int level)
    {
        Point? press = null;
        line.MouseEnter += async (_, _) =>
        {
            if (Dragging) return;
            if (owner.Open != line) line.Background = Ui.Hover;
            var now = Native.Cursor();
            var slanted = columns.Count > level + 1 && now.X - last.X > Math.Abs(now.Y - last.Y) * 0.6;
            await Task.Delay(slanted ? 320 : 130);
            if (line.IsMouseOver && !Dragging && columns.Contains(owner) && owner.Open != line) Expand(n, line, owner, level);
        };
        line.MouseMove += (_, e) =>
        {
            last = Native.Cursor();
            if (press is not { } from || Loose(n) || e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(line);
            if (Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) < 8) return;
            press = null;
            Dragging = true;
            try { DragDrop.DoDragDrop(line, new DataObject(DataFormats.FileDrop, new[] { n.Path }), DragDropEffects.Copy); }
            finally { Dragging = false; }
        };
        line.MouseLeave += (_, _) => { if (owner.Open != line) line.Background = Brushes.Transparent; };
        line.MouseLeftButtonDown += (_, e) => press = e.GetPosition(line);
        line.MouseLeftButtonUp += (_, _) =>
        {
            if (press == null) return;
            press = null;
            if (n.Window != IntPtr.Zero) OpenWindows.Bring(n.Window);
            else Files.Open(n.Path);
            Leaving?.Invoke();
        };
    }

    private async void Expand(Node n, Border line, Column owner, int level)
    {
        var mine = ++ticket;
        if (owner.Open != null) owner.Open.Background = Brushes.Transparent;
        owner.Open = null;
        if (Loose(n))
        {
            Trim(level + 1);
            return;
        }
        var nodes = n.Folder ? await Task.Run(() => Files.List(n.Path)) : null;
        if (mine != ticket || !columns.Contains(owner)) return;
        Trim(level + 1);
        owner.Open = line;
        line.Background = Ui.Active;
        var next = nodes != null ? Build(n.Name, n.Path, [("", nodes)], n.Path, level + 1) : Preview(n);
        next.Left = owner.Left + Wide + Gap;
        next.Top = Math.Clamp(line.TranslatePoint(new Point(0, 0), stage).Y - Head, 14, Math.Max(14, Height - next.Height - 14));
        Put(next, -14, 0);
    }

    private Column Preview(Node n)
    {
        var stack = new StackPanel { Margin = new Thickness(14) };
        var picture = new Image { MaxHeight = 226, MaxWidth = Wide - 40, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        Ui.Fill(picture, n.Path, 512, false, true);
        stack.Children.Add(new Border { Height = 236, Child = picture, Background = Ui.Paint("#14FFFFFF"), CornerRadius = new CornerRadius(10) });
        var name = Ui.Label(n.Name, 13.5, weight: FontWeights.SemiBold);
        name.TextWrapping = TextWrapping.Wrap;
        name.MaxHeight = 40;
        name.Margin = new Thickness(2, 11, 0, 2);
        stack.Children.Add(name);
        var where = Ui.Label(Files.Detail(n) + " · " + Path.GetFileName(Path.GetDirectoryName(n.Path)), 11.5, Ui.Soft);
        where.Margin = new Thickness(2, 0, 0, 10);
        stack.Children.Add(where);
        var grid = new UniformGrid { Columns = 2 };
        void Add(string glyph, string text, Action run)
        {
            var b = Ui.Button(glyph, "", () => { run(); Leaving?.Invoke(); }, text);
            b.Margin = new Thickness(2);
            grid.Children.Add(b);
        }
        Add("\uE8E5", "Aç", () => Files.Open(n.Path));
        Add("\uE838", "Klasörü", () => Files.Reveal(n.Path));
        Add("\uE8C8", "Kopyala", () => Copy(() => Clipboard.SetFileDropList(new StringCollection { n.Path })));
        Add("\uE71B", "Yolu kopyala", () => Copy(() => Clipboard.SetText(n.Path)));
        stack.Children.Add(grid);
        stack.Measure(new Size(Wide, double.PositiveInfinity));
        return Frame(stack, stack.DesiredSize.Height + 2, n.Path);
    }

    private static void Copy(Action act)
    {
        try { act(); }
        catch (System.Runtime.InteropServices.COMException) { MessageBox.Show("Pano meşgul, bir daha deneyin.", "Rıhtım"); }
    }
}
