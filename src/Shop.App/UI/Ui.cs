using Microsoft.Maui.Controls.Shapes;

using Shop.App.Data;

namespace Shop.App.UI;

public record RowData(string Title, string Sub, string Right, string? Badge = null, bool Warn = false)
{
    /// <summary>Page to open when the row is tapped (optional).</summary>
    public Func<Page>? Open { get; init; }
}

/// <summary>Colours and small building blocks so every screen looks the same.</summary>
public static class Ui
{
    // ---- Colours: "Sky blue" light theme (approved 2 Dec 2026). Change colours only here.
    public static readonly Color Brand = Color.FromArgb("#1E6FD9");        // buttons, top bar, highlights
    public static readonly Color OnBrand = Colors.White;                    // text on Brand
    public static readonly Color PrimarySoft = Color.FromArgb("#EAF2FB");  // light blue fill
    public static readonly Color BrandSoftBar = Color.FromArgb("#A9C8EE"); // chart bars
    public static readonly Color Ink = Color.FromArgb("#13263F");          // main text
    public static readonly Color Muted = Color.FromArgb("#56697F");        // small / secondary text
    public static readonly Color Placeholder = Color.FromArgb("#8A9AB0");
    public static readonly Color Bg = Color.FromArgb("#F5F8FC");           // page background
    public static readonly Color Surface = Colors.White;                    // cards, inputs
    public static readonly Color Line = Color.FromArgb("#DCE6F2");         // card borders
    public static readonly Color ChipBg = Color.FromArgb("#EEF3F9");
    public static readonly Color ChipInk = Color.FromArgb("#3B5675");
    public static readonly Color WarnBg = Color.FromArgb("#FDF0E1");
    public static readonly Color WarnInk = Color.FromArgb("#9A4A06");
    public static readonly Color LogoAccent = Color.FromArgb("#F2B544");
    public static readonly Color Danger = Color.FromArgb("#C62828");
    // Side menu (light)
    public static readonly Color Side = Color.FromArgb("#EAF2FB");
    public static readonly Color SideLine = Color.FromArgb("#D6E4F5");
    public static readonly Color SideActive = Brand;
    public static readonly Color SideActiveText = Colors.White;
    public static readonly Color SideTitle = Color.FromArgb("#0C447C");
    public static readonly Color SideText = Color.FromArgb("#3B5675");
    public static readonly Color SideHead = Color.FromArgb("#7A8FA8");

    // ---- Sizes (compact, so more rows fit on the screen)
    public const double ButtonHeight = 42;
    public const double MenuItemHeight = 34;

    public static Label H1(string text) => new() { Text = text, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Ink };
    public static Label H2(string text) => new() { Text = text, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ink, Margin = new Thickness(0, 6, 0, 0) };
    public static Label Body(string text) => new() { Text = text, FontSize = 14, TextColor = Ink };
    public static Label Small(string text) => new() { Text = text, FontSize = 12, TextColor = Muted };

    public static Border Card(View content, Color? bg = null, double padding = 12) => Card(content, bg, new Thickness(padding));

