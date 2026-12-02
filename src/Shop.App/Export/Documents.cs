using System.Reflection;
using QRCoder;
using Shop.App.Data;
using Shop.Core.Models;

namespace Shop.App.Export;

/// <summary>Builds the PDF and Excel files (receipt, reports) and hands them to the user.</summary>
public static class Documents
{
    public static byte[] Embedded(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                      ?? throw new InvalidOperationException($"Missing resource {name}");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    internal static List<IReadOnlyList<bool>> QrModules(string text)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        // ModuleMatrix includes a 4-module quiet zone on each side.
        return data.ModuleMatrix.Select(row => (IReadOnlyList<bool>)row.Cast<bool>().ToList()).ToList();
    }

    private static string Money(decimal v) => v.ToString("N0");

    // ------------------------------------------------------------------ Receipt (80 mm wide PDF)

    public static byte[] ReceiptPdf(Sale sale)
    {
        const double W = 226.8; // 80 mm
        const double M = 12;
        var doc = new PdfDoc();
        bool fbr = !string.IsNullOrEmpty(sale.FbrInvoiceNo);
        if (fbr) doc.SetJpeg(Embedded("fbr_logo.jpg"), 231, 210);
        var p = doc.AddPage(W, 2000);
        double y = M;
        double right = W - M;

        void Center(string t, double size, bool bold = false) { p.Text(W / 2, y, PdfDoc.Fit(t, W - 2 * M, size, bold), size, bold, TextAlign.Center); y += size + 4; }
        void Pair(string a, string b, double size = 8, bool bold = false)
        {
            p.Text(M, y, PdfDoc.Fit(a, W * 0.55, size, bold), size, bold);
            p.Text(right, y, b, size, bold, TextAlign.Right);
            y += size + 4;
        }
        void Rule() { p.Line(M, y, right, y, 0.5, 0.6); y += 5; }

        Center(AppSettings.ShopName, 13, true);
        if (AppSettings.Address.Length > 0) Center(AppSettings.Address, 7.5);
        if (AppSettings.Phone.Length > 0) Center(AppSettings.Phone, 7.5);
        if (AppSettings.Ntn.Length > 0) Center($"NTN {AppSettings.Ntn}" + (AppSettings.Strn.Length > 0 ? $"  STRN {AppSettings.Strn}" : ""), 7.5);
        y += 2; Rule();

        Pair("Invoice", sale.InvoiceNo, 8, true);
        Pair("Date", sale.SaleDate.ToString("d MMM yyyy h:mm tt"));
        Pair("Customer", sale.CustomerName);
        Pair("Payment", sale.PaymentLabel);
        if (sale.CashierName.Length > 0) Pair("Cashier", sale.CashierName);
        Rule();

        p.Text(M, y, "Item", 7.5, true);
        p.Text(right - 95, y, "Qty", 7.5, true, TextAlign.Right);
        p.Text(right - 50, y, "Rate", 7.5, true, TextAlign.Right);
        p.Text(right, y, "Amount", 7.5, true, TextAlign.Right);
        y += 12;
        foreach (var i in sale.Items)
        {
            p.Text(M, y, PdfDoc.Fit(i.ProductName, W - 2 * M, 8.5), 8.5);
            y += 11;
            p.Text(right - 95, y, i.Quantity.ToString("0.##"), 8, false, TextAlign.Right);
            p.Text(right - 50, y, Money(i.UnitPrice), 8, false, TextAlign.Right);
            p.Text(right, y, Money(i.LineTotal), 8, false, TextAlign.Right);
            if (fbr) p.Text(M, y, $"HS {i.HsCode} {i.TaxRate:0.##}%", 6.5, false, TextAlign.Left, 0.35);
            y += 12;
        }
        Rule();

        Pair("Subtotal", Money(sale.Subtotal));
        if (sale.Discount > 0) Pair("Discount", "-" + Money(sale.Discount));
        if (fbr || sale.FbrStatus.Length > 0)
        {
            Pair("Value excl. sales tax", Money(sale.ValueExclTax));
            Pair("Sales tax", Money(sale.SalesTax));
        }
        y += 2;
        Pair("TOTAL  Rs", Money(sale.Total), 12, true);

        if (fbr)
        {
            y += 4; Rule();
            p.Image(M, y, 52, 47);
            p.Qr(QrModules(sale.FbrInvoiceNo!), right - 70, y - 4, 70);
            y += 52;
            Center("FBR Invoice No.", 7);
            Center(sale.FbrInvoiceNo!, 8, true);
        }

        y += 6;
        Center(AppSettings.ReceiptFooter, 8);
        p.Height = y + M;
        return doc.Save();
    }

    // ------------------------------------------------------------------ Report (A4 PDF)

