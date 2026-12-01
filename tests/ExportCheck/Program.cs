using QRCoder;
using Shop.App.Export;

var outDir = args.Length > 0 ? args[0] : "out";
Directory.CreateDirectory(outDir);

// Receipt-style PDF with logo + QR
var doc = new PdfDoc();
doc.SetJpeg(File.ReadAllBytes("../../src/Shop.App/Resources/Embedded/fbr_logo.jpg"), 231, 210);
var p = doc.AddPage(226.8, 2000);
p.Text(113.4, 12, "Al-Noor Mart (Test) – receipt", 12, true, TextAlign.Center);
p.Text(12, 40, "Sugar 1kg × 2 · tea (special)", 9);
p.Text(214, 40, "1,234", 9, false, TextAlign.Right);
p.Line(12, 60, 214, 60);
p.Image(12, 70, 52, 47);
using (var gen = new QRCodeGenerator())
using (var data = gen.CreateQrCode("1234567DI0112261530001001", QRCodeGenerator.ECCLevel.M))
    p.Qr(data.ModuleMatrix.Select(r => (IReadOnlyList<bool>)r.Cast<bool>().ToList()).ToList(), 140, 66, 70);
p.Height = 160;
File.WriteAllBytes(Path.Combine(outDir, "receipt.pdf"), doc.Save());

// Multi-page report PDF
var rep = new PdfDoc();
for (int i = 0; i < 3; i++)
{
    var pg = rep.AddPage(595, 842);
    pg.Box(40, 40, 120, 40, 0.95);
    pg.Text(40, 100, $"Sales report page {i + 1}", 13, true);
    pg.Text(555, 120, "Rs 12,345", 9, false, TextAlign.Right);
}
File.WriteAllBytes(Path.Combine(outDir, "report.pdf"), rep.Save());

// Excel
var rows = new List<IReadOnlyList<XlsxWriter.Cell>>
{
    new[] { new XlsxWriter.Cell("Al-Noor Mart", true) },
    new[] { new XlsxWriter.Cell("Invoice", true), new XlsxWriter.Cell("Qty", true), new XlsxWriter.Cell("Rate", true), new XlsxWriter.Cell("Amount", true) },
    new[] { new XlsxWriter.Cell("C1-0001\n1 Dec"), new XlsxWriter.Cell("2"), new XlsxWriter.Cell("1,150"), new XlsxWriter.Cell("-2,300") },
    new[] { new XlsxWriter.Cell("Tea & <milk>"), new XlsxWriter.Cell("1.5"), new XlsxWriter.Cell("12%"), new XlsxWriter.Cell("Cash") },
};
File.WriteAllBytes(Path.Combine(outDir, "report.xlsx"), XlsxWriter.Write("Sales report", rows, new double[] { 40, 10, 12, 14 }));
Console.WriteLine("written");
