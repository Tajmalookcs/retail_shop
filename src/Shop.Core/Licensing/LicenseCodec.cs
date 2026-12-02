using System.Security.Cryptography;
using System.Text;

namespace Shop.Core.Licensing;

public enum LicenseKind : byte
{
    Lifetime = 1,
    Expiring = 2,
    /// <summary>Not a licence: extends the free trial until the expiry date.</summary>
    TrialExtension = 3
}

/// <summary>What a licence key says: which installation, what kind, and until when.</summary>
public record LicenseInfo(byte[] InstallId, LicenseKind Kind, DateOnly? Expires, DateOnly Issued);

/// <summary>
/// Licence keys are signed with the dealer's private key (ECDSA P-256). The app holds only the
/// public key, so it can check a key but never make one. A key works only for the installation
/// ID it was made for.
/// Key layout (79 bytes, written in Crockford base32 with dashes):
/// version(1) | installId(9) | kind(1) | expiry days since 2020-01-01 (2) | issued days (2) | signature(64)
/// </summary>
public static class LicenseCodec
{
    public const int IdBytes = 9;
    private const int PayloadBytes = 1 + IdBytes + 1 + 2 + 2;
    private static readonly DateOnly Epoch = new(2020, 1, 1);

    // ------------------------------------------------------------------ installation ID

    /// <summary>Installation ID derived from the device's own ID (same device = same ID, even after reinstall).</summary>
    public static byte[] InstallIdFromMachine(string machineId) =>
        SHA256.HashData(Encoding.UTF8.GetBytes("retailshop|" + machineId))[..IdBytes];

    public static string FormatId(byte[] id) => Group(Base32.Encode(id));

    public static byte[]? ParseId(string text)
    {
        var bytes = Base32.Decode(text);
        return bytes != null && bytes.Length == IdBytes ? bytes : null;
    }

    // ------------------------------------------------------------------ create / verify

    private static byte[] Payload(LicenseInfo l)
    {
        var b = new byte[PayloadBytes];
        b[0] = 1;
        Array.Copy(l.InstallId, 0, b, 1, IdBytes);
        b[10] = (byte)l.Kind;
        ushort exp = l.Expires is DateOnly e ? (ushort)(e.DayNumber - Epoch.DayNumber) : (ushort)0;
        ushort iss = (ushort)(l.Issued.DayNumber - Epoch.DayNumber);
        b[11] = (byte)(exp >> 8); b[12] = (byte)exp;
        b[13] = (byte)(iss >> 8); b[14] = (byte)iss;
        return b;
    }

    /// <summary>Dealer only: makes a licence key with the private key.</summary>
    public static string Create(LicenseInfo license, ECDsa privateKey)
    {
        var payload = Payload(license);
        var sig = privateKey.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return Group(Base32.Encode(payload.Concat(sig).ToArray()));
    }

    /// <summary>Checks a key's signature. Returns null if the key is not genuine or damaged.</summary>
    public static LicenseInfo? Verify(string key, string publicKeyPem)
    {
        var raw = Base32.Decode(key);
        if (raw == null || raw.Length != PayloadBytes + 64 || raw[0] != 1) return null;
        var payload = raw[..PayloadBytes];
        var sig = raw[PayloadBytes..];
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(publicKeyPem);
        if (!ecdsa.VerifyData(payload, sig, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) return null;

        var kind = (LicenseKind)payload[10];
        if (kind is not (LicenseKind.Lifetime or LicenseKind.Expiring or LicenseKind.TrialExtension)) return null;
        int exp = (payload[11] << 8) | payload[12];
        int iss = (payload[13] << 8) | payload[14];
        return new LicenseInfo(
            payload[1..(1 + IdBytes)],
            kind,
            kind != LicenseKind.Lifetime ? DateOnly.FromDayNumber(Epoch.DayNumber + exp) : null,
            DateOnly.FromDayNumber(Epoch.DayNumber + iss));
    }

    private static string Group(string s) =>
        string.Join("-", Enumerable.Range(0, (s.Length + 4) / 5).Select(i => s.Substring(i * 5, Math.Min(5, s.Length - i * 5))));
}

/// <summary>Crockford base32: easy to read and type (no I, L, O, U); dashes and spaces are ignored.</summary>
public static class Base32
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string Encode(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    public static byte[]? Decode(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c0 in text.ToUpperInvariant())
        {
            if (c0 is '-' or ' ' or '\n' or '\r' or '\t') continue;
            var c = c0 switch { 'O' => '0', 'I' => '1', 'L' => '1', _ => c0 };
            int v = Alphabet.IndexOf(c);
            if (v < 0) return null;
            buffer = (buffer << 5) | v;
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }
        return bytes.ToArray();
    }
}