    public static byte[] ReportPdf(ReportData r)
    {
        const double W = 595, H = 842, M = 40;
        var doc = new PdfDoc();
        double[] ratio = { 2.6, 1.1, 1.1, 1.2 };
        double tableW = W - 2 * M, total = ratio.Sum();
        var colW = ratio.Select(x => x / total * tableW).ToArray();
        var colX = new double[4];
        colX[0] = M;
        for (int i = 1; i < 4; i++) colX[i] = colX[i - 1] + colW[i - 1];

        PdfPage page = null!;
        double y = 0;

        void Header()
        {
            for (int c = 0; c < 4; c++)
            {
                var t = r.Columns[c];
                if (c == 0) page.Text(colX[0] + 4, y + 5, t, 9, true);
                else page.Text(colX[c] + colW[c] - 4, y + 5, t, 9, true, TextAlign.Right);
            }
            page.Line(M, y + 19, W - M, y + 19, 0.8, 0.3);
            y += 24;
        }

        void NewPage(bool first)
        {
            page = doc.AddPage(W, H);
            y = M;
            if (first)
            {
                page.Text(M, y, AppSettings.ShopName, 16, true);
                page.Text(W - M, y + 3, $"Printed {DateTime.Now:d MMM yyyy h:mm tt}", 8, false, TextAlign.Right, 0.4);
                y += 24;
                page.Text(M, y, r.Title, 13, true);
                y += 18;
                page.Text(M, y, r.Subtitle, 9, false, TextAlign.Left, 0.35);
                y += 20;

                // Summary boxes, 4 per row
                double bw = (W - 2 * M - 3 * 8) / 4;
                for (int i = 0; i < r.Summary.Count; i++)
                {
                    if (i > 0 && i % 4 == 0) y += 46;
                    double bx = M + (i % 4) * (bw + 8);
                    page.Box(bx, y, bw, 40, 0.95);
                    page.Text(bx + 6, y + 6, PdfDoc.Fit(r.Summary[i].Label, bw - 12, 8), 8, false, TextAlign.Left, 0.35);
                    page.Text(bx + 6, y + 20, PdfDoc.Fit(r.Summary[i].Value, bw - 12, 11, true), 11, true);
                }
                if (r.Summary.Count > 0) y += 56;
            }
            else
            {
                page.Text(M, y, $"{r.Title} (continued)", 10, true);
                y += 20;
            }
            Header();
        }

        NewPage(first: true);
        if (r.Rows.Count == 0) page.Text(M, y, "No data for this period.", 9, false, TextAlign.Left, 0.4);

        foreach (var row in r.Rows)
        {
            var lines = row.Select(cell => cell.Split('\n')).ToArray();
            int n = lines.Max(l => l.Length);
            double rowH = n * 12 + 8;
            if (y + rowH > H - M - 20) NewPage(first: false);
            for (int c = 0; c < 4; c++)
                for (int k = 0; k < lines[c].Length; k++)
                {
                    bool sub = k > 0;
                    var size = sub ? 8 : 9;
                    var text = PdfDoc.Fit(lines[c][k], colW[c] - 8, size);
                    if (c == 0) page.Text(colX[0] + 4, y + 4 + k * 12, text, size, false, TextAlign.Left, sub ? 0.4 : 0);
                    else page.Text(colX[c] + colW[c] - 4, y + 4 + k * 12, text, size, false, TextAlign.Right, sub ? 0.4 : 0);
                }
            y += rowH;
            page.Line(M, y, W - M, y, 0.4, 0.85);
        }

        for (int i = 0; i < doc.Pages.Count; i++)
            doc.Pages[i].Text(W / 2, H - 28, $"Page {i + 1} of {doc.Pages.Count}", 8, false, TextAlign.Center, 0.5);

        return doc.Save();
    }

    // ------------------------------------------------------------------ Report (Excel)

    public static byte[] ReportXlsx(ReportData r)
    {
        var rows = new List<IReadOnlyList<XlsxWriter.Cell>>
        {
            new[] { new XlsxWriter.Cell(AppSettings.ShopName, true) },
            new[] { new XlsxWriter.Cell(r.Title, true) },
            new[] { new XlsxWriter.Cell(r.Subtitle) },
            Array.Empty<XlsxWriter.Cell>()
        };
        foreach (var (label, value) in r.Summary)
            rows.Add(new[] { new XlsxWriter.Cell(label), new XlsxWriter.Cell(value.Replace("Rs ", "")) });
        if (r.Summary.Count > 0) rows.Add(Array.Empty<XlsxWriter.Cell>());
        rows.Add(r.Columns.Select(c => new XlsxWriter.Cell(c, true)).ToArray());
        foreach (var row in r.Rows)
            rows.Add(row.Select(c => new XlsxWriter.Cell(c)).ToArray());
        return XlsxWriter.Write(r.Title, rows, new double[] { 42, 18, 16, 16 });
    }

    // ------------------------------------------------------------------ Hand the file to the user

    /// <summary>
    /// Desktop: saves into Documents\RetailShop and opens it.
    /// Phone: opens the share sheet (WhatsApp, Drive, print…).
    /// </summary>
    public static async Task DeliverAsync(string fileName, byte[] bytes, string title)
    {
        foreach (var ch in Path.GetInvalidFileNameChars()) fileName = fileName.Replace(ch, '-');
        if (DeviceInfo.Platform == DevicePlatform.WinUI)
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RetailShop");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, fileName);
            await File.WriteAllBytesAsync(path, bytes);
            await Launcher.Default.OpenAsync(new OpenFileRequest(title, new ReadOnlyFile(path)));
        }
        else
        {
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            await File.WriteAllBytesAsync(path, bytes);
            await Share.Default.RequestAsync(new ShareFileRequest { Title = title, File = new ShareFile(path) });
        }
    }
}
