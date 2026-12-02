using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App.Pages;

/// <summary>Base for every screen: light background, scrolling stack, rebuilt each time it appears.</summary>
public abstract class BasePage : ContentPage
{
    protected readonly VerticalStackLayout Stack = new() { Padding = new Thickness(12), Spacing = 6 };

    /// <summary>Widest the content gets on desktop, so lines stay readable.</summary>
    protected virtual double DesktopMaxWidth => 1000;

    protected BasePage(string title)
    {
        Title = title;
        BackgroundColor = Ui.Bg;
        if (Ui.IsDesktop)
        {
            Stack.Padding = new Thickness(24, 16);
            Stack.MaximumWidthRequest = DesktopMaxWidth;
            Stack.HorizontalOptions = LayoutOptions.Fill;
        }
        var scroll = new ScrollView { Content = Stack };
        if (Ui.IsDesktop)
        {
            // Fixed side menu on the left, page on the right.
            var grid = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(240)), new ColumnDefinition(new GridLength(1)), new ColumnDefinition(GridLength.Star) }
            };
            grid.Add(_sideHost, 0, 0);
            grid.Add(new BoxView { Color = Ui.SideLine }, 1, 0); // thin line between menu and page
            grid.Add(scroll, 2, 0);
            Content = grid;
        }
        else
        {
            Content = scroll;
        }
    }

    private readonly ContentView _sideHost = new() { BackgroundColor = Ui.Side };

    /// <summary>Redraws the desktop side menu (active item, shop name, counter mode).</summary>
    public void RefreshSideMenu()
    {
        if (Ui.IsDesktop) _sideHost.Content = AppShell.SideMenu();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            RefreshSideMenu();
            Stack.Children.Clear();
            AddLicenceBanner();
            Build();
        }
        catch (Exception ex)
        {
            // Show the problem on the screen instead of closing the app.
            Log.Error($"Opening {GetType().Name}", ex);
            Stack.Children.Clear();
            Stack.Add(Ui.H2("Something went wrong on this screen"));
            Stack.Add(Ui.Small(ex.Message));
            Stack.Add(Ui.Small($"Details saved in: {Log.FilePath}"));
        }
    }

    protected abstract void Build();

    /// <summary>Trial reminder (Admin) or "trial ended" notice (everyone) at the top of each screen.</summary>
    private void AddLicenceBanner()
    {
        if (this is LicencePage) return;
        string? text = Licence.IsLocked ? Licence.StatusText + " – tap for details" : Auth.IsAdmin ? Licence.Reminder : null;
        if (text == null) return;
        var banner = Ui.Card(new Label { Text = text, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = Licence.IsLocked ? Ui.OnBrand : Ui.WarnInk },
            Licence.IsLocked ? Ui.WarnInk : Ui.WarnBg, 10);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Navigation.PushAsync(new LicencePage());
        banner.GestureRecognizers.Add(tap);
        Stack.Add(banner);
    }

    protected void Add(View v) => Stack.Add(v);

    protected Task Go(Page page) => Navigation.PushAsync(page);

    protected Task Info(string message) => DisplayAlert(Title, message, "OK");
}

public record HubOption(string Title, string Description, Func<Page> Make);

/// <summary>A module page that shows its sub-options (e.g. Products → Add Product, Product List…).</summary>
public class HubPage : BasePage
{
    private readonly string _intro;
    private readonly IReadOnlyList<HubOption> _options;
    private readonly Action<HubPage>? _extra;

    public HubPage(string title, string intro, IReadOnlyList<HubOption> options, Action<HubPage>? extra = null) : base(title)
    {
        _intro = intro;
        _options = options;
        _extra = extra;
    }

    public void AddView(View v) => Add(v);

    protected override void Build()
    {
        Add(Ui.H1(Title));
        Add(Ui.Small(_intro));
        foreach (var o in _options)
        {
            var opt = o;
            Add(Ui.Row(new RowData(opt.Title, opt.Description, "›"), () => Go(opt.Make())));
        }
        _extra?.Invoke(this);
    }
}

/// <summary>A simple list with an optional "Add" button at the top.</summary>
public class ListPage : BasePage
{
    private readonly Func<IEnumerable<RowData>> _rows;
    private readonly string? _addText;
    private readonly Func<Page>? _addPage;
    private readonly Func<string>? _summary;

    public ListPage(string title, Func<IEnumerable<RowData>> rows, string? addText = null, Func<Page>? addPage = null, Func<string>? summary = null) : base(title)
    {
        _rows = rows;
        _addText = addText;
        _addPage = addPage;
        _summary = summary;
    }

