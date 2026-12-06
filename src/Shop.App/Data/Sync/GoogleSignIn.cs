using System.Net;
using System.Net.Sockets;
using System.Text;
using Shop.Data.Sync;

namespace Shop.App.Data.Sync;

/// <summary>
/// Opens Google's sign-in page and catches the answer.
/// Windows: the normal browser, answer comes back to a one-time local page (http://127.0.0.1:port/).
/// Android: a browser tab, answer comes back to the app (com.tajmalookcs.retailshop:/oauth2redirect).
/// </summary>
public static class GoogleSignIn
{
    public const string AndroidRedirect = "com.tajmalookcs.retailshop:/oauth2redirect";

    public static async Task<GoogleTokens> RunAsync(GoogleOAuth oauth, CancellationToken ct = default)
    {
#if ANDROID
        var request = oauth.Begin(AndroidRedirect);
        WebAuthenticatorResult result;
        try
        {
            result = await WebAuthenticator.Default.AuthenticateAsync(new WebAuthenticatorOptions
            {
                Url = new Uri(request.Url),
                CallbackUrl = new Uri(AndroidRedirect)
            });
        }
        catch (TaskCanceledException)
        {
            throw new SyncSignInException("Google sign-in was cancelled.");
        }
        var props = result.Properties;
        if (props.TryGetValue("error", out var error)) throw new SyncSignInException($"Google sign-in was not completed ({error}).");
        if (!props.TryGetValue("state", out var state) || state != request.State) throw new SyncSignInException("Google sign-in answer did not match. Please try again.");
        if (!props.TryGetValue("code", out var code)) throw new SyncSignInException("Google sign-in did not return a code. Please try again.");
        return await oauth.FinishAsync(request, Uri.UnescapeDataString(code), ct);
#else
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var request = oauth.Begin($"http://127.0.0.1:{port}/");
            await Launcher.Default.OpenAsync(new Uri(request.Url));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            while (true)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(timeout.Token); }
                catch (OperationCanceledException) { throw new SyncSignInException("Google sign-in took too long. Please try again."); }

                using (client)
                {
                    var stream = client.GetStream();
                    var query = await ReadRequestQueryAsync(stream, timeout.Token);
                    if (query == null || (!query.ContainsKey("code") && !query.ContainsKey("error")))
                    {
                        await RespondAsync(stream, 404, "Not found");
                        continue; // e.g. the browser asking for favicon.ico
                    }
                    if (query.TryGetValue("error", out var error))
                    {
                        await RespondAsync(stream, 200, Page("Sign-in was cancelled", "You can close this tab and go back to My Store."));
                        throw new SyncSignInException($"Google sign-in was not completed ({error}).");
                    }
                    if (!query.TryGetValue("state", out var state) || state != request.State)
                    {
                        await RespondAsync(stream, 400, Page("Something went wrong", "Please close this tab and try again in My Store."));
                        throw new SyncSignInException("Google sign-in answer did not match. Please try again.");
                    }
                    await RespondAsync(stream, 200, Page("Signed in", "You can close this tab and go back to My Store."));
                    return await oauth.FinishAsync(request, query["code"], ct);
                }
            }
        }
        finally
        {
            listener.Stop();
        }
#endif
    }

#if !ANDROID
    private static async Task<Dictionary<string, string>?> ReadRequestQueryAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[8192];
        var text = new StringBuilder();
        while (!text.ToString().Contains("\r\n\r\n") && text.Length < 16384)
        {
            var n = await stream.ReadAsync(buffer, ct);
            if (n == 0) break;
            text.Append(Encoding.ASCII.GetString(buffer, 0, n));
        }
        var firstLine = text.ToString().Split("\r\n")[0]; // GET /?code=...&state=... HTTP/1.1
        var parts = firstLine.Split(' ');
        if (parts.Length < 2) return null;
        var q = parts[1].IndexOf('?');
        if (q < 0) return new Dictionary<string, string>();
        var result = new Dictionary<string, string>();
        foreach (var pair in parts[1][(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(eq < 0 ? pair : pair[..eq]);
            var value = eq < 0 ? "" : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            result[key] = value;
        }
        return result;
    }

    private static async Task RespondAsync(NetworkStream stream, int status, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var head = $"HTTP/1.1 {status} {(status == 200 ? "OK" : "Error")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static string Page(string title, string text) =>
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>My Store</title></head>" +
        "<body style=\"font-family:Segoe UI,Arial,sans-serif;background:#D9DFEA;color:#141A2E;display:flex;align-items:center;justify-content:center;height:100vh;margin:0\">" +
        $"<div style=\"background:#fff;border-radius:22px;padding:32px 40px;text-align:center\"><h2>{title}</h2><p>{text}</p></div></body></html>";
#endif
}
