using System.Text;
using System.Text.Json;
using Shop.Data.Sync;

namespace Shop.App.Data.Sync;

/// <summary>
/// Keeps the Google sign-in on this device only, never in plain text:
/// Android: the phone's secure storage (Android Keystore); Windows: encrypted for this Windows user (DPAPI).
/// </summary>
public static class TokenStore
{
    private const string Key = "google_tokens";

    public static async Task<GoogleTokens?> LoadAsync()
    {
        try
        {
            string? json;
#if ANDROID
            json = await SecureStorage.Default.GetAsync(Key);
#elif WINDOWS
            await Task.CompletedTask;
            var b64 = Preferences.Default.Get(Key, "");
            json = b64.Length == 0 ? null : Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(
                Convert.FromBase64String(b64), Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser));
#else
            await Task.CompletedTask;
            json = null;
#endif
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<GoogleTokens>(json);
        }
        catch (Exception ex)
        {
            Log.Error("Reading Google sign-in", ex);
            return null;
        }
    }

    public static async Task SaveAsync(GoogleTokens tokens)
    {
        var json = JsonSerializer.Serialize(tokens);
#if ANDROID
        await SecureStorage.Default.SetAsync(Key, json);
#elif WINDOWS
        await Task.CompletedTask;
        var data = System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(json), Entropy,
            System.Security.Cryptography.DataProtectionScope.CurrentUser);
        Preferences.Default.Set(Key, Convert.ToBase64String(data));
#else
        await Task.CompletedTask;
#endif
    }

    public static void Clear()
    {
#if ANDROID
        SecureStorage.Default.Remove(Key);
#else
        Preferences.Default.Remove(Key);
#endif
    }

#if WINDOWS
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RetailShop.GoogleSync.v1");
#endif
}
