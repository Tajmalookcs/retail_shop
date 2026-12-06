using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Shop.Core.Licensing;

namespace Shop.App.Data;

public enum LicenceState
{
    Trial,
    TrialExpired,
    Licensed,
    LicenceExpired,
    ClockProblem
}

/// <summary>
/// 15-day trial and registration. The trial starts when the business is set up on first start;
/// after it ends the client needs a licence key made by the developer's Licence Generator.
/// </summary>
public static class Licence
{
    public const int TrialDays = 15;

    /// <summary>Developer's public key: checks licence keys (it cannot make them).</summary>
    private const string PublicKeyPem =
        "-----BEGIN PUBLIC KEY-----\n" +
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEEuSHSqZSiGc006rchWWgK8uoYDBD\n" +
        "hmMECuPm2YVvzGD69NK/Z/ZoM/+/mnVeqH50Iej1SNdDr0w9z1AmGsxSsA==\n" +
        "-----END PUBLIC KEY-----";

    // Developer code: only a salted PBKDF2-SHA256 hash (200,000 rounds) is stored here, never the code.
    private const string DeveloperCodeSalt = "13d0e8b6d28ebdaff13c6df15d5803b7";
    private const string DeveloperCodeHash = "e8227e8c4684e3f39afea8620f8a3e9a0a22f6c3a32355b993465a50d742a104";
    private const int DeveloperCodeRounds = 200_000;

    // Developer contact shown on every installation (changeable with the developer code).
    public const string DefaultDeveloperName = "Software developer";
    public const string DefaultDeveloperPhone = "0339-6225420";
    public const string DefaultDeveloperEmail = "";

    public static LicenceState State { get; private set; } = LicenceState.Trial;
    public static int DaysLeft { get; private set; } = TrialDays;
    public static DateOnly? LicenceExpires { get; private set; }
    public static bool IsLocked => State is LicenceState.TrialExpired or LicenceState.LicenceExpired or LicenceState.ClockProblem;

    // (Stored under the older "Dealer…" setting names so existing installations keep their values.)
    public static string DeveloperName => Fallback(AppSettings.Get("DealerName"), DefaultDeveloperName);
    public static string DeveloperPhone => Fallback(AppSettings.Get("DealerPhone"), DefaultDeveloperPhone);
    public static string DeveloperEmail => Fallback(AppSettings.Get("DealerEmail"), DefaultDeveloperEmail);

    private static string Fallback(string value, string fallback) =>
        value.Length == 0 || value == "Your software dealer" ? fallback : value;

    public static string DeveloperContact =>
        string.Join(" · ", new[] { DeveloperName, DeveloperPhone, DeveloperEmail }.Where(x => x.Length > 0));

    /// <summary>Saves the developer contact (check the developer code first).</summary>
    public static void SaveDeveloperContact(string name, string phone, string email) =>
        AppSettings.Save(new Dictionary<string, string>
        {
            ["DealerName"] = name.Trim(),
            ["DealerPhone"] = phone.Trim(),
            ["DealerEmail"] = email.Trim()
        });

    /// <summary>When a trial-extension key was entered: the trial lasts until this date.</summary>
    public static DateOnly? TrialExtendedUntil { get; private set; }

    // ------------------------------------------------------------------ installation ID

    private static byte[]? _installId;

    public static byte[] InstallId => _installId ??= LicenseCodec.InstallIdFromMachine(MachineId());

    public static string InstallIdText => LicenseCodec.FormatId(InstallId);

    /// <summary>A stable ID of this device (Windows MachineGuid, Android ID), so reinstalling keeps the same ID.</summary>
    private static string MachineId()
    {
        try
        {
#if WINDOWS
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            if (key?.GetValue("MachineGuid") is string guid && guid.Length > 0) return "win:" + guid;
#elif ANDROID
            var id = Android.Provider.Settings.Secure.GetString(Android.App.Application.Context.ContentResolver, Android.Provider.Settings.Secure.AndroidId);
            if (!string.IsNullOrEmpty(id)) return "and:" + id;
#endif
        }
        catch (Exception ex)
        {
            Log.Error("Machine ID", ex);
        }
        // Fallback: an ID saved for this app.
        var saved = Preferences.Default.Get("fallback_machine_id", "");
        if (saved.Length == 0)
        {
            saved = Guid.NewGuid().ToString("N");
            Preferences.Default.Set("fallback_machine_id", saved);
        }
        return "app:" + saved;
    }

    // ------------------------------------------------------------------ second copy of trial dates

    /// <summary>
    /// The trial dates are kept in the database AND here (Windows registry / app preferences),
    /// so deleting the data file or reinstalling does not restart the trial.
    /// </summary>
    private static class Secondary
    {
        public static string Get(string name)
        {
            try
            {
#if WINDOWS
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\RetailShopApp");
                return key?.GetValue(name) as string ?? "";
#else
                return Preferences.Default.Get("sec_" + name, "");
#endif
            }
            catch { return ""; }
        }

