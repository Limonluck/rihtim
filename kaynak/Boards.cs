using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;

namespace Rihtim;

public static class Boards
{
    private static readonly Brush On = Ui.Paint("#3E8BFF");

    public static bool Has(Kind kind) => kind is Kind.Clock or Kind.Control or Kind.Battery;

    public static FrameworkElement For(Kind kind, Action leave) => kind switch { Kind.Clock => Clock(), Kind.Battery => Power(leave), _ => Control(leave) };

    private static FrameworkElement Clock()
    {
        var body = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        var time = Ui.Label("", 42, weight: FontWeights.Light);
        var date = Ui.Label("", 14, Ui.Soft);
        date.Margin = new Thickness(2, 0, 0, 14);
        body.Children.Add(time);
        body.Children.Add(date);
        var month = Ui.Label("", 14, weight: FontWeights.SemiBold);
        var days = new UniformGrid { Columns = 7, Rows = 7, Margin = new Thickness(0, 6, 0, 0) };
        var shown = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        void Draw()
        {
            month.Text = Big(shown.ToString("MMMM yyyy"));
            days.Children.Clear();
            foreach (var d in new[] { "Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz" }) days.Children.Add(Cell(d, Ui.Soft, null));
            var first = shown.AddDays(-(((int)shown.DayOfWeek + 6) % 7));
            for (var i = 0; i < 42; i++)
            {
                var d = first.AddDays(i);
                days.Children.Add(Cell(d.Day.ToString(), d == DateTime.Today || d.Month == shown.Month ? Ui.Text : Ui.Paint("#55FFFFFF"), d == DateTime.Today ? On : null));
            }
        }
        var head = new DockPanel();
        var arrows = new StackPanel { Orientation = Orientation.Horizontal };
        arrows.Children.Add(Ui.Button("\uE76B", "Önceki ay", () => { shown = shown.AddMonths(-1); Draw(); }));
        arrows.Children.Add(Ui.Button("\uE76C", "Sonraki ay", () => { shown = shown.AddMonths(1); Draw(); }));
        DockPanel.SetDock(arrows, Side.Right);
        head.Children.Add(arrows);
        head.Children.Add(month);
        body.Children.Add(head);
        body.Children.Add(days);
        Draw();
        Beat(body, 500, () =>
        {
            time.Text = DateTime.Now.ToString("HH:mm:ss");
            date.Text = Big(DateTime.Now.ToString("d MMMM yyyy, dddd"));
        });
        return body;
    }

    private static FrameworkElement Power(Action leave)
    {
        var body = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
        var percent = Ui.Label("", 42, weight: FontWeights.Light);
        var story = Ui.Label("", 14, Ui.Soft);
        story.Margin = new Thickness(2, 0, 0, 12);
        var bar = new Grid { Height = 14, Margin = new Thickness(0, 0, 0, 14) };
        var fill = new Border { CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left };
        bar.Children.Add(new Border { Background = Ui.Hover, CornerRadius = new CornerRadius(7) });
        bar.Children.Add(fill);
        body.Children.Add(percent);
        body.Children.Add(story);
        body.Children.Add(bar);
        body.Children.Add(Ui.Button("\uE713", "", () => { Files.Open("ms-settings:batterysaver"); leave(); }, "Pil ayarları"));
        Beat(body, 1000, () =>
        {
            var now = Battery.Read();
            percent.Text = now == null ? "Pil yok" : $"%{now.Percent}";
            story.Text = now?.Story ?? "Bu bilgisayarda pil bulunamadı";
            fill.Width = bar.ActualWidth * (now?.Percent ?? 0) / 100;
            fill.Background = now is { Plugged: false, Percent: <= 20 } ? Ui.Paint("#F0524F") : Ui.Paint("#34C77B");
        });
        return body;
    }

