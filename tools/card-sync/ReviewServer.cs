using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace JunnCardSync;

internal sealed record SaveRequest(string? PlayerId, int? TgwRank, Dictionary<int, int>? CharacterRanks, Dictionary<int, int>? BondRanks, List<SavedCard>? Cards, Dictionary<int, int>? BandItems = null);
internal sealed record SavedCard(CardKind Kind, int Index, int? CardId, int? Level, int? Training, int? Rank, int? LiveSkill, int? GekisoSkill, bool Skip);
internal sealed record SaveReply(bool Saved, string? Path, string? Json, IReadOnlyList<string> Problems);

/// <summary>
/// The correction page. It listens on this PC only, and every request needs the random key in the address that
/// Card Sync opens, so other websites and other devices cannot read or change anything.
/// </summary>
internal sealed class ReviewServer(Catalog catalog, IReadOnlyList<CardReading> readings, AccountBonuses bonuses, Func<CardReading, byte[]?> screenshot, PictureStore pictures, string outputFolder) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private HttpListener _listener = new();
    private readonly string _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    private readonly TaskCompletionSource<string> _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string _host = "";

    /// <summary>Completes with the file path after the first successful save.</summary>
    public Task<string> Saved => _saved.Task;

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

            try
            {
                await Answer(context);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Correction page error: {exception.Message}");
                try { context.Response.Abort(); } catch (ObjectDisposedException) { }
            }
        }
    }

    private async Task Answer(HttpListenerContext context)
    {
        var request = context.Request;
        var allowed = request.IsLocal && request.UserHostName == _host && request.QueryString["key"] is { } key &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(_key));
        if (!allowed)
        {
            await Send(context, 403, "text/plain", "Not allowed."u8.ToArray());
            return;
        }

        switch (request.HttpMethod, request.Url!.AbsolutePath)
        {
            case ("GET", "/"):
                await Send(context, 200, "text/html; charset=utf-8", Page());
                break;
            case ("GET", "/data"):
                await SendJson(context, new { catalog.Cards, catalog.Characters, catalog.Bands, catalog.Bonds, catalog.BandItems, catalog.MemberCaps, catalog.SnapshotCaps, Readings = readings, Bonuses = bonuses });
                break;
            case ("GET", "/image"):
                var image = readings.FirstOrDefault(reading => reading.Kind.ToString() == request.QueryString["kind"] && reading.Index.ToString() == request.QueryString["index"]) is { } found ? screenshot(found) : null;
                await Send(context, image is null ? 404 : 200, "image/png", image ?? []);
                break;
            case ("GET", "/picture"):
                var picture = await pictures.GetAsync(request.QueryString["name"]);
                await Send(context, picture is null ? 404 : 200, picture?.Type ?? "text/plain", picture?.Data ?? [], picture is null ? "no-store" : "private, max-age=86400");
                break;
            case ("POST", "/save"):
                await SendJson(context, Save(JsonSerializer.Deserialize<SaveRequest>(await Body(request), Json)!));
                break;
            case ("POST", "/compare"):
                await SendJson(context, Compare(await Body(request)));
                break;
            default:
                await Send(context, 404, "text/plain", []);
                break;
        }
    }

    internal SaveReply Save(SaveRequest request)
    {
        var cards = (request.Cards ?? []).Select(card => new CardReading
        {
            Kind = card.Kind, Index = card.Index, CardId = card.CardId, Level = card.Level, Training = card.Training, Rank = card.Rank,
            LiveSkill = card.LiveSkill, GekisoSkill = card.GekisoSkill, Skip = card.Skip
        }).ToArray();
        var extras = new AccountBonuses { TgwRank = request.TgwRank, CharacterRanks = request.CharacterRanks ?? [], BondRanks = request.BondRanks ?? [], BandItems = request.BandItems ?? [] };
        var problems = GameSave.Problems(request.PlayerId, cards, extras, catalog);
        if (problems.Count > 0)
        {
            return new(false, null, null, problems);
        }

        var path = Path.Combine(outputFolder, $"haneoka-save-{DateTime.Now:HHmmss}.json");
        var json = GameSave.Write(request.PlayerId!, cards, extras, catalog, DateTimeOffset.Now);
        File.WriteAllText(path, json);
        _saved.TrySetResult(path);
        return new(true, path, json, []);
    }

    /// <summary>Lists cards that are only in an existing export or only in this run. The export is not kept.</summary>
    internal object Compare(string json)
    {
        try
        {
            var (members, snapshots) = GameSave.ReadCardIds(json);
            string[] Names(CardKind kind, IEnumerable<int> ids) => ids.Order().Select(id => catalog.Find(kind, id) is { } card ? $"{card.Title} ({card.Name})" : $"Card {id}").ToArray();
            object Part(CardKind kind, HashSet<int> before)
            {
                var now = readings.Where(reading => reading.Kind == kind && reading.CardId is not null).Select(reading => reading.CardId!.Value).ToHashSet();
                return new { Kind = kind, Compared = now.Count > 0, Missed = Names(kind, before.Except(now)), Added = Names(kind, now.Except(before)) };
            }

            return new { Ok = true, Parts = new[] { Part(CardKind.Member, members), Part(CardKind.Snapshot, snapshots) } };
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            return new { Ok = false };
        }
    }

    private static byte[] Page()
    {
        using var stream = typeof(ReviewServer).Assembly.GetManifestResourceStream("review.html") ?? throw new InvalidOperationException("The correction page is missing from this build.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static async Task<string> Body(HttpListenerRequest request)
    {
        if (request.ContentLength64 is < 0 or > 32 * 1024 * 1024)
        {
            throw new InvalidOperationException("The request is too large.");
        }

        using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    private static Task SendJson(HttpListenerContext context, object value) =>
        Send(context, 200, "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(value, Json));

    private static async Task Send(HttpListenerContext context, int status, string type, byte[] body, string keep = "no-store")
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
