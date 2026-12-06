using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Shop.Data.Sync;

/// <summary>
/// Google Drive's hidden app folder (appDataFolder), through the plain Drive v3 REST API.
/// Only the "drive.appdata" permission is used: the app sees its own folder and nothing else in the user's Drive.
/// </summary>
public sealed class DriveStore : IRemoteStore
{
    private const string Api = "https://www.googleapis.com/drive/v3/files";
    private const string Upload = "https://www.googleapis.com/upload/drive/v3/files";
    private const string Fields = "id,name,createdTime,size";

    private readonly HttpClient _http;
    private readonly Func<bool, CancellationToken, Task<string>> _token;

    /// <param name="token">Returns an access token; true = the last one was refused, get a fresh one.</param>
    public DriveStore(HttpClient http, Func<bool, CancellationToken, Task<string>> token)
    {
        _http = http;
        _token = token;
    }

    public async Task<IReadOnlyList<RemoteFile>> ListAsync(DateTime? createdAfterUtc = null, string? exactName = null, CancellationToken ct = default)
    {
        var q = new List<string> { "trashed = false" };
        if (createdAfterUtc is DateTime after)
            q.Add($"createdTime > '{after.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)}'");
        if (exactName != null) q.Add($"name = '{exactName.Replace("'", "\\'")}'");

        var result = new List<RemoteFile>();
        string? page = null;
        do
        {
            var url = $"{Api}?spaces=appDataFolder&pageSize=1000&orderBy=createdTime&fields=nextPageToken,files({Fields})" +
                      $"&q={Uri.EscapeDataString(string.Join(" and ", q))}" +
                      (page != null ? $"&pageToken={Uri.EscapeDataString(page)}" : "");
            using var doc = await SendJsonAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
            foreach (var f in doc.RootElement.GetProperty("files").EnumerateArray()) result.Add(ToFile(f));
            page = doc.RootElement.TryGetProperty("nextPageToken", out var p) ? p.GetString() : null;
        } while (page != null);
        return result;
    }

    public async Task<RemoteFile> CreateAsync(string name, byte[] content, CancellationToken ct = default)
    {
        var metadata = JsonSerializer.Serialize(new { name, parents = new[] { "appDataFolder" } });
        using var doc = await SendJsonAsync(() =>
        {
            var body = new MultipartContent("related");
            body.Add(new StringContent(metadata, Encoding.UTF8, "application/json"));
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            body.Add(file);
            return new HttpRequestMessage(HttpMethod.Post, $"{Upload}?uploadType=multipart&fields={Fields}") { Content = body };
        }, ct);
        return ToFile(doc.RootElement);
    }

    public async Task UpdateAsync(string id, byte[] content, CancellationToken ct = default)
    {
        using var _ = await SendJsonAsync(() =>
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return new HttpRequestMessage(HttpMethod.Patch, $"{Upload}/{Uri.EscapeDataString(id)}?uploadType=media&fields=id") { Content = file };
        }, ct);
    }

    public async Task<byte[]> DownloadAsync(string id, CancellationToken ct = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{Api}/{Uri.EscapeDataString(id)}?alt=media"), ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var _ = await SendAsync(() => new HttpRequestMessage(HttpMethod.Delete, $"{Api}/{Uri.EscapeDataString(id)}"), ct);
        }
        catch (SyncRemoteException ex) when (ex.Message.Contains("404"))
        {
            // already gone
        }
    }

    private static RemoteFile ToFile(JsonElement f) => new(
        f.GetProperty("id").GetString() ?? "",
        f.GetProperty("name").GetString() ?? "",
        f.TryGetProperty("createdTime", out var c) && c.TryGetDateTime(out var d) ? d.ToUniversalTime() : DateTime.UtcNow,
        f.TryGetProperty("size", out var s) && long.TryParse(s.GetString(), out var n) ? n : 0);

    private async Task<JsonDocument> SendJsonAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        using var response = await SendAsync(make, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        return JsonDocument.Parse(text.Length > 0 ? text : "{}");
    }

    /// <summary>Sends with the access token; on 401 gets a fresh token and tries once more.</summary>
    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await _token(attempt > 0, ct);
            using var request = make();
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, ct);
            }
            catch (HttpRequestException ex)
            {
                throw new SyncRemoteException("No internet connection or Google Drive could not be reached.", ex);
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new SyncRemoteException("Google Drive did not answer in time.", ex);
            }
            if (response.IsSuccessStatusCode) return response;

            var body = await response.Content.ReadAsStringAsync(ct);
            var code = (int)response.StatusCode;
            response.Dispose();
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) continue;
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new SyncSignInException("Google sign-in is no longer accepted. Please sign in again.");
            throw new SyncRemoteException($"Google Drive error {code}: {Short(body)}");
        }
    }

    private static string Short(string s) => s.Length > 300 ? s[..300] : s;
}
