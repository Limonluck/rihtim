using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Rihtim;

public sealed class SiteForm : Window
{
    private readonly TextBox address = Line(), name = Line();
    private readonly Border field;

    public Entry? Result { get; private set; }
    public string Label { get; private set; } = "";
    private readonly bool rename;

    public SiteForm(string? old = null)
    {
        rename = old != null;
        name.Text = old ?? "";
        Title = "Rıhtım site ekle";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        Width = 400;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        field = Field(address);
        var body = new StackPanel { Margin = new Thickness(22) };
        void Add(FrameworkElement e, double top)
        {
            e.Margin = new Thickness(0, top, 0, 0);
            body.Children.Add(e);
        }
        Add(Ui.Label(rename ? "Adını değiştir" : "Site ekle", 18, weight: FontWeights.SemiBold), 0);
        if (!rename)
        {
            Add(Ui.Label("Adresi", 12, Ui.Soft), 16);
            Add(field, 5);
        }
        Add(Ui.Label(rename ? "Kısa yazarsanız tek satıra sığar" : "Adı (boş bırakabilirsiniz)", 12, Ui.Soft), 12);
        Add(Field(name), 5);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var no = Ui.Button("\uE711", "", Close, "Vazgeç");
        no.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(no);
        row.Children.Add(Ui.Button(rename ? "\uE73E" : "\uE710", "", Done, rename ? "Kaydet" : "Ekle"));
        Add(row, 18);
        Content = Ui.Card(body, 20);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            if (e.Key == Key.Enter) Done();
        };
        Loaded += (_, _) =>
        {
            Activate();
            (rename ? name : address).Focus();
            name.SelectAll();
        };
    }

    public static Entry? From(string text, string title = "")
    {
        text = text.Trim();
        if (text.Length == 0) return null;
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || (!u.Host.Contains('.') && u.Host != "localhost")) return null;
        var host = u.Host.StartsWith("www.") ? u.Host[4..] : u.Host;
        return new Entry { Kind = Kind.Site, Name = title.Trim().Length > 0 ? title.Trim() : host, Path = u.AbsoluteUri };
    }

    private void Done()
    {
        if (rename)
        {
            Label = name.Text.Trim();
            Close();
            return;
        }
        Result = From(address.Text, name.Text);
        if (Result != null) Close();
        else field.BorderBrush = Ui.Paint("#FF6B6B");
    }

    private static TextBox Line() => new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.Text, CaretBrush = Ui.Text, FontFamily = Ui.Font, FontSize = 14.5 };

    private static Border Field(TextBox box) => new() { Child = box, Background = Ui.Hover, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 8, 9, 8) };
}
