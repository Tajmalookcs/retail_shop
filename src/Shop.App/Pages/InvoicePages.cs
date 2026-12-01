using QRCoder;
using Shop.App.Preview;

namespace Shop.App.Pages;

/// <summary>Shows one bill as it would be printed / shared.</summary>
public class InvoicePage : BasePage
{
    private readonly PBill _bill;

    public InvoicePage(PBill bill) : base($"Invoice {bill.No}")
    {
        _bill = bill;
    }

    protected override void Build()
    {
        var b = _bill;
        var paper = new VerticalStackLayout { Spacing = 8 };

        // Header: logo + shop
        var head = new HorizontalStackLayout { Spacing = 12 };
        head.Add(Ui.Logo(48, onDark: false));
        var shop = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        shop.Add(Ui.H2(Store.ShopName));
        shop.Add(Ui.Small($"{Store.Address} · {Store.Phone}"));
        if (Store.Ntn.Length > 0) shop.Add(Ui.Small($"NTN {Store.Ntn}" + (Store.Strn.Length > 0 ? $" · STRN {Store.Strn}" : "")));
        head.Add(shop);
        paper.Add(head);
        paper.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });

        paper.Add(KeyValue("Invoice", b.No, bold: true));
        paper.Add(KeyValue("Date", b.Time.ToString("d MMM yyyy, h:mm tt")));
        paper.Add(KeyValue("Customer", b.Customer));
        paper.Add(KeyValue("Payment", b.Payment));
        paper.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });

        // Items table
        paper.Add(TableRow("Item", "Qty", "Rate", "Amount", header: true));
        foreach (var l in b.Lines)
        {
            paper.Add(TableRow(l.Product, l.Qty.ToString("0"), l.Price.ToString("N0"), l.Total.ToString("N0")));
            if (Store.FbrOn)
                paper.Add(Ui.Small($"HS {l.HsCode} · Tax {l.TaxRate:0}% {Store.Rs(l.Tax)}"));
        }
        paper.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });

        paper.Add(KeyValue("Subtotal", Store.Rs(b.Subtotal)));
        if (b.Discount > 0) paper.Add(KeyValue("Discount", "-" + Store.Rs(b.Discount)));
        if (Store.FbrOn)
        {
            paper.Add(KeyValue("Value excl. sales tax", Store.Rs(b.ValueExclTax)));
            paper.Add(KeyValue("Sales tax", Store.Rs(b.SalesTax)));
        }
        paper.Add(KeyValue("Total", Store.Rs(b.Amount), bold: true, big: true));
        if (b.Payment == "Udhaar") paper.Add(KeyValue("Added to udhaar", Store.Rs(b.Amount)));
        if (Store.FbrOn && b.FbrInvoiceNo.Length > 0) paper.Add(FbrBlock(b.FbrInvoiceNo));
        paper.Add(new Label { Text = Store.ReceiptFooter, FontSize = 13, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });

        Add(Ui.Card(paper, padding: 18));
        Add(Ui.TwoCol(
            Ui.Secondary("Share PDF", async (_, _) => await Info("Would create a PDF of this invoice to share on WhatsApp. (Preview)")),
            Ui.Primary("Print", async (_, _) => await Info("Would print on the thermal printer. (Preview)"))));
        Add(Ui.PreviewNote());
    }

    /// <summary>FBR logo, QR code (made from the FBR invoice number) and the number itself.</summary>
    private static View FbrBlock(string fbrNo)
    {
        var block = new VerticalStackLayout { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        block.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });
        var row = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12 };
        row.Add(new Image { Source = "fbr_logo.png", WidthRequest = 70, HeightRequest = 64, Aspect = Aspect.AspectFit }, 0, 0);
        var text = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        text.Add(Ui.Small("FBR invoice no."));
        text.Add(new Label { Text = fbrNo, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
        row.Add(text, 1, 0);
        row.Add(new Image { Source = QrImage(fbrNo), WidthRequest = 84, HeightRequest = 84 }, 2, 0);
        block.Add(row);
        return block;
    }

    private static ImageSource QrImage(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8);
        return ImageSource.FromStream(() => new MemoryStream(png));
    }

    private static View KeyValue(string key, string value, bool bold = false, bool big = false)
    {
        var g = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        g.Add(new Label { Text = key, FontSize = big ? 17 : 14, TextColor = Ui.Muted, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None }, 0, 0);
        g.Add(new Label { Text = value, FontSize = big ? 20 : 14, TextColor = Ui.Ink, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, HorizontalTextAlignment = TextAlignment.End }, 1, 0);
        return g;
    }

    /// <summary>Four-column row used by invoices and report tables.</summary>
    public static View TableRow(string a, string b, string c, string d, bool header = false)
    {
        var g = new Grid
        {
            ColumnDefinitions = { new(new GridLength(2.2, GridUnitType.Star)), new(new GridLength(0.7, GridUnitType.Star)), new(GridLength.Star), new(new GridLength(1.2, GridUnitType.Star)) },
            ColumnSpacing = 6
        };
        var color = header ? Ui.Muted : Ui.Ink;
        var size = header ? 12 : 14;
        var attr = header ? FontAttributes.Bold : FontAttributes.None;
        g.Add(new Label { Text = a, FontSize = size, TextColor = color, FontAttributes = attr }, 0, 0);
        g.Add(new Label { Text = b, FontSize = size, TextColor = color, FontAttributes = attr, HorizontalTextAlignment = TextAlignment.End }, 1, 0);
        g.Add(new Label { Text = c, FontSize = size, TextColor = color, FontAttributes = attr, HorizontalTextAlignment = TextAlignment.End }, 2, 0);
        g.Add(new Label { Text = d, FontSize = size, TextColor = color, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.End }, 3, 0);
        return g;
    }
}

