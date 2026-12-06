using System.Reflection;
using Shop.Data.Sync;

namespace Shop.App.Data.Sync;

/// <summary>
/// Google Drive sync on this device: sign-in, turning sync on (start a shop or join one), and the
/// automatic rounds (every minute while the app is open, right after a sale, when the internet comes back,
/// and about every 15 minutes in the background on Android). The work itself is done by <see cref="SyncEngine"/>.
/// </summary>
public static class SyncService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(90) };
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly SemaphoreSlim Wake = new(0, 1);
    private static GoogleTokens? _tokens;
    private static bool _started;

    // ------------------------------------------------------------------ Google sign-in IDs (added at build time)

    private static string Meta(string key) =>
        typeof(SyncService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value?.Trim() ?? "";

    private static bool IsAndroid => DeviceInfo.Platform == DevicePlatform.Android;
    private static string ClientId => IsAndroid ? Meta("GoogleAndroidClientId") : Meta("GoogleWindowsClientId");
    private static string ClientSecret => IsAndroid ? "" : Meta("GoogleWindowsClientSecret");

    /// <summary>False when this build has no Google sign-in IDs yet (see docs/GOOGLE-SETUP.md).</summary>
    public static bool IsConfigured => ClientId.Length > 0 && (IsAndroid || ClientSecret.Length > 0);

    private static GoogleOAuth OAuth => new(Http, ClientId, ClientSecret);

    // ------------------------------------------------------------------ state shown on screen

    public static bool Enabled => AppSettings.Get(SyncRules.KeyEnabled) == "1";
    public static bool SignedIn => Preferences.Default.Get("sync_signed_in", false);
    public static string Account => Preferences.Default.Get("sync_email", "");
    public static bool Running { get; private set; }

    public static DateTime? LastSuccessUtc
    {
        get { var t = Preferences.Default.Get("sync_last_ok", 0L); return t > 0 ? new DateTime(t, DateTimeKind.Utc) : null; }
    }

    public static string LastError => Preferences.Default.Get("sync_error", "");

    private static DateTime? ProblemSinceUtc
    {
        get { var t = Preferences.Default.Get("sync_problem_since", 0L); return t > 0 ? new DateTime(t, DateTimeKind.Utc) : null; }
    }

    public static int Pending
    {
        get { try { return Engine().PendingCount(); } catch { return 0; } }
    }

    /// <summary>Bell alert (Admin): sync has not worked for over an hour.</summary>
    public static string? Alert =>
        Enabled && LastError.Length > 0 && ProblemSinceUtc is DateTime since && DateTime.UtcNow - since > TimeSpan.FromHours(1)
            ? "Sync is not working: " + LastError
            : null;

    /// <summary>Raised (on the main thread) after a sync round; true = records came from another device.</summary>
    public static event Action<bool>? StatusChanged;

    // ------------------------------------------------------------------ engine

    private static SyncEngine Engine() => new(Db.Open, new DriveStore(Http, AccessTokenAsync), Db.DeviceId);

    private static async Task<string> AccessTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        _tokens ??= await TokenStore.LoadAsync() ?? throw new SyncSignInException("Not signed in to Google.");
        if (forceRefresh || _tokens.AccessToken.Length == 0 || _tokens.ExpiresUtc <= DateTime.UtcNow)
        {
            _tokens = await OAuth.RefreshAsync(_tokens, ct);
            await TokenStore.SaveAsync(_tokens);
        }
        return _tokens.AccessToken;
    }

    /// <summary>This device as listed in the shop's device list.</summary>
    public static SyncDevice Me() => new()
    {
        Name = IsAndroid
            ? $"{DeviceInfo.Manufacturer} {DeviceInfo.Model}".Trim() + " · phone"
            : $"{AppSettings.CounterName} · PC",
        Platform = IsAndroid ? "Android" : "Windows",
        Prefix = AppSettings.CounterCode
    };

    // ------------------------------------------------------------------ sign-in and turning on

    /// <summary>Opens Google sign-in. Returns the account's email.</summary>
    public static async Task<string> SignInAsync()
    {
        if (!IsConfigured) throw new InvalidOperationException("Google sign-in is not set up in this build yet.");
        var tokens = await GoogleSignIn.RunAsync(OAuth);
        _tokens = tokens;
        await TokenStore.SaveAsync(tokens);
        Preferences.Default.Set("sync_signed_in", true);
        Preferences.Default.Set("sync_email", tokens.Email);
        Log.Info($"Google sign-in: {tokens.Email}");
        return tokens.Email;
    }

    public static void SignOut()
    {
        _tokens = null;
        TokenStore.Clear();
        Preferences.Default.Remove("sync_signed_in");
        Preferences.Default.Remove("sync_email");
    }

    public static Task<ShopOnDrive?> FindShopAsync() => Engine().FindShopAsync();

    public static bool LocalHasData() => Engine().LocalHasData();

    /// <summary>The invoice prefix this device would get in that shop (C1, A2…).</summary>
    public static string PreviewPrefix(ShopOnDrive shop) => Engine().AssignPrefix(shop.Devices, Me().Platform, AppSettings.CounterCode);

    /// <summary>The shop this device last belonged to (empty if never).</summary>
    public static string LocalShopId => AppSettings.Get(SyncRules.KeyShopId);

    /// <summary>First device: this device becomes the shop and uploads its data.</summary>
    public static async Task CreateShopAsync()
    {
        await Gate.WaitAsync();
        try
        {
            await Engine().CreateShopAsync(AppSettings.ShopName, Me());
            Log.Info("Sync: this device started the shop on Google Drive");
        }
        finally { Gate.Release(); }
        AfterTurnedOn();
    }

    /// <summary>Turns sync back on for the shop this device already belonged to (changes made meanwhile are sent).</summary>
    public static void Resume()
    {
        AppSettings.Save(new Dictionary<string, string> { [SyncRules.KeyEnabled] = "1" });
        Log.Info("Sync: turned on again");
        AfterTurnedOn();
        Kick();
    }

    /// <summary>
    /// Joins the shop on Drive. This device's own data is replaced (backed up first when it has any).
    /// Returns the backup file, or null if there was nothing to back up. Afterwards everyone logs in again.
    /// </summary>
    public static async Task<string?> JoinAsync(ShopOnDrive shop)
    {
        string? backup = null;
        await Gate.WaitAsync();
        try
        {
            var engine = Engine();
            if (engine.LocalHasData()) backup = DataReset.Backup("before-join");
            var prefix = await engine.JoinAsync(shop, Me(), AppSettings.CounterCode);
            Log.Info($"Sync: joined shop {shop.Info.ShopName} as {prefix}" + (backup != null ? $", backup {backup}" : ""));
        }
        finally { Gate.Release(); }

        Auth.ResetSession(); // users came from the shop: log in again
        ReloadSettings();
        if (AppSettings.Get("TrialStart").Length == 0) Licence.StartTrial(); // new device: its own 15-day trial
        Licence.Refresh();
        AfterTurnedOn();
        return backup;
    }

    public static void TurnOff()
    {
        Engine().TurnOff();
        ReloadSettings();
        BackgroundSync.Cancel();
        Preferences.Default.Remove("sync_error");
        Preferences.Default.Remove("sync_problem_since");
        Log.Info("Sync: turned off on this device");
    }

    private static void AfterTurnedOn()
    {
        ReloadSettings();
        MarkOk();
        BackgroundSync.Schedule();
        Start();
    }

    // ------------------------------------------------------------------ automatic rounds

    /// <summary>Starts the every-minute loop (once per app start).</summary>
    public static void Start()
    {
        if (_started) return;
        _started = true;
        Connectivity.Current.ConnectivityChanged += (_, e) =>
        {
            if (e.NetworkAccess == NetworkAccess.Internet) Kick();
        };
        _ = Task.Run(LoopAsync);
        if (Enabled) BackgroundSync.Schedule();
    }

    /// <summary>Asks for a sync round soon (after a sale, or when the internet comes back).</summary>
    public static void Kick()
    {
        try { if (Wake.CurrentCount == 0) Wake.Release(); }
        catch (SemaphoreFullException) { }
    }

    private static async Task LoopAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        while (true)
        {
            try
            {
                if (Enabled && IsConfigured && SignedIn) await RunOnceAsync();
            }
            catch (Exception ex)
            {
                Log.Error("Sync loop", ex);
            }
            await Wake.WaitAsync(TimeSpan.FromSeconds(60));
            await Task.Delay(TimeSpan.FromSeconds(3)); // let a burst of saves finish first
        }
    }

    /// <summary>One round now ("Check now", the loop, or Android's background job). Returns null if one is already running.</summary>
    public static async Task<SyncResult?> RunOnceAsync()
    {
        if (!Enabled || !SignedIn || !IsConfigured) return null;
        if (!await Gate.WaitAsync(0)) return null;
        Running = true;
        var received = false;
        try
        {
            var result = await Engine().SyncAsync(Me());
            MarkOk();
            if (result.Received > 0)
            {
                Log.Info($"Sync: received {result.Received} change(s)");
                received = true;
                MainThread.BeginInvokeOnMainThread(ReloadSettings);
            }
            return result;
        }
        catch (SyncSignInException ex) { MarkProblem(ex.Message); }
        catch (SyncShopChangedException ex) { MarkProblem(ex.Message); }
        catch (SyncRemoteException ex) { MarkProblem(ex.Message); }
        catch (Exception ex)
        {
            Log.Error("Sync", ex);
            MarkProblem(ex.Message);
        }
        finally
        {
            Running = false;
            Gate.Release();
            MainThread.BeginInvokeOnMainThread(() => StatusChanged?.Invoke(received));
        }
        return null;
    }

    /// <summary>Android background job: open the database if the app is not running, then one round.</summary>
    public static async Task RunInBackgroundAsync()
    {
        if (Db.DeviceId.Length == 0) Db.Init();
        await RunOnceAsync();
    }

    private static void MarkOk()
    {
        Preferences.Default.Set("sync_last_ok", DateTime.UtcNow.Ticks);
        Preferences.Default.Remove("sync_error");
        Preferences.Default.Remove("sync_problem_since");
    }

    private static void MarkProblem(string message)
    {
        if (LastError != message) Log.Info("Sync problem: " + message);
        Preferences.Default.Set("sync_error", message);
        if (ProblemSinceUtc == null) Preferences.Default.Set("sync_problem_since", DateTime.UtcNow.Ticks);
    }

    /// <summary>Settings may have come from another device (business name, receipt footer…).</summary>
    private static void ReloadSettings()
    {
        try
        {
            using var db = Db.Open();
            AppSettings.Load(db);
            AppSettings.UpdateWindowTitle();
        }
        catch (Exception ex)
        {
            Log.Error("Reload settings after sync", ex);
        }
    }

    /// <summary>"2 minutes ago" etc.</summary>
    public static string Ago(DateTime? utc)
    {
        if (utc is not DateTime t) return "never";
        var d = DateTime.UtcNow - t;
        if (d.TotalSeconds < 60) return "just now";
        if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes} minute{((int)d.TotalMinutes == 1 ? "" : "s")} ago";
        if (d.TotalHours < 24) return $"{(int)d.TotalHours} hour{((int)d.TotalHours == 1 ? "" : "s")} ago";
        return t.ToLocalTime().ToString("d MMM, h:mm tt");
    }
}
