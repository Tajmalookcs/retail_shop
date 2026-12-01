using System.Globalization;
using System.Text;

namespace Shop.App.Export;

public enum TextAlign { Left, Center, Right }

/// <summary>
/// A small, dependency-free PDF writer (works the same on Windows and Android).
/// Uses the built-in Helvetica fonts, lines, filled boxes and one JPEG image (the FBR logo).
/// Coordinates are in points (1/72 inch) from the TOP-LEFT of the page.
/// </summary>
public sealed class PdfDoc
{
    private readonly List<PdfPage> _pages = new();
    private byte[]? _jpeg;
    private int _jpegW, _jpegH;

    public PdfPage AddPage(double width, double height)
    {
        var p = new PdfPage(this, width, height);
        _pages.Add(p);
        return p;
    }

    public IReadOnlyList<PdfPage> Pages => _pages;

    /// <summary>Registers the JPEG used by <see cref="PdfPage.Image"/>.</summary>
    public void SetJpeg(byte[] jpeg, int width, int height)
    {
        _jpeg = jpeg;
        _jpegW = width;
        _jpegH = height;
    }

    internal bool HasImage => _jpeg != null;

    // Helvetica character widths (1/1000 em) for characters 32..126.
    private static readonly int[] Widths =
    {
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556,
        278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611,
        278, 278, 278, 469, 556, 333,
        556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500,
        334, 260, 334, 584
    };

    public static double TextWidth(string text, double size, bool bold = false)
    {
        double w = 0;
        foreach (var ch in ToWinAnsi(text))
            w += ch >= 32 && ch <= 126 ? Widths[ch - 32] : 556;
        return w * size / 1000 * (bold ? 1.06 : 1);
    }

    /// <summary>Shortens text with "…" so it fits the width.</summary>
    public static string Fit(string text, double maxWidth, double size, bool bold = false)
    {
        if (TextWidth(text, size, bold) <= maxWidth) return text;
        while (text.Length > 1 && TextWidth(text + "…", size, bold) > maxWidth) text = text[..^1];
        return text + "…";
    }

    /// <summary>Maps text to the PDF WinAnsi character set; anything else becomes '?'.</summary>
    internal static string ToWinAnsi(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            sb.Append(c switch
            {
                '–' => '\u0096', // en dash
                '—' => '\u0097', // em dash
                '•' => '\u0095', // bullet
                '‘' => '\u0091', '’' => '\u0092', '“' => '\u0093', '”' => '\u0094',
                '…' => '\u0085', // ellipsis
                '→' => '>',      // arrow
                '↔' => '-',
                '−' => '-',      // minus sign
                _ when c < 0x80 || (c >= 0xA0 && c <= 0xFF) => c,
                _ => '?'
            });
        }
        return sb.ToString();
    }

    public byte[] Save()
    {
        var objects = new List<string>();
        var binary = new Dictionary<int, byte[]>(); // object index -> raw stream bytes (the JPEG)

        // 1 catalog, 2 pages, 3 font, 4 bold font, [5 image], then page/content pairs.
        objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objects.Add(""); // pages, filled later
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        int imageObj = 0;
        if (_jpeg != null)
        {
            objects.Add($"<< /Type /XObject /Subtype /Image /Width {_jpegW} /Height {_jpegH} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {_jpeg.Length} >>");
            imageObj = objects.Count;
            binary[imageObj] = _jpeg;
        }

        var kids = new List<int>();
        foreach (var page in _pages)
        {
            var content = page.Render();
            objects.Add($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
            int contentObj = objects.Count;
            var resources = "/Font << /F1 3 0 R /F2 4 0 R >>" + (imageObj > 0 ? $" /XObject << /Im1 {imageObj} 0 R >>" : "");
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(page.Width)} {N(page.Height)}] /Resources << {resources} >> /Contents {contentObj} 0 R >>");
            kids.Add(objects.Count);
        }
        objects[1] = $"<< /Type /Pages /Kids [{string.Join(" ", kids.Select(k => $"{k} 0 R"))}] /Count {kids.Count} >>";

        using var ms = new MemoryStream();
        void W(string s) { var b = Encoding.Latin1.GetBytes(s); ms.Write(b, 0, b.Length); }

        W("%PDF-1.4\n%âãÏÓ\n");
        var offsets = new List<long>();
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(ms.Position);
            int num = i + 1;
            if (binary.TryGetValue(num, out var raw))
            {
                W($"{num} 0 obj\n{objects[i]}\nstream\n");
                ms.Write(raw, 0, raw.Length);
                W("\nendstream\nendobj\n");
            }
            else
            {
                W($"{num} 0 obj\n{objects[i]}\nendobj\n");
            }
        }
        long xref = ms.Position;
        W($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) W($"{o:0000000000} 00000 n \n");
        W($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return ms.ToArray();
    }

    internal static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}

public sealed class PdfPage
{
    private readonly PdfDoc _doc;
    private readonly List<Func<double, string>> _ops = new();

    public double Width { get; }
    /// <summary>Can be changed after drawing (e.g. a receipt whose length is known only at the end).</summary>
    public double Height { get; set; }

    internal PdfPage(PdfDoc doc, double width, double height)
    {
        _doc = doc;
        Width = width;
        Height = height;
    }

    private static string Escape(string s) =>
        PdfDoc.ToWinAnsi(s).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    /// <summary>Draws text; y is the top of the text line.</summary>
    public void Text(double x, double y, string text, double size = 10, bool bold = false, TextAlign align = TextAlign.Left, double gray = 0)
    {
        if (string.IsNullOrEmpty(text)) return;
        var w = PdfDoc.TextWidth(text, size, bold);
        var left = align switch { TextAlign.Right => x - w, TextAlign.Center => x - w / 2, _ => x };
        var font = bold ? "F2" : "F1";
        var s = Escape(text);
        _ops.Add(h => $"BT {PdfDoc.N(gray)} g /{font} {PdfDoc.N(size)} Tf {PdfDoc.N(left)} {PdfDoc.N(h - y - size * 0.8)} Td ({s}) Tj ET");
    }

    public void Line(double x1, double y1, double x2, double y2, double width = 0.5, double gray = 0.75)
    {
        _ops.Add(h => $"{PdfDoc.N(gray)} G {PdfDoc.N(width)} w {PdfDoc.N(x1)} {PdfDoc.N(h - y1)} m {PdfDoc.N(x2)} {PdfDoc.N(h - y2)} l S");
    }

    public void Box(double x, double y, double w, double hgt, double gray = 0)
    {
        _ops.Add(h => $"{PdfDoc.N(gray)} g {PdfDoc.N(x)} {PdfDoc.N(h - y - hgt)} {PdfDoc.N(w)} {PdfDoc.N(hgt)} re f");
    }

    /// <summary>Draws the registered JPEG (the FBR logo).</summary>
    public void Image(double x, double y, double w, double hgt)
    {
        if (!_doc.HasImage) return;
        _ops.Add(h => $"q {PdfDoc.N(w)} 0 0 {PdfDoc.N(hgt)} {PdfDoc.N(x)} {PdfDoc.N(h - y - hgt)} cm /Im1 Do Q");
    }

    /// <summary>Draws a QR code from its module matrix (true = dark).</summary>
    public void Qr(IReadOnlyList<IReadOnlyList<bool>> modules, double x, double y, double size)
    {
        int n = modules.Count;
        if (n == 0) return;
        double cell = size / n;
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
                if (modules[r][c]) Box(x + c * cell, y + r * cell, cell + 0.05, cell + 0.05);
    }

    internal string Render() => string.Join("\n", _ops.Select(op => op(Height)));
}