/// <summary>All invoices, newest first, filterable by period and payment type.</summary>
public class InvoicesPage : BasePage
{
    private string _period = "Today";
    private string _payment = "All";
    private string _search = "";

    public InvoicesPage() : base("Invoices") { }

    protected override void Build()
    {
        Add(Ui.H1("Invoices"));
        Add(Chips(Store.Periods, _period, p => { _period = p; Rebuild(); }));
        Add(Chips(new[] { "All", "Cash", "Udhaar", "JazzCash" }, _payment, p => { _payment = p; Rebuild(); }));

        var search = Ui.Input("Search bill no. or customer");
        search.Text = _search;
        search.Completed += (_, _) => { _search = search.Text ?? ""; Rebuild(); };
        Add(Ui.Card(search, padding: 6));

        var bills = Store.BillsIn(_period)
            .Where(b => _payment == "All" || b.Payment == _payment)
            .Where(b => _search.Length == 0 || b.No.Contains(_search, StringComparison.OrdinalIgnoreCase) || b.Customer.Contains(_search, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(b => b.Time)
            .ToList();

        Add(Ui.Small($"{bills.Count} invoices · {Store.Rs(bills.Sum(b => b.Amount))}"));
        foreach (var b in bills.Take(100))
        {
            var bill = b;
            Add(Ui.Row(new RowData(b.No, $"{b.Time:d MMM, h:mm tt} · {b.Customer} · {b.Items} items", Store.Rs(b.Amount), b.Payment, b.Payment == "Udhaar"),
                () => Go(new InvoicePage(bill))));
        }
        if (bills.Count > 100) Add(Ui.Small("Showing latest 100."));
    }

    private void Rebuild()
    {
        Stack.Children.Clear();
        Build();
    }

    /// <summary>Row of toggle buttons (e.g. Today / Week / Month).</summary>
    public static View Chips(IEnumerable<string> items, string selected, Action<string> onPick)
    {
        var row = new HorizontalStackLayout { Spacing = 6 };
        foreach (var i in items)
        {
            var item = i;
            var b = new Button
            {
                Text = item, CornerRadius = 18, HeightRequest = 38, Padding = new Thickness(14, 0), FontSize = 13,
                BackgroundColor = item == selected ? Ui.Brand : Colors.White,
                TextColor = item == selected ? Colors.White : Ui.Ink,
                BorderColor = Ui.Line, BorderWidth = 1
            };
            b.Clicked += (_, _) => onPick(item);
            row.Add(b);
        }
        return new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row };
    }
}
