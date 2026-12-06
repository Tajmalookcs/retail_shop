using QRCoder;
using Shop.App.Data;
using Shop.App.Export;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

/// <summary>Shows one bill as it will be printed / shared.</summary>
public class InvoicePage : BasePage
{
    private readonly Guid _saleId;

    public InvoicePage(Guid saleId) : base("Invoice")
    {
        _saleId = saleId;
    }

    protected override void Build()
    {
        var b = GetSale(_saleId);
        if (b == null) { Add(Ui.Small("Invoice not found.")); return; }
        Title = $"Invoice {b.InvoiceNo}";
        bool showTax = AppSettings.FbrOn || b.FbrStatus.Length > 0;

        var paper = new VerticalStackLayout { Spacing = 8 };

        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        head.Add(Ui.Logo(48, onDark: false), 0, 0);
        var shop = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        shop.Add(Ui.H2(AppSettings.ShopName));
        var contact = string.Join(" · ", new[] { AppSettings.Address, AppSettings.Phone }.Where(x => x.Length > 0));
        if (contact.Length > 0) shop.Add(Ui.Small(contact));
        if (AppSettings.Ntn.Length > 0)
            shop.Add(Ui.Small($"NTN {AppSettings.Ntn}" + (AppSettings.Strn.Length > 0 ? $" · STRN {AppSettings.Strn}" : "")));
        head.Add(shop, 1, 0);
        paper.Add(head);
        paper.Add(Line());

        paper.Add(KeyValue("Invoice", b.InvoiceNo, bold: true));
        paper.Add(KeyValue("Date", b.SaleDate.ToString("d MMM yyyy, h:mm tt")));
        paper.Add(KeyValue("Customer", b.CustomerName));
        paper.Add(KeyValue("Payment", b.PaymentLabel));
        if (b.CashierName.Length > 0) paper.Add(KeyValue("Cashier", b.CashierName));
        paper.Add(Line());

        paper.Add(TableRow("Item", "Qty", "Rate", "Amount", header: true));
        foreach (var l in b.Items)
        {
            paper.Add(TableRow(l.ProductName, l.Quantity.ToString("0.##"), l.UnitPrice.ToString("N0"), l.LineTotal.ToString("N0")));
            if (showTax)
                paper.Add(Ui.Small($"HS {l.HsCode} · Tax {l.TaxRate:0.##}% {Rs(l.SalesTax)}"));
        }
        paper.Add(Line());

        paper.Add(KeyValue("Subtotal", Rs(b.Subtotal)));
        if (b.Discount > 0) paper.Add(KeyValue("Discount", "-" + Rs(b.Discount)));
        if (showTax)
        {
            paper.Add(KeyValue("Value excl. sales tax", Rs(b.ValueExclTax)));
            paper.Add(KeyValue("Sales tax", Rs(b.SalesTax)));
        }
        paper.Add(KeyValue("Total", Rs(b.Total), bold: true, big: true));
        if (b.PaymentKind == PaymentKinds.Udhaar) paper.Add(KeyValue("Added to udhaar", Rs(b.Total)));

        if (!string.IsNullOrEmpty(b.FbrInvoiceNo)) paper.Add(FbrBlock(b.FbrInvoiceNo));
        else if (b.FbrStatus.Length > 0) paper.Add(Ui.Small($"FBR: {b.FbrStatus}"));

        paper.Add(new Label { Text = AppSettings.ReceiptFooter, FontSize = 13, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });

        Add(Ui.Card(paper, Colors.White, 18));
        Add(Ui.TwoCol(
            Ui.Secondary(DeviceInfo.Platform == DevicePlatform.WinUI ? "Open PDF" : "Share PDF", async (_, _) =>
            {
                try { await Documents.DeliverAsync($"Invoice {b.InvoiceNo}.pdf", Documents.ReceiptPdf(b), $"Invoice {b.InvoiceNo}"); }
                catch (Exception ex) { await Info("Could not make the PDF: " + ex.Message); }
            }),
            Ui.Primary("Print", async (_, _) => await PrintReceipt(this, b))));
        if (!ReceiptPrinter.IsSet)
            Add(Ui.Small("No receipt printer chosen yet (Settings → Receipt printer). Print opens the receipt as a PDF instead."));
    }

