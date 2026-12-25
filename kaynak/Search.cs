using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace Rihtim;

public sealed class Search : Window
{
    private const double Wide = 700, Line = 51;

    private readonly TextBox box = new() { FontFamily = Ui.Font, FontSize = 21, Foreground = Ui.Text, CaretBrush = Ui.Text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock hint = Ui.Label("Ne arıyorsunuz?  Dosya adı, içindeki yazı ya da uygulama", 19, Ui.Paint("#7F8AA0"));
    private readonly StackPanel list = new() { Margin = new Thickness(8, 0, 8, 8) };
    private readonly DispatcherTimer wait = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private readonly Glass glass = new(26, 40, 0.3, 22);
    private List<Node> found = [];
    private int at, ticket;

    public required Index Index { get; init; }

    public Search()
    {
        Title = "Rıhtım arama";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Width = Wide + 80;
        Height = 690;
        hint.IsHitTestVisible = false;
        hint.Margin = new Thickness(3, 0, 0, 1);
        var head = new Grid { Height = 64, Margin = new Thickness(20, 0, 20, 0) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.Children.Add(Ui.Symbol("\uE721", 20, Ui.Soft));
        foreach (var x in new UIElement[] { hint, box })
        {
            Grid.SetColumn(x, 1);
            head.Children.Add(x);
        }
        var body = new StackPanel();
        body.Children.Add(head);
        body.Children.Add(list);
        body.VerticalAlignment = VerticalAlignment.Top;
        body.Margin = new Thickness(40, 40, 40, 0);
        body.SizeChanged += (_, _) => glass.Plate = new Point4D(Width / 2, 40 + body.ActualHeight / 2, Wide / 2, body.ActualHeight / 2);
        Content = new Grid { Children = { glass.Face, body } };
        wait.Tick += (_, _) => { wait.Stop(); Run(); };
        box.TextChanged += (_, _) =>
        {
            hint.Visibility = box.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            wait.Stop();
            wait.Start();
        };
        PreviewKeyDown += Keys;
        Deactivated += (_, _) => Hide();
    }

    public void Toggle()
    {
        if (IsVisible) { Hide(); return; }
        var d = Native.DisplayAt(Native.Cursor());
        Index.Refresh();
        box.Text = "";
        var w = (int)(Width * d.Scale);
        var x = d.Work.Left + (d.Work.Width - w) / 2;
        var y = d.Work.Top + (int)(d.Work.Height * 0.1);
        var place = new Area(x, y, x + w, y + (int)(Height * d.Scale));
        if (Backdrop.Take(place, 14) is { } behind)
        {
            glass.Resize(Width, Height, d.Scale);
            glass.Behind(behind, new Rect(0, 0, 1, 1));
            glass.Tint = new Point4D(0.1, 0.118, 0.16, 0.9 + 0.04 * behind.Light);
        }
        Show();
        Native.Place(this, place, true);
        Activate();
        Native.SetForegroundWindow(new WindowInteropHelper(this).Handle);
        Keyboard.Focus(box);
        Run();
    }

    private async void Run()
    {
        var mine = ++ticket;
        var text = box.Text.Trim();
        var result = text.Length == 0 ? Files.Opened(7) : await Task.Run(() => Index.Everything(text));
        if (mine != ticket) return;
        found = result;
        at = 0;
        Draw(text);
    }

    private void Draw(string text)
    {
        list.Children.Clear();
        if (text.Length == 0 && found.Count > 0) Note("Son açtıklarınız", 11.5, new Thickness(14, 0, 0, 6));
        foreach (var n in found)
        {
            if (n.Note != null && n == found.First(f => f.Note != null)) Note("İçinde geçen dosyalar", 11.5, new Thickness(14, 6, 0, 4));
            list.Children.Add(Row(n));
        }
        if (found.Count == 0 && text.Length > 0) Note("Bulunamadı. Başka bir kelimeyle deneyin.", 14, new Thickness(14, 4, 0, 14));
        else Note("Enter: aç      Ctrl+Enter: klasöründe göster      Ctrl+C: dosyayı kopyala      Esc: kapat", 11.5, new Thickness(14, 8, 0, 4));
        Mark();
    }

    private void Note(string text, double size, Thickness margin)
    {
        var label = Ui.Label(text, size, Ui.Soft);
        label.Margin = margin;
        list.Children.Add(label);
    }

    private Border Row(Node n)
    {
        var app = n.Path.Contains(@"\Start Menu\");
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new Image { Width = 32, Height = 32 };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        Ui.Fill(icon, n.Path, 64, n.Folder);
        grid.Children.Add(icon);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 10, 0) };
        texts.Children.Add(Ui.Label(app ? Path.GetFileNameWithoutExtension(n.Name) : n.Name, 14.5));
        texts.Children.Add(Ui.Label(n.Note ?? (app ? "Uygulama" : Place(n.Path)), 11.8, Ui.Soft));
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        var when = Ui.Label(app ? "" : Files.Detail(n), 11.8, Ui.Soft);
        Grid.SetColumn(when, 2);
        grid.Children.Add(when);
        var row = new Border { Height = Line, CornerRadius = new CornerRadius(12), Padding = new Thickness(4, 0, 14, 0), Background = Brushes.Transparent, Child = grid, Cursor = Cursors.Hand, Tag = n };
        row.MouseMove += (_, _) =>
        {
            var i = found.IndexOf(n);
            if (i == at) return;
            at = i;
            Mark();
        };
        row.MouseLeftButtonUp += (_, _) => Go(n, false);
        return row;
    }

    private static string Place(string path) => (Path.GetDirectoryName(path) ?? "")
        .Replace(Settings.Desktop, "Masaüstü").Replace(Settings.Downloads, "İndirilenler").Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\", "").Replace("\\", "  ›  ");

    private void Mark()
    {
        foreach (var row in list.Children.OfType<Border>()) row.Background = found.Count > at && Equals(row.Tag, found[at]) ? Ui.Active : Brushes.Transparent;
    }

    private void Go(Node n, bool reveal)
    {
        Hide();
        if (reveal) Files.Reveal(n.Path);
        else Files.Open(n.Path);
    }

    private void Keys(object sender, KeyEventArgs e)
    {
        var control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var any = found.Count > at;
        if (e.Key == Key.Escape) Hide();
        else if (e.Key == Key.Down && any) { at = (at + 1) % found.Count; Mark(); }
        else if (e.Key == Key.Up && any) { at = (at + found.Count - 1) % found.Count; Mark(); }
        else if (e.Key == Key.Enter && any) Go(found[at], control);
        else if (e.Key == Key.C && control && box.SelectionLength == 0 && any)
        {
            Clipboard.SetFileDropList(new StringCollection { found[at].Path });
            Hide();
        }
        else return;
        e.Handled = true;
    }
}
