using System.Text;
using Shop.App.Data;
using Shop.Core.Models;

namespace Shop.App.Export;

/// <summary>Builds ESC/POS commands understood by almost all thermal receipt printers.</summary>
public sealed class EscPos
{
    private readonly List<byte> _b = new();
    public int Columns { get; }

    public EscPos(int paperMm)
    {
        Columns = paperMm <= 58 ? 32 : 48;
        Raw(0x1B, 0x40); // initialise
    }

    public EscPos Raw(params byte[] bytes) { _b.AddRange(bytes); return this; }

    /// <summary>Thermal printers use a simple code page; keep to plain ASCII.</summary>
    private static string Ascii(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
            sb.Append(c switch
            {
                '–' or '—' or '−' => '-',
                '·' or '•' => '.',
                '×' => 'x',
                '…' => '.',
                '’' or '‘' => '\'',
                '“' or '”' => '"',
                _ when c >= 32 && c < 127 => c,
                _ => '?'
            });
        return sb.ToString();
    }

    public EscPos Text(string s) { _b.AddRange(Encoding.ASCII.GetBytes(Ascii(s))); return this; }
    public EscPos Line(string s = "") => Text(s).Raw(0x0A);
    public EscPos Center() => Raw(0x1B, 0x61, 1);
    public EscPos Left() => Raw(0x1B, 0x61, 0);
    public EscPos Bold(bool on) => Raw(0x1B, 0x45, (byte)(on ? 1 : 0));
    public EscPos Big(bool on) => Raw(0x1D, 0x21, (byte)(on ? 0x11 : 0x00));
    public EscPos Rule() => Line(new string('-', Columns));

    /// <summary>Left text and right text on one line.</summary>
    public EscPos Pair(string left, string right, int columns = 0)
    {
        var cols = columns > 0 ? columns : Columns;
        left = Ascii(left);
        right = Ascii(right);
        if (left.Length + right.Length + 1 > cols) left = left[..Math.Max(0, cols - right.Length - 1)];
        return Line(left + new string(' ', cols - left.Length - right.Length) + right);
    }

    public EscPos Wrap(string s)
    {
        s = Ascii(s);
        while (s.Length > Columns) { Line(s[..Columns]); s = s[Columns..]; }
        return Line(s);
    }

    /// <summary>Prints a QR code using the printer's built-in QR command.</summary>
    public EscPos Qr(string data, byte moduleSize = 6)
    {
        var d = Encoding.ASCII.GetBytes(data);
        int len = d.Length + 3;
        Raw(0x1D, 0x28, 0x6B, 0x04, 0x00, 0x31, 0x41, 0x32, 0x00);   // model 2
        Raw(0x1D, 0x28, 0x6B, 0x03, 0x00, 0x31, 0x43, moduleSize);   // size
        Raw(0x1D, 0x28, 0x6B, 0x03, 0x00, 0x31, 0x45, 0x31);         // error correction M
        Raw(0x1D, 0x28, 0x6B, (byte)(len % 256), (byte)(len / 256), 0x31, 0x50, 0x30);
        _b.AddRange(d);
        return Raw(0x1D, 0x28, 0x6B, 0x03, 0x00, 0x31, 0x51, 0x30); // print
    }

    /// <summary>Prints a 1-bit raster image (GS v 0). Rows of widthBytes bytes, top to bottom.</summary>
    public EscPos Raster(byte[] bits, int widthBytes, int height)
    {
        Raw(0x1D, 0x76, 0x30, 0x00, (byte)(widthBytes % 256), (byte)(widthBytes / 256), (byte)(height % 256), (byte)(height / 256));
        _b.AddRange(bits);
        return this;
    }

    public EscPos FeedAndCut() => Raw(0x0A, 0x0A, 0x0A).Raw(0x1D, 0x56, 0x42, 0x00);

    public byte[] ToArray() => _b.ToArray();

    // ------------------------------------------------------------------ Receipt layout

    public static byte[] Receipt(Sale sale, int paperMm)
    {
        var p = new EscPos(paperMm);
        bool fbr = !string.IsNullOrEmpty(sale.FbrInvoiceNo);
        string M(decimal v) => v.ToString("N0");

        p.Center().Bold(true).Big(true).Wrap(AppSettings.ShopName).Big(false).Bold(false);
        if (AppSettings.Address.Length > 0) p.Wrap(AppSettings.Address);
        if (AppSettings.Phone.Length > 0) p.Line(AppSettings.Phone);
        if (AppSettings.Ntn.Length > 0) p.Line($"NTN {AppSettings.Ntn}");
        if (AppSettings.Strn.Length > 0) p.Line($"STRN {AppSettings.Strn}");
        p.Left().Rule();

        p.Bold(true).Pair("Invoice", sale.InvoiceNo).Bold(false);
        p.Pair("Date", sale.SaleDate.ToString("dd-MM-yyyy hh:mm tt"));
        p.Pair("Customer", sale.CustomerName);
        p.Pair("Payment", sale.PaymentLabel);
        if (sale.CashierName.Length > 0) p.Pair("Cashier", sale.CashierName);
        p.Rule();

        foreach (var i in sale.Items)
        {
            p.Wrap(i.ProductName);
            p.Pair($"  {i.Quantity:0.##} x {M(i.UnitPrice)}" + (fbr ? $"  {i.TaxRate:0.##}%" : ""), M(i.LineTotal));
        }
        p.Rule();

        p.Pair("Subtotal", M(sale.Subtotal));
        if (sale.Discount > 0) p.Pair("Discount", "-" + M(sale.Discount));
        if (fbr || sale.FbrStatus.Length > 0)
        {
            p.Pair("Value excl. sales tax", M(sale.ValueExclTax));
            p.Pair("Sales tax", M(sale.SalesTax));
        }
        p.Bold(true).Big(true).Pair("TOTAL", M(sale.Total), p.Columns / 2).Big(false).Bold(false);

        if (fbr)
        {
            p.Rule().Center();
            p.Raster(Documents.Embedded("fbr_logo_escpos.bin"), 24, 175);
            p.Line();
            p.Qr(sale.FbrInvoiceNo!);
            p.Line("FBR Invoice No.");
            p.Bold(true).Wrap(sale.FbrInvoiceNo!).Bold(false);
        }

        p.Center().Line().Wrap(AppSettings.ReceiptFooter);
        return p.FeedAndCut().ToArray();
    }

    public static byte[] TestPage(int paperMm)
    {
        var p = new EscPos(paperMm);
        p.Center().Bold(true).Big(true).Line("TEST PRINT").Big(false).Bold(false);
        p.Line(AppSettings.ShopName);
        p.Line(DateTime.Now.ToString("dd-MM-yyyy hh:mm tt"));
        p.Left().Rule();
        p.Pair("Paper width", $"{paperMm} mm ({p.Columns} chars)");
        p.Line(new string('0', p.Columns));
        p.Center().Qr("Retail Shop test");
        p.Line("If this looks right, the printer is ready.");
        return p.FeedAndCut().ToArray();
    }
}
