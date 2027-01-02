using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace JunnCardSync;

/// <summary>
/// A page on this PC only. Every request needs the random key in the address that Card Sync opens, so other websites and
/// other devices cannot read, change or start anything.
/// </summary>
internal abstract class LocalServer : IDisposable
{
    private readonly string _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    private HttpListener _listener = new();
    private string _host = "";

    protected string Key => _key;

    public string Start()
    {
        for (var attempt = 0; ; attempt++)
        {
            var port = RandomNumberGenerator.GetInt32(20000, 60000);
            // A listener that was refused a port cannot be used again.
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://localhost:{port}/");
            try
            {
                _listener.Start();
                _host = $"localhost:{port}";
                break;
            }
            catch (HttpListenerException) when (attempt < 30)
            {
            }
        }

        _ = Task.Run(Listen);
        return $"http://{_host}/?key={_key}";
    }

    public void Dispose() => _listener.Close();

    private async Task Listen()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            // Not awaited: a page that waits for news must not hold up its own Stop button.
            _ = Task.Run(() => Handle(context));
        }
    }

    private async Task Handle(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var allowed = request.IsLocal && request.UserHostName == _host && request.QueryString["key"] is { } key &&
                CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(_key));
            await (allowed ? Answer(context) : Send(context, 403, "text/plain", "Not allowed."u8.ToArray()));
        }
        catch (Exception exception)
        {
            // A page that was closed while it waited is nothing to tell the user about.
            if (exception is not (HttpListenerException or ObjectDisposedException))
            {
                Console.Error.WriteLine($"Page error: {exception.Message}");
            }

            try { context.Response.Abort(); } catch (ObjectDisposedException) { }
        }
    }

    /// <summary>Answers a request that had the right key.</summary>
    protected abstract Task Answer(HttpListenerContext context);

    protected static byte[] Page(string name)
    {
        using var stream = typeof(LocalServer).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is missing from this build.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    protected static async Task<string> Body(HttpListenerRequest request)
    {
        if (request.ContentLength64 is < 0 or > 32 * 1024 * 1024)
        {
            throw new InvalidOperationException("The request is too large.");
        }

        using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    protected static Task SendJson(HttpListenerContext context, JsonSerializerOptions options, object value) =>
        Send(context, 200, "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(value, options));

    protected static async Task Send(HttpListenerContext context, int status, string type, byte[] body, string keep = "no-store")
    {
        var response = context.Response;
        response.StatusCode = status;
        response.ContentType = type;
        response.ContentLength64 = body.Length;
        response.Headers["Cache-Control"] = keep;
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; connect-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'";
        await response.OutputStream.WriteAsync(body);
        response.Close();
    }
}
