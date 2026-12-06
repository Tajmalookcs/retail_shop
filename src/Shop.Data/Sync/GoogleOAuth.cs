using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Shop.Data.Sync;

/// <summary>Tokens kept on the device after "Sign in with Google".</summary>
public sealed class GoogleTokens
{
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
    public DateTime ExpiresUtc { get; set; }
    public string Email { get; set; } = "";
}

/// <summary>
/// Google sign-in for installed apps (OAuth 2.0 with PKCE). The app asks only for its own hidden Drive
/// folder (drive.appdata) and the account's email address (to show which account is used).
/// The browser part is done by the app (Windows: local loopback page; Android: browser tab).
/// </summary>
public sealed class GoogleOAuth
{
    public const string Scope = "https://www.googleapis.com/auth/drive.appdata openid email";
    private const string AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";

    private readonly HttpClient _http;
    private readonly string _clientId;
    private readonly string _clientSecret;

    /// <param name="clientSecret">Windows ("Desktop app") client only; empty for Android.</param>
    public GoogleOAuth(HttpClient http, string clientId, string clientSecret)
    {
        _http = http;
        _clientId = clientId;
        _clientSecret = clientSecret;
    }

    public sealed record Request(string Url, string State, string Verifier, string RedirectUri);

    public Request Begin(string redirectUri, string? loginHint = null)
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = Base64Url(RandomNumberGenerator.GetBytes(16));
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = Scope,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["access_type"] = "offline",
            ["prompt"] = "consent select_account"
        };
        if (!string.IsNullOrEmpty(loginHint)) query["login_hint"] = loginHint;
        var url = AuthUrl + "?" + string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
        return new Request(url, state, verifier, redirectUri);
    }

    /// <summary>Swaps the one-time code from the browser for tokens.</summary>
    public async Task<GoogleTokens> FinishAsync(Request request, string code, CancellationToken ct = default)
    {
        var form = new Dictionary<string, string>
        {
            ["client_id"] = _clientId,
            ["code"] = code,
            ["code_verifier"] = request.Verifier,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = request.RedirectUri
        };
        if (_clientSecret.Length > 0) form["client_secret"] = _clientSecret;
        using var doc = await PostAsync(form, ct);
        var tokens = Read(doc.RootElement, new GoogleTokens());
        if (tokens.RefreshToken.Length == 0)
            throw new SyncSignInException("Google did not allow offline access. Please try signing in again.");
        return tokens;
    }

    /// <summary>Gets a new access token with the saved refresh token.</summary>
    public async Task<GoogleTokens> RefreshAsync(GoogleTokens tokens, CancellationToken ct = default)
    {
        if (tokens.RefreshToken.Length == 0) throw new SyncSignInException("Not signed in to Google.");
        var form = new Dictionary<string, string>
        {
            ["client_id"] = _clientId,
            ["refresh_token"] = tokens.RefreshToken,
            ["grant_type"] = "refresh_token"
        };
        if (_clientSecret.Length > 0) form["client_secret"] = _clientSecret;
        using var doc = await PostAsync(form, ct);
        return Read(doc.RootElement, tokens);
    }

    private async Task<JsonDocument> PostAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync(TokenUrl, new FormUrlEncodedContent(form), ct);
        }
        catch (HttpRequestException ex)
        {
            throw new SyncRemoteException("No internet connection or Google could not be reached.", ex);
        }
        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode) return JsonDocument.Parse(text);
            // invalid_grant = the user removed access, changed password, or the sign-in expired.
            if (text.Contains("invalid_grant") || text.Contains("unauthorized_client") || text.Contains("invalid_client"))
                throw new SyncSignInException("Google sign-in expired or was removed. Please sign in again.");
            throw new SyncRemoteException($"Google sign-in error {(int)response.StatusCode}: {(text.Length > 300 ? text[..300] : text)}");
        }
    }

    private static GoogleTokens Read(JsonElement e, GoogleTokens into)
    {
        if (e.TryGetProperty("access_token", out var a)) into.AccessToken = a.GetString() ?? "";
        if (e.TryGetProperty("refresh_token", out var r) && (r.GetString() ?? "").Length > 0) into.RefreshToken = r.GetString()!;
        var seconds = e.TryGetProperty("expires_in", out var x) && x.TryGetInt32(out var s) ? s : 3600;
        into.ExpiresUtc = DateTime.UtcNow.AddSeconds(seconds - 60);
        if (e.TryGetProperty("id_token", out var id)) into.Email = EmailFromIdToken(id.GetString() ?? "") ?? into.Email;
        return into;
    }

    /// <summary>Reads the email from the sign-in token (only shown on screen; Google checked it already).</summary>
    private static string? EmailFromIdToken(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2) return null;
        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(Convert.FromBase64String(payload));
            return doc.RootElement.TryGetProperty("email", out var em) ? em.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