        public static void Set(string name, string value)
        {
            try
            {
#if WINDOWS
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\RetailShopApp");
                key.SetValue(name, value);
#else
                Preferences.Default.Set("sec_" + name, value);
#endif
            }
            catch (Exception ex) { Log.Error("Licence store", ex); }
        }
    }

    // Dates are stored lightly scrambled so they are not obvious to edit.
    private static string Pack(DateTime d) =>
        Convert.ToBase64String(BitConverter.GetBytes(d.Ticks ^ 0x5A5A_1234_7788_9911L));

    private static DateTime? Unpack(string s)
    {
        try
        {
            if (s.Length == 0) return null;
            var ticks = BitConverter.ToInt64(Convert.FromBase64String(s)) ^ 0x5A5A_1234_7788_9911L;
            return ticks > 0 && ticks < DateTime.MaxValue.Ticks ? new DateTime(ticks) : null;
        }
        catch { return null; }
    }

    private static DateTime? Earliest(DateTime? a, DateTime? b) => a == null ? b : b == null ? a : (a < b ? a : b);
    private static DateTime? Latest(DateTime? a, DateTime? b) => a == null ? b : b == null ? a : (a > b ? a : b);

    // ------------------------------------------------------------------ state

    /// <summary>
    /// Starts the 15-day trial (first-start setup, or the first start of an older installation).
    /// If this device already had a trial (e.g. the data was deleted and set up again), the
    /// earliest saved start date is kept, so the trial never starts again from day 1.
    /// </summary>
    public static void StartTrial()
    {
        var now = DateTime.Now;
        var start = Earliest(Unpack(AppSettings.Get("TrialStart")), Unpack(Secondary.Get("ts"))) ?? now;
        if (start > now) start = now;
        var lastSeen = Latest(Unpack(AppSettings.Get("LastSeen")), Unpack(Secondary.Get("ls")));
        var seen = lastSeen != null && lastSeen > now ? lastSeen.Value : now;

        var packedStart = Pack(start);
        var packedSeen = Pack(seen);
        AppSettings.Save(new Dictionary<string, string> { ["TrialStart"] = packedStart, ["LastSeen"] = packedSeen });
        Secondary.Set("ts", packedStart);
        Secondary.Set("ls", packedSeen);
        if (start < now.AddMinutes(-1)) Log.Info($"Trial continues from {start:yyyy-MM-dd} (set up again on the same device)");
        Refresh();
    }

    /// <summary>
    /// Developer reset with "Restart 15-day trial": forgets the saved trial dates on this device
    /// (the new trial then starts when first-start setup is finished).
    /// </summary>
    internal static void ForgetTrialDates()
    {
        Secondary.Set("ts", "");
        Secondary.Set("ls", "");
        TrialExtendedUntil = null;
        Log.Info("Trial dates cleared by developer reset");
    }

    /// <summary>Works out Trial / Registered / Expired. Call at start-up, after login and after activation.</summary>
    public static void Refresh()
    {
        try
        {
            var now = DateTime.Now;
            var start = Earliest(Unpack(AppSettings.Get("TrialStart")), Unpack(Secondary.Get("ts")));
            if (start == null)
            {
                // New installation: the trial starts when setup is finished.
                if (!Auth.AnyUsers())
                {
                    State = LicenceState.Trial;
                    DaysLeft = TrialDays;
                    return;
                }
                StartTrial(); // older installation from before licensing
                return;
            }
            var lastSeen = Latest(Unpack(AppSettings.Get("LastSeen")), Unpack(Secondary.Get("ls")));

            // Licence key?
            var info = CurrentKeyInfo();
            if (info != null && info.Kind == LicenseKind.Lifetime)
            {
                State = LicenceState.Licensed;
                LicenceExpires = null;
                DaysLeft = int.MaxValue;
                RememberLastSeen(now, lastSeen);
                return;
            }

            // The computer's date was moved back by more than a day.
            if (lastSeen != null && now < lastSeen.Value.AddDays(-1))
            {
                State = LicenceState.ClockProblem;
                DaysLeft = 0;
                return;
            }
            RememberLastSeen(now, lastSeen);

            var today = DateOnly.FromDateTime(now);
            if (info != null && info.Expires is DateOnly exp)
            {
                LicenceExpires = exp;
                DaysLeft = exp.DayNumber - today.DayNumber;
                State = DaysLeft >= 0 ? LicenceState.Licensed : LicenceState.LicenceExpired;
                return;
            }

            LicenceExpires = null;
            var used = today.DayNumber - DateOnly.FromDateTime(start.Value).DayNumber;
            DaysLeft = Math.Max(0, TrialDays - used);
            var ext = KeyInfo("TrialExtKey");
            TrialExtendedUntil = ext?.Kind == LicenseKind.TrialExtension ? ext.Expires : null;
            if (TrialExtendedUntil is DateOnly until)
                DaysLeft = Math.Max(DaysLeft, until.DayNumber - today.DayNumber + 1);
            State = DaysLeft > 0 ? LicenceState.Trial : LicenceState.TrialExpired;
        }
        catch (Exception ex)
        {
            Log.Error("Licence check", ex);
        }
    }

