using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Rihtim;

public static class Ui
{
    public static readonly Brush Plate = Paint("#F01A1D24");
    public static readonly Brush Edge = Paint("#38FFFFFF");
    public static readonly Brush Text = Paint("#F4F6FA");
    public static readonly Brush Soft = Paint("#A3ACBD");
    public static readonly Brush Hover = Paint("#24FFFFFF");
    public static readonly Brush Active = Paint("#3D6FA8FF");
    private static readonly Brush Gloss = Blend(new Point(0.3, 0), new Point(0.5, 1), ("#73FFFFFF", 0), ("#1CFFFFFF", 0.42), ("#00FFFFFF", 0.5), ("#24FFFFFF", 1));
    private static readonly Brush Rim = Blend(new Point(0.1, 0), new Point(0.9, 1), ("#E6FFFFFF", 0), ("#30FFFFFF", 0.4), ("#20FFFFFF", 0.65), ("#B8FFFFFF", 1));
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static SolidColorBrush Paint(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static Brush Blend(Point from, Point to, params (string Color, double At)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = from, EndPoint = to };
        foreach (var (color, at) in stops) b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(color), at));
        b.Freeze();
        return b;
    }

    public static TextBlock Label(string text, double size, Brush? color = null, FontWeight? weight = null) => new()
    {
        Text = text, FontSize = size, Foreground = color ?? Text, FontWeight = weight ?? FontWeights.Normal, FontFamily = Font, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Symbol(string glyph, double size, Brush? color = null) => new()
    {
        Text = glyph, FontSize = size, Foreground = color ?? Text, FontFamily = Symbols, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    public static FrameworkElement Tile(Entry e, double size)
    {
        if (e.Icon.Length > 0 && Own(e.Icon, size) is { } own) return own;
        if (e.Glyph.Length > 0 || e.Kind is Kind.Site or Kind.Clock or Kind.Battery)
        {
            var c = (Color)ColorConverter.ConvertFromString(e.Color.Length > 0 ? e.Color : Colours[e.Path.Sum(x => x) % Colours.Length]);
            var fill = new LinearGradientBrush(Mix(c, Colors.White, 0.22), Mix(c, Colors.Black, 0.12), 90);
            fill.Freeze();
            var round = new CornerRadius(size * 0.27);
            var tile = new Grid { Width = size, Height = size };
            tile.Children.Add(new Border { CornerRadius = round, Background = fill, Opacity = 0.94 });
            tile.Children.Add(new Border { CornerRadius = round, Background = Gloss });
            FrameworkElement sign = e.Kind switch
            {
                Kind.Clock => Live(size * 0.325, size * 0.2, false, () => (DateTime.Now.ToString("HH:mm"), DateTime.Now.ToString("d MMM"))),
                Kind.Battery => Live(size * 0.4, size * 0.25, true, () => Battery.Read() is { } b ? (b.Glyph, $"%{b.Percent}") : ("\uEC02", "yok")),
                _ => e.Glyph.Length > 0 ? Symbol(e.Glyph, size * 0.46, Brushes.White) : Label(e.Name[..1].ToUpper(), size * 0.5, Brushes.White, FontWeights.SemiBold),
            };
            sign.HorizontalAlignment = HorizontalAlignment.Center;
            sign.Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 1.2, Direction = 270, Opacity = 0.35, Color = Colors.Black };
            tile.Children.Add(sign);
            tile.Children.Add(new Border { CornerRadius = round, BorderBrush = Rim, BorderThickness = new Thickness(1.3) });
            return tile;
        }
        var image = new Image { Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Fill(image, e.Path, 128, e.Kind == Kind.Folder);
        return image;
    }

    private static readonly string[] Colours = ["#2F7DF6", "#1FA971", "#E6447D", "#F08A24", "#7C5CFC", "#0EA5B7", "#D93A3A", "#3B4BD8"];

    private static StackPanel Live(double large, double small, bool symbol, Func<(string Top, string Bottom)> read)
    {
        var top = symbol ? Symbol("", large, Brushes.White) : Label("", large, Brushes.White, FontWeights.SemiBold);
        var bottom = Label("", small, Brushes.White, FontWeights.SemiBold);
        top.HorizontalAlignment = bottom.HorizontalAlignment = HorizontalAlignment.Center;
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { top, bottom } };
        Boards.Beat(body, 1000, () =>
        {
            var now = read();
            if (top.Text != now.Top) top.Text = now.Top;
            if (bottom.Text != now.Bottom) bottom.Text = now.Bottom;
        });
        return body;
    }

    private static FrameworkElement? Own(string path, double size)
    {
        try
        {
            var picture = Pictures.Read(path);
            if (Pictures.Shaped(picture))
            {
                var image = new Image { Width = size, Height = size, Stretch = Stretch.Uniform, Source = picture };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                return image;
            }
            var fill = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(fill, BitmapScalingMode.HighQuality);
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.27), Background = fill };
        }
        catch (Exception x) when (x is System.IO.IOException or NotSupportedException or FormatException or UnauthorizedAccessException) { return null; }
    }

    public static async void Fill(Image image, string path, int px, bool folder = false, bool preview = false) => image.Source = await Icons.Get(path, px, folder, preview);

    public static Border Card(UIElement child, double radius = 16) => new()
    {
        Background = Plate, BorderBrush = Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(radius), Child = child, SnapsToDevicePixels = true,
    };

    public static ScrollViewer Scroller(UIElement inside) => new()
    {
        Content = inside, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Resources = Thin,
    };

    private static readonly ResourceDictionary Thin = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse("""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style TargetType="ScrollBar">
            <Setter Property="Width" Value="9"/><Setter Property="MinWidth" Value="9"/><Setter Property="Background" Value="Transparent"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
              <Track x:Name="PART_Track" IsDirectionReversed="True" Margin="0,2">
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="Transparent"><Border x:Name="bar" Background="#55FFFFFF" CornerRadius="2.5" Margin="2,0"/></Border>
                  <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="bar" Property="Background" Value="#A0FFFFFF"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
              </Track></ControlTemplate></Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """);

    public static readonly ResourceDictionary MenuLook = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse("""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style TargetType="ContextMenu"><Setter Property="HasDropShadow" Value="False"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ContextMenu">
            <Border Background="#F52A2E38" BorderBrush="#50FFFFFF" BorderThickness="1" CornerRadius="13" Padding="6"><ItemsPresenter/></Border></ControlTemplate></Setter.Value></Setter></Style>
          <Style TargetType="MenuItem"><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="MenuItem">
            <Border x:Name="b" CornerRadius="8" Padding="13,8,22,9" Background="Transparent"><ContentPresenter ContentSource="Header" TextElement.Foreground="#F4F6FA" TextElement.FontFamily="Segoe UI Variable Text, Segoe UI" TextElement.FontSize="13.2"/></Border>
            <ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="#4D6FA8FF"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.35"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key="{x:Static MenuItem.SeparatorStyleKey}" TargetType="Separator"><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Separator"><Border Height="1" Margin="10,5" Background="#30FFFFFF"/></ControlTemplate></Setter.Value></Setter></Style>
        </ResourceDictionary>
        """);

    public static Border Shadow(double radius = 16) => new()
    {
        Background = Paint("#FF101216"), CornerRadius = new CornerRadius(radius), Margin = new Thickness(2), Opacity = 0.9,
        Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 5, Direction = 270, Opacity = 0.5, Color = Colors.Black, RenderingBias = RenderingBias.Performance },
    };

    public static Border Button(string glyph, string hint, Action click, string? text = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(Symbol(glyph, 14));
        if (text != null)
        {
            var label = Label(text, 12.5);
            label.Margin = new Thickness(7, 0, 0, 1);
            row.Children.Add(label);
        }
        var rest = text == null ? Brushes.Transparent : Hover;
        var b = new Border { Child = row, Padding = text == null ? new Thickness(8) : new Thickness(10, 7, 10, 7), CornerRadius = new CornerRadius(8), Background = rest, Cursor = Cursors.Hand, ToolTip = text == null ? hint : null };
        b.MouseEnter += (_, _) => b.Background = Active;
        b.MouseLeave += (_, _) => b.Background = rest;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    public static void Animate(IAnimatable target, DependencyProperty property, double to, int ms, Action? done = null, double? from = null)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { From = from, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        if (done != null) a.Completed += (_, _) => done();
        target.BeginAnimation(property, a);
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