    protected override void Build()
    {
        Add(Ui.H1(Title));
        if (_summary != null) Add(Ui.Small(_summary()));
        if (_addText != null && _addPage != null)
            Add(Ui.Primary(_addText, async (_, _) => await Go(_addPage())));

        var rows = _rows().ToList();
        if (rows.Count == 0) Add(Ui.Small("Nothing here yet."));
        foreach (var r in rows)
        {
            var open = r.Open;
            Add(Ui.Row(r, open == null ? null : () => Go(open())));
        }
    }
}

/// <summary>A data-entry form. Fields are kept by key; Save calls the handler and goes back.</summary>
public class FormPage : BasePage
{
    private readonly Action<FormPage> _fields;
    private readonly string _saveText;
    private readonly Func<FormPage, string?> _onSave;
    private readonly Dictionary<string, View> _inputs = new();

    private readonly Func<string?>? _onDelete;

    public FormPage(string title, Action<FormPage> fields, string saveText, Func<FormPage, string?> onSave, Func<string?>? onDelete = null) : base(title)
    {
        _fields = fields;
        _saveText = saveText;
        _onSave = onSave;
        _onDelete = onDelete;
    }

    public void Text(string key, string label, string placeholder = "", Keyboard? keyboard = null, string? value = null)
    {
        var e = Ui.Input(placeholder, keyboard);
        if (value != null) e.Text = value;
        _inputs[key] = e;
        Add(Ui.Field(label, e));
    }

    public void Number(string key, string label, string placeholder = "0") => Text(key, label, placeholder, Keyboard.Numeric);

    public void Password(string key, string label)
    {
        var e = Ui.Input(label);
        e.IsPassword = true;
        _inputs[key] = e;
        Add(Ui.Field(label, e));
    }

    public void Switch(string key, string label, bool value)
    {
        var p = Ui.Picker(label);
        p.Items.Add("Yes");
        p.Items.Add("No");
        p.SelectedIndex = value ? 0 : 1;
        _inputs[key] = p;
        Add(Ui.Field(label, p));
    }

    public void Choice(string key, string label, IEnumerable<string> items, string? selected) =>
        Choice(key, label, items.ToList(), Math.Max(0, items.ToList().IndexOf(selected ?? "")));

    public void Choice(string key, string label, IEnumerable<string> items, int selected = 0)
    {
        var p = Ui.Picker(label);
        foreach (var i in items) p.Items.Add(i);
        if (p.Items.Count > 0) p.SelectedIndex = Math.Min(selected, p.Items.Count - 1);
        _inputs[key] = p;
        Add(Ui.Field(label, p));
    }

    public void Note(string text) => Add(Ui.Small(text));

    public void Section(string title)
    {
        var h = Ui.H2(title);
        h.Margin = new Thickness(0, 6, 0, 0);
        Add(h);
    }

    public string Get(string key) => _inputs.TryGetValue(key, out var v) switch
    {
        true when v is Entry e => e.Text?.Trim() ?? "",
        true when v is Picker p => p.SelectedItem as string ?? "",
        _ => ""
    };

    public decimal Money(string key) => ShopService.ParseMoney(Get(key));

    /// <summary>Position of the chosen item in a Choice list (-1 if none).</summary>
    public int Index(string key) => _inputs.TryGetValue(key, out var v) && v is Picker p ? p.SelectedIndex : -1;

    protected override void Build()
    {
        _inputs.Clear();
        Add(Ui.H1(Title));
        _fields(this);
        Add(Ui.Primary(_saveText, async (_, _) =>
        {
            string? error;
            try { error = _onSave(this); }
            catch (Exception ex) { error = ex.Message; }
            if (error != null)
            {
                await DisplayAlert(Title, error, "OK");
                return;
            }
            await DisplayAlert(Title, "Saved.", "OK");
            if (Navigation.NavigationStack.Count > 1)
            {
                await Navigation.PopAsync();
            }
            else
            {
                // Root screen (e.g. Returns): clear the form for the next entry.
                Stack.Children.Clear();
                Build();
            }
        }));
        if (_onDelete != null)
        {
            Add(Ui.Secondary("Delete", async (_, _) =>
            {
                if (!await DisplayAlert(Title, "Delete this record?", "Delete", "Cancel")) return;
                string? error;
                try { error = _onDelete(); }
                catch (Exception ex) { error = ex.Message; }
                if (error != null) { await DisplayAlert(Title, error, "OK"); return; }
                await Navigation.PopAsync();
            }));
        }
    }

    // Keep typed values when the page re-appears (e.g. after a picker dialog).
    private bool _built;
    protected override void OnAppearing()
    {
        if (_built) return;
        _built = true;
        base.OnAppearing();
    }
}