    public static Border Card(View content, Color? bg, Thickness padding) => new()
    {
        Stroke = bg == null ? Line : bg,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 10 },
        BackgroundColor = bg ?? Surface,
        Padding = padding,
        Content = content
    };

    public static Button Primary(string text, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text, BackgroundColor = Brand, TextColor = OnBrand, FontAttributes = FontAttributes.Bold,
            CornerRadius = 10, HeightRequest = ButtonHeight, Padding = new Thickness(14, 0)
        };
        b.Clicked += onClick;
        return b;
    }

    public static Button Secondary(string text, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text, BackgroundColor = Surface, TextColor = Brand, FontAttributes = FontAttributes.Bold,
            BorderColor = Brand, BorderWidth = 1.2, CornerRadius = 10, HeightRequest = ButtonHeight, Padding = new Thickness(14, 0)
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
            BackgroundColor = warn ? WarnBg : ChipBg,
            Padding = new Thickness(6, 1),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = text, FontSize = 11, FontAttributes = FontAttributes.Bold, TextColor = warn ? WarnInk : ChipInk, MaxLines = 1 }
        };
    }

    /// <summary>
    /// A compact list row: title + subtitle on the left (one line each, cut with "…"),
    /// amount and optional badge on the right. Desktop: subtitle sits beside the title.
    /// </summary>
    public static View Row(RowData r, Action? onTap = null)
    {
        var title = new Label
        {
            Text = r.Title, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Ink,
            MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center
        };
        Label? sub = string.IsNullOrEmpty(r.Sub) ? null : new Label
        {
            Text = r.Sub, FontSize = 12, TextColor = Muted,
            MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center
        };

        var right = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.End };
        if (r.Badge != null) right.Add(Badge(r.Badge, r.Warn));
        if (!string.IsNullOrEmpty(r.Right))
            right.Add(new Label { Text = r.Right, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Ink, MaxLines = 1, VerticalOptions = LayoutOptions.Center });

        var grid = new Grid { ColumnSpacing = 10 };
        if (IsDesktop && sub != null)
        {
            // One line on desktop: title | subtitle | amount
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(2, GridUnitType.Star)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.Add(title, 0, 0);
            grid.Add(sub, 1, 0);
            grid.Add(right, 2, 0);
        }
        else
        {
            var left = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
            left.Add(title);
            if (sub != null) left.Add(sub);
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.Add(left, 0, 0);
            grid.Add(right, 1, 0);
        }

        var card = Card(grid, null, new Thickness(12, 7));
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
        var s = new VerticalStackLayout { Spacing = 2 };
        s.Add(Small(label));
        s.Add(new Label { Text = value, FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        return Card(s, null, new Thickness(12, 8));
    }

    /// <summary>True on the Windows desktop app.</summary>
    public static bool IsDesktop => DeviceInfo.Idiom == DeviceIdiom.Desktop;

    /// <summary>Two-column grid that places children in order.</summary>
    public static Grid TwoCol(params View[] views) => Columns(2, views);

    /// <summary>Stat tiles / quick buttons: 2 per row on phone, 4 per row on desktop.</summary>
    public static Grid Tiles(params View[] views) => Columns(IsDesktop ? 4 : 2, views);

    public static Grid Columns(int cols, View[] views)
    {
        var g = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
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
        FontSize = 14,
        TextColor = Ink,
        PlaceholderColor = Placeholder,
        BackgroundColor = Surface,
        MinimumHeightRequest = 36
    };

    /// <summary>A drop-down list in the theme colours.</summary>
    public static Picker Picker(string title) => new() { Title = title, TextColor = Ink, BackgroundColor = Surface, FontSize = 14 };

    public static View Field(string label, View input)
    {
        var s = new VerticalStackLayout { Spacing = 2 };
        s.Add(new Label { Text = label, FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        s.Add(Card(input, null, new Thickness(6, 0)));
        return s;
    }

    /// <summary>Mock shop logo: a rounded badge with a cart mark and the shop's initials.</summary>
    public static View Logo(double size, bool onDark)
    {
        var inner = new VerticalStackLayout { Spacing = 0, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        inner.Add(new Label
        {
            Text = AppSettings.LogoInitials, FontSize = size * 0.36, FontAttributes = FontAttributes.Bold,
            TextColor = onDark ? Brand : OnBrand, HorizontalTextAlignment = TextAlignment.Center
        });
        inner.Add(new BoxView
        {
            HeightRequest = Math.Max(2, size * 0.05), WidthRequest = size * 0.42, CornerRadius = 2,
            Color = LogoAccent, HorizontalOptions = LayoutOptions.Center
        });
        return new Border
        {
            WidthRequest = size, HeightRequest = size,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = size * 0.28 },
            BackgroundColor = onDark ? Surface : Brand,
            Content = inner
        };
    }

}
