using System.Net;
using System.Text.Json;

namespace JunnCardSync;

internal sealed record SaveRequest(string? PlayerId, int? TgwRank, Dictionary<int, int>? CharacterRanks, Dictionary<int, int>? BondRanks, List<SavedCard>? Cards, Dictionary<int, int>? BandItems = null, int Run = 0);
internal sealed record SavedCard(CardKind Kind, int Index, int? CardId, int? Level, int? Training, int? Rank, int? LiveSkill, int? GekisoSkill, bool Skip, bool Checked = false);
internal sealed record SaveReply(bool Saved, string? Path, string? Json, IReadOnlyList<string> Problems);

/// <summary>
/// The correction page. The run page's server passes its requests on to it, so both share one address and one key.
/// </summary>
internal sealed class ReviewServer(Catalog catalog, IReadOnlyList<CardReading> readings, AccountBonuses bonuses, Func<CardReading, byte[]?> screenshot, PictureStore pictures, string outputFolder, Action<SaveRequest>? kept = null, int run = 0) : LocalServer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly TaskCompletionSource<string> _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes with the file path after the first successful save.</summary>
    public Task<string> Saved => _saved.Task;

    protected override Task Answer(HttpListenerContext context) => Answer(context, context.Request.Url!.AbsolutePath);

    /// <summary>Answers a request whose key was checked already. The path is given apart, because this page can have another address.</summary>
    internal async Task Answer(HttpListenerContext context, string path)
    {
        var request = context.Request;
        switch (request.HttpMethod, path)
        {
            case ("GET", "/"):
                await Send(context, 200, "text/html; charset=utf-8", Page("review.html"));
                break;
            case ("GET", "/data"):
                await SendJson(context, Json, new { catalog.Cards, catalog.Characters, catalog.Bands, catalog.Bonds, catalog.BandItems, catalog.MemberCaps, catalog.SnapshotCaps, Readings = readings, Bonuses = bonuses, Run = run });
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
                await SendJson(context, Json, Save(JsonSerializer.Deserialize<SaveRequest>(await Body(request), Json)!));
                break;
            case ("POST", "/compare"):
                await SendJson(context, Json, Compare(await Body(request)));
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
        kept?.Invoke(request);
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
}