    private static void RememberLastSeen(DateTime now, DateTime? lastSeen)
    {
        if (lastSeen != null && now <= lastSeen) return;
        var packed = Pack(now);
        AppSettings.Save(new Dictionary<string, string> { ["LastSeen"] = packed });
        Secondary.Set("ls", packed);
    }

    private static LicenseInfo? CurrentKeyInfo()
    {
        var info = KeyInfo("LicenceKey");
        return info != null && info.Kind != LicenseKind.TrialExtension ? info : null;
    }

    private static LicenseInfo? KeyInfo(string setting)
    {
        var key = AppSettings.Get(setting);
        if (key.Length == 0) return null;
        var info = LicenseCodec.Verify(key, PublicKeyPem);
        return info != null && info.InstallId.SequenceEqual(InstallId) ? info : null;
    }

    /// <summary>Enters a licence key. Returns an error message, or null when registered.</summary>
    public static string? Activate(string key)
    {
        var info = LicenseCodec.Verify(key.Trim(), PublicKeyPem);
        if (info == null) return "This key is not valid. Please check it, or ask the developer for a new one.";
        if (!info.InstallId.SequenceEqual(InstallId))
            return "This key was made for a different installation. Send your Installation ID to the developer.";
        if (info.Expires is DateOnly exp && exp < DateOnly.FromDateTime(DateTime.Now))
            return $"This key ended on {exp:d MMM yyyy}. Ask the developer for a new one.";
        if (info.Kind == LicenseKind.TrialExtension)
        {
            if (State == LicenceState.Licensed) return "This software is already registered; a trial extension is not needed.";
            AppSettings.Save(new Dictionary<string, string> { ["TrialExtKey"] = key.Trim().ToUpperInvariant() });
            Refresh();
            Log.Info($"Trial extended until {info.Expires:yyyy-MM-dd}");
            return null;
        }
        AppSettings.Save(new Dictionary<string, string> { ["LicenceKey"] = key.Trim().ToUpperInvariant() });
        Refresh();
        Log.Info($"Licence activated: {info.Kind}, expires {info.Expires?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "never"}");
        return null;
    }

    public static bool CheckDeveloperCode(string code)
    {
        var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant()),
            Convert.FromHexString(DeveloperCodeSalt), DeveloperCodeRounds, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(DeveloperCodeHash));
    }

    // ------------------------------------------------------------------ messages

    public static string StatusText => State switch
    {
        LicenceState.Trial => $"Trial version – {DaysLeft} day{(DaysLeft == 1 ? "" : "s")} left",
        LicenceState.TrialExpired => "Trial expired",
        LicenceState.Licensed when LicenceExpires is DateOnly e => $"Registered to {AppSettings.ShopName} until {e:d MMM yyyy}",
        LicenceState.Licensed => $"Registered to {AppSettings.ShopName} (lifetime)",
        LicenceState.LicenceExpired => $"Licence ended on {LicenceExpires:d MMM yyyy}",
        LicenceState.ClockProblem => "Computer date is wrong",
        _ => ""
    };

    public static string LockedMessage => State switch
    {
        LicenceState.ClockProblem =>
            "The date on this device has been set back. Please correct the date and time, then open the app again.",
        LicenceState.LicenceExpired =>
            $"Your licence has ended. Please contact the developer ({DeveloperContact}) to renew. You can still see reports and take a backup.",
        _ =>
            $"Your trial has ended. Please contact the developer ({DeveloperContact}) to register. You can still see reports and take a backup."
    };

    /// <summary>Stops data entry when the trial or licence has ended.</summary>
    public static void EnsureCanWrite()
    {
        if (IsLocked) throw new InvalidOperationException(LockedMessage);
    }

    /// <summary>Popup at Admin login in the last 3 days of the trial / licence, or null.</summary>
    public static string? LoginReminder => State switch
    {
        LicenceState.Trial when DaysLeft <= 3 =>
            $"Your trial ends in {DaysLeft} day{(DaysLeft == 1 ? "" : "s")}. Please contact the developer ({DeveloperContact}) to register.",
        LicenceState.Licensed when LicenceExpires != null && DaysLeft <= 3 =>
            $"Your licence ends in {DaysLeft} day{(DaysLeft == 1 ? "" : "s")}. Please contact the developer ({DeveloperContact}) to renew.",
        _ => null
    };

    /// <summary>Short reminder shown at the top of screens (Admin only), or null.</summary>
    public static string? Reminder => State switch
    {
        LicenceState.Trial => $"{StatusText}. Tap to register.",
        LicenceState.Licensed when LicenceExpires != null && DaysLeft <= 15 => $"Licence ends in {DaysLeft} days. Tap to renew.",
        _ => null
    };
}
