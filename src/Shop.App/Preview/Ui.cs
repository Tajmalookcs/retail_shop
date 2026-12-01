using Microsoft.Maui.Controls.Shapes;

namespace Shop.App.Preview;

public record RowData(string Title, string Sub, string Right, string? Badge = null, bool Warn = false);

/// <summary>Colours and small building blocks so every screen looks the same.</summary>
public static class Ui
{
    public static readonly Color Brand = Color.FromArgb("#0F6B4F");
    public static readonly Color PrimarySoft = Color.FromArgb("#E6F2EC");
    public static readonly Color Ink = Color.FromArgb("#1B1F1D");
    public static readonly Color Muted = Color.FromArgb("#5B635E");
    public static readonly Color Bg = Color.FromArgb("#F4F5F2");
    public static readonly Color Line = Color.FromArgb("#E3E6E1");
    public static readonly Color WarnBg = Color.FromArgb("#FDF0E1");
    public static readonly Color WarnInk = Color.FromArgb("#9A4A06");
    public static readonly Color Side = Color.FromArgb("#12261F");
    public static readonly Color SideActive = Color.FromArgb("#1F4A3B");
    public static readonly Color SideText = Color.FromArgb("#C9D6D0");
    public static readonly Color SideHead = Color.FromArgb("#8FA79C");

    public static Label H1(string text) => new() { Text = text, FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Ink };
    public static Label H2(string text) => new() { Text = text, FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Ink };
    public static Label Body(string text) => new() { Text = text, FontSize = 14, TextColor = Ink };
    public static Label Small(string text) => new() { Text = text, FontSize = 12, TextColor = Muted };

    public static Border Card(View content, Color? bg = null, double padding = 14) => new()
    {
        Stroke = bg == null ? Line : bg,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 14 },
        BackgroundColor = bg ?? Colors.White,
        Padding = padding,
        Content = content
    };

    public static Button Primary(string text, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text, BackgroundColor = Brand, TextColor = Colors.White, FontAttributes = FontAttributes.Bold,
            CornerRadius = 12, HeightRequest = 50
        };
        b.Clicked += onClick;
        return b;
    }

    public static Button Secondary(string text, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text, BackgroundColor = Colors.White, TextColor = Brand, FontAttributes = FontAttributes.Bold,
            BorderColor = Brand, BorderWidth = 1.5, CornerRadius = 12, HeightRequest = 50
        };
        b.Clicked += onClick;
        return b;
    }

    public static View Badge(string text, bool warn)
    {
        return new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            BackgroundColor = warn ? WarnBg : Color.FromArgb("#EEF0EC"),
            Padding = new Thickness(8, 2),
            HorizontalOptions = LayoutOptions.End,
            Content = new Label { Text = text, FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = warn ? WarnInk : Color.FromArgb("#4A524D") }
        };
    }

    /// <summary>A list row: title + subtitle on the left, amount (and optional badge) on the right.</summary>
    public static View Row(RowData r, Action? onTap = null)
    {
        var left = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        left.Add(new Label { Text = r.Title, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        if (!string.IsNullOrEmpty(r.Sub)) left.Add(Small(r.Sub));

        var right = new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.End };
        if (!string.IsNullOrEmpty(r.Right))
            right.Add(new Label { Text = r.Right, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ink, HorizontalTextAlignment = TextAlignment.End });
        if (r.Badge != null) right.Add(Badge(r.Badge, r.Warn));

        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10
        };
        grid.Add(left, 0, 0);
        grid.Add(right, 1, 0);

        var card = Card(grid, padding: 12);
        if (onTap != null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => onTap();
            card.GestureRecognizers.Add(tap);
        }
        return card;
    }

    /// <summary>A small stat tile used on dashboards and reports.</summary>
    public static View Stat(string label, string value)
    {
        var s = new VerticalStackLayout { Spacing = 4 };
        s.Add(Small(label));
        s.Add(new Label { Text = value, FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        return Card(s);
    }

    /// <summary>True on the Windows desktop app.</summary>
    public static bool IsDesktop => DeviceInfo.Idiom == DeviceIdiom.Desktop;

    /// <summary>Two-column grid that places children in order.</summary>
    public static Grid TwoCol(params View[] views) => Columns(2, views);

    /// <summary>Stat tiles / quick buttons: 2 per row on phone, 4 per row on desktop.</summary>
    public static Grid Tiles(params View[] views) => Columns(IsDesktop ? 4 : 2, views);

    public static Grid Columns(int cols, View[] views)
    {
        var g = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < views.Length; i++)
        {
            if (g.RowDefinitions.Count <= i / cols) g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            g.Add(views[i], i % cols, i / cols);
        }
        return g;
    }

    public static Entry Input(string placeholder, Keyboard? keyboard = null) => new()
    {
        Placeholder = placeholder,
        Keyboard = keyboard ?? Keyboard.Text,
        FontSize = 15,
        TextColor = Ink,
        PlaceholderColor = Color.FromArgb("#8A938D"),
        BackgroundColor = Colors.White
    };

    public static View Field(string label, View input)
    {
        var s = new VerticalStackLayout { Spacing = 4 };
        s.Add(new Label { Text = label, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        s.Add(Card(input, padding: 6));
        return s;
    }

    /// <summary>Mock shop logo: a rounded badge with a cart mark and the shop's initials.</summary>
    public static View Logo(double size, bool onDark)
    {
        var inner = new VerticalStackLayout { Spacing = 0, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        inner.Add(new Label
        {
            Text = Store.LogoInitials, FontSize = size * 0.36, FontAttributes = FontAttributes.Bold,
            TextColor = onDark ? Brand : Colors.White, HorizontalTextAlignment = TextAlignment.Center
        });
        inner.Add(new BoxView
        {
            HeightRequest = Math.Max(2, size * 0.05), WidthRequest = size * 0.42, CornerRadius = 2,
            Color = Color.FromArgb("#F2B544"), HorizontalOptions = LayoutOptions.Center
        });
        return new Border
        {
            WidthRequest = size, HeightRequest = size,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = size * 0.28 },
            BackgroundColor = onDark ? Colors.White : Brand,
            Content = inner
        };
    }

    public static Label PreviewNote() => new()
    {
        Text = "Preview — nothing is saved after the app closes.",
        FontSize = 12,
        TextColor = Muted,
        HorizontalTextAlignment = TextAlignment.Center,
        Margin = new Thickness(0, 8, 0, 0)
    };
}