    private static FrameworkElement Control(Action leave)
    {
        var body = new StackPanel { Margin = new Thickness(12), Background = Brushes.Transparent };
        void Go(string where)
        {
            Files.Open(where);
            leave();
        }
        (Border Face, Action<bool?, string> State) wifi = (null!, null!), tooth = (null!, null!);
        wifi = Line("\uE701", "Wi‑Fi", on => Turn("WiFi", on), Ui.Button("\uE76C", "Ağları göster", () => Go("ms-availablenetworks:")));
        tooth = Line("\uE702", "Bluetooth", on => Turn("Bluetooth", on), Ui.Button("\uE76C", "Cihazları göster", () => Go("ms-settings:bluetooth")));
        async void Turn(string radio, bool on)
        {
            (radio == "WiFi" ? wifi : tooth).State(null, on ? "Açılıyor…" : "Kapanıyor…");
            await Network.Switch(radio, on);
            await Task.Delay(on ? 1800 : 300);
            Look();
        }
        async void Look()
        {
            var links = await Network.Read();
            wifi.State(links.Wifi, links.Wifi switch { null => "Bulunamadı", false => "Kapalı", _ => links.Network.Length > 0 ? links.Network : "Açık, bağlı değil" });
            tooth.State(links.Bluetooth, links.Bluetooth switch { null => "Bulunamadı", false => "Kapalı", _ => links.Devices.Count > 0 ? string.Join(", ", links.Devices) : "Açık" });
        }
        body.Children.Add(wifi.Face);
        body.Children.Add(tooth.Face);

        var muted = false;
        var title = new DockPanel();
        var percent = Ui.Label("", 12.5, Ui.Soft);
        DockPanel.SetDock(percent, Side.Right);
        title.Children.Add(percent);
        title.Children.Add(Ui.Label("Ses", 13.5, weight: FontWeights.SemiBold));
        var row = new DockPanel { Margin = new Thickness(-8, 4, 0, 0) };
        var mute = Ui.Button("\uE767", "Sesi kapat / aç", () => Sound.Mute(!muted));
        var gear = Ui.Button("\uE76C", "Hoparlör seç", () => Go("ms-settings:sound"));
        DockPanel.SetDock(gear, Side.Right);
        row.Children.Add(mute);
        row.Children.Add(gear);
        var bar = new Grid { Height = 30, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(4, 0, 4, 0) };
        var fill = new Border { Background = On, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left, Height = 14 };
        bar.Children.Add(new Border { Background = Ui.Hover, CornerRadius = new CornerRadius(7), Height = 14 });
        bar.Children.Add(fill);
        row.Children.Add(bar);
        body.Children.Add(new StackPanel { Margin = new Thickness(10, 8, 8, 6), Children = { title, row } });

        void Volume()
        {
            var now = Sound.Read();
            muted = now?.Muted ?? true;
            percent.Text = now == null ? "Hoparlör yok" : muted ? "Kapalı" : $"%{now.Value.Level * 100:0}";
            fill.Width = bar.ActualWidth * (now?.Level ?? 0);
            fill.Opacity = muted ? 0.35 : 1;
            ((TextBlock)((StackPanel)mute.Child).Children[0]).Text = muted ? "\uE74F" : "\uE767";
        }
        void Drag(MouseEventArgs e)
        {
            Sound.Set(e.GetPosition(bar).X / Math.Max(1, bar.ActualWidth));
            Volume();
        }
        bar.MouseLeftButtonDown += (_, e) =>
        {
            bar.CaptureMouse();
            Drag(e);
        };
        bar.MouseMove += (_, e) => { if (bar.IsMouseCaptured) Drag(e); };
        bar.MouseLeftButtonUp += (_, _) => bar.ReleaseMouseCapture();
        body.MouseWheel += (_, e) =>
        {
            Sound.Nudge(e.Delta > 0 ? 0.04 : -0.04);
            Volume();
        };
        body.Loaded += (_, _) => Look();
        Beat(body, 250, Volume);
        return body;
    }

    private static (Border Face, Action<bool?, string> State) Line(string glyph, string name, Action<bool> turn, UIElement more)
    {
        bool? on = null;
        var badge = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Ui.Hover, Child = Ui.Symbol(glyph, 15) };
        var state = Ui.Label("Bakılıyor…", 11.5, Ui.Soft);
        var texts = new StackPanel { Margin = new Thickness(11, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Label(name, 13.5, weight: FontWeights.SemiBold));
        texts.Children.Add(state);
        var knob = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3) };
        var toggle = new Border { Width = 42, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.Hover, Child = knob, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        toggle.MouseLeftButtonUp += (_, _) => { if (on is { } now) turn(!now); };
        var row = new DockPanel();
        DockPanel.SetDock(more, Side.Right);
        DockPanel.SetDock(toggle, Side.Right);
        row.Children.Add(badge);
        row.Children.Add(more);
        row.Children.Add(toggle);
        row.Children.Add(texts);
        void State(bool? value, string text)
        {
            on = value;
            state.Text = text;
            badge.Background = toggle.Background = value == true ? On : Ui.Hover;
            knob.HorizontalAlignment = value == true ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
        return (new Border { Child = row, Padding = new Thickness(6, 7, 0, 7) }, State);
    }

    private static Border Cell(string text, Brush color, Brush? back)
    {
        var label = Ui.Label(text, 12.5, color, back != null ? FontWeights.SemiBold : null);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Child = label, Width = 30, Height = 28, CornerRadius = new CornerRadius(14), Background = back ?? Brushes.Transparent };
    }

    public static void Beat(FrameworkElement on, int ms, Action act)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => act();
        on.Loaded += (_, _) =>
        {
            act();
            timer.Start();
        };
        on.Unloaded += (_, _) => timer.Stop();
        act();
    }

    private static string Big(string s) => char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..];
}
