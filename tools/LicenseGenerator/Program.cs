using System.Globalization;
using System.Security.Cryptography;
using Shop.Core.Licensing;

// Retail Shop – Licence Generator (dealer only).
// Needs dealer-private-key.pem in the same folder as this program.

if (args.Length > 0 && args[0] == "--selftest") return SelfTest();

Console.Title = "Retail Shop – Licence Generator";
Console.WriteLine("==============================================");
Console.WriteLine(" Retail Shop – Licence Generator (dealer only)");
Console.WriteLine("==============================================\n");

var folder = AppContext.BaseDirectory;
var keyPath = Path.Combine(folder, "dealer-private-key.pem");
if (!File.Exists(keyPath))
{
    Console.WriteLine($"Private key not found:\n  {keyPath}\nPut dealer-private-key.pem next to this program.");
    Pause();
    return 1;
}
using var key = ECDsa.Create();
key.ImportFromPem(File.ReadAllText(keyPath));

while (true)
{
    Console.Write("Installation ID from the client (or Enter to quit): ");
    var idText = Console.ReadLine() ?? "";
    if (idText.Trim().Length == 0) break;
    var id = LicenseCodec.ParseId(idText);
    if (id == null) { Console.WriteLine("  That is not a valid Installation ID. Try again.\n"); continue; }

    Console.Write("Client / shop name (for your records): ");
    var client = (Console.ReadLine() ?? "").Trim();

    Console.WriteLine("Licence type:\n  1) Lifetime\n  2) 1 year from today\n  3) Until a date you choose");
    Console.Write("Choose 1, 2 or 3: ");
    var choice = (Console.ReadLine() ?? "").Trim();
    var today = DateOnly.FromDateTime(DateTime.Today);
    DateOnly? expires = null;
    LicenseKind kind = LicenseKind.Lifetime;
    if (choice == "2") { kind = LicenseKind.Expiring; expires = today.AddYears(1); }
    else if (choice == "3")
    {
        Console.Write("Valid until (dd-MM-yyyy): ");
        if (!DateOnly.TryParseExact((Console.ReadLine() ?? "").Trim(), "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) || d <= today)
        {
            Console.WriteLine("  Not a valid future date. Try again.\n");
            continue;
        }
        kind = LicenseKind.Expiring;
        expires = d;
    }

    var licence = LicenseCodec.Create(new LicenseInfo(id, kind, expires, today), key);
    var what = expires is DateOnly e ? $"valid until {e:dd-MM-yyyy}" : "lifetime";
    Console.WriteLine($"\nLicence key for {LicenseCodec.FormatId(id)} ({what}):\n");
    Console.WriteLine(licence);
    Console.WriteLine("\nSend this whole key to the client (copy and paste it on WhatsApp/email).");

    var log = Path.Combine(folder, "licences-issued.csv");
    if (!File.Exists(log)) File.WriteAllText(log, "Date,Client,InstallationId,Type,ValidUntil,Key\n");
    File.AppendAllText(log, $"{DateTime.Now:yyyy-MM-dd HH:mm},\"{client.Replace("\"", "'")}\",{LicenseCodec.FormatId(id)},{kind},{expires?.ToString("yyyy-MM-dd") ?? ""},{licence}\n");
    Console.WriteLine($"Saved to {log}\n");
}
return 0;

static void Pause()
{
    Console.WriteLine("\nPress Enter to close.");
    Console.ReadLine();
}

// Checks that keys made here are accepted by the app's check (used by the build server).
static int SelfTest()
{
    using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var pub = k.ExportSubjectPublicKeyInfoPem();
    var id = LicenseCodec.InstallIdFromMachine("win:test-machine");
    var idText = LicenseCodec.FormatId(id);
    if (!LicenseCodec.ParseId(idText)!.SequenceEqual(id)) { Console.WriteLine("FAIL id round trip"); return 1; }

    var today = DateOnly.FromDateTime(DateTime.Today);
    var life = LicenseCodec.Create(new LicenseInfo(id, LicenseKind.Lifetime, null, today), k);
    var year = LicenseCodec.Create(new LicenseInfo(id, LicenseKind.Expiring, today.AddYears(1), today), k);
    var a = LicenseCodec.Verify(life, pub);
    var b = LicenseCodec.Verify(year.ToLowerInvariant().Replace("-", " "), pub);
    if (a == null || a.Kind != LicenseKind.Lifetime || !a.InstallId.SequenceEqual(id)) { Console.WriteLine("FAIL lifetime"); return 1; }
    if (b == null || b.Expires != today.AddYears(1)) { Console.WriteLine("FAIL yearly"); return 1; }

    var tampered = life[..^2] + (life[^2] == 'A' ? "B" : "A") + life[^1];
    if (LicenseCodec.Verify(tampered, pub) != null) { Console.WriteLine("FAIL tampered key accepted"); return 1; }
    using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    if (LicenseCodec.Verify(life, other.ExportSubjectPublicKeyInfoPem()) != null) { Console.WriteLine("FAIL wrong public key accepted"); return 1; }

    Console.WriteLine($"OK  id={idText}  key length={life.Length}\n{life}");
    return 0;
}