    /// <summary>Prints on the thermal printer, or (no printer chosen) opens the receipt PDF.</summary>
    public static async Task PrintReceipt(Page page, Sale sale)
    {
        try
        {
            if (ReceiptPrinter.IsSet)
                await ReceiptPrinter.PrintAsync(EscPos.Receipt(sale, AppSettings.PaperWidth));
            else
                await Documents.DeliverAsync($"Invoice {sale.InvoiceNo}.pdf", Documents.ReceiptPdf(sale), $"Invoice {sale.InvoiceNo}");
        }
        catch (Exception ex)
        {
            await page.DisplayAlert("Print", "Printing failed: " + ex.Message, "OK");
        }
    }

    private static BoxView Line() => new() { HeightRequest = 1, Color = Ui.Line };

    /// <summary>FBR logo, QR code (made from the FBR invoice number) and the number itself.</summary>
    private static View FbrBlock(string fbrNo)
    {
        var block = new VerticalStackLayout { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        block.Add(Line());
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

/// <summary>All invoices, newest first, filterable by period and payment.</summary>
public class InvoicesPage : BasePage
{
    private string _period = "Today";
    private string _payment = "All";
    private string _search = "";

    public InvoicesPage() : base("Invoices") { }

    protected override void Build()
    {
        Add(Ui.H1("Invoices"));
        Add(Chips(Periods, _period, p => { _period = p; Rebuild(); }));

        var sales = Sales(PeriodStart(_period));
        var payments = new[] { "All" }.Concat(sales.Select(s => s.PaymentLabel).Distinct().OrderBy(x => x)).ToArray();
        if (!payments.Contains(_payment)) _payment = "All";
        Add(Chips(payments, _payment, p => { _payment = p; Rebuild(); }));

        var search = Ui.Input("Search bill no. or customer, then press Enter");
        search.Text = _search;
        search.Completed += (_, _) => { _search = search.Text ?? ""; Rebuild(); };
        Add(Ui.SearchBox(search));

        var list = sales
            .Where(s => _payment == "All" || s.PaymentLabel == _payment)
            .Where(s => _search.Length == 0 || s.InvoiceNo.Contains(_search, StringComparison.OrdinalIgnoreCase) || s.CustomerName.Contains(_search, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Add(Ui.Small($"{list.Count} invoices · {Rs(list.Sum(s => s.Total))}"));
        if (list.Count == 0) Add(Ui.Small("No invoices in this period."));
        foreach (var s in list.Take(200))
        {
            var id = s.Id;
            Add(Ui.Row(new RowData(s.InvoiceNo, $"{s.SaleDate:d MMM, h:mm tt} · {s.CustomerName}", Rs(s.Total), s.PaymentLabel, s.PaymentKind == PaymentKinds.Udhaar),
                () => Go(new InvoicePage(id))));
        }
        if (list.Count > 200) Add(Ui.Small("Showing latest 200."));
    }

    private void Rebuild()
    {
        ClearPage();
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
                // Spatial UI: the chosen chip is a white pill, the others are see-through outlines.
                BackgroundColor = item == selected ? Colors.White : Colors.Transparent,
                TextColor = item == selected ? Ui.Ink : Ui.Muted,
                FontFamily = item == selected ? Ui.FontStrong : Ui.Font,
                BorderColor = item == selected ? Colors.White : Ui.WellStroke, BorderWidth = 1
            };
            b.Clicked += (_, _) => onPick(item);
            row.Add(b);
        }
        return new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row };
    }
}
