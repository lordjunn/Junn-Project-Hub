using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JunnCardSync;

internal sealed class AccountBonuses
{
    /// <summary>The 11-digit player ID from the profile screen.</summary>
    public string? PlayerId { get; set; }
    /// <summary>T.G.W card level.</summary>
    public int? TgwRank { get; set; }
    public Dictionary<int, int> CharacterRanks { get; init; } = [];
    public Dictionary<int, int> BondRanks { get; init; } = [];
    public Dictionary<int, int> BandItems { get; init; } = [];
    /// <summary>Band items the game marks as ready to upgrade. Only shown to the user.</summary>
    public HashSet<int> ReadyBandItems { get; init; } = [];
}

/// <summary>Writes Haneoka's documented haneoka-game-save-v1 format.</summary>
internal static partial class GameSave
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>jp or intl for a valid player ID, otherwise null.</summary>
    public static string? ServerFor(string? playerId) =>
        playerId is null || !PlayerId().IsMatch(playerId) ? null : playerId[0] switch { '5' => "jp", '2' or '3' or '4' => "intl", _ => null };

    public static IReadOnlyList<string> Problems(string? playerId, IEnumerable<CardReading> readings, AccountBonuses bonuses, Catalog catalog)
    {
        var problems = new List<string>();
        if (ServerFor(playerId) is null)
        {
            problems.Add("The player ID must be 11 digits and start with 2, 3, 4 or 5.");
        }

        var used = readings.Where(reading => !reading.Skip).ToArray();
        foreach (var reading in used)
        {
            var name = $"{reading.Kind} {reading.Index + 1}";
            var card = reading.CardId is { } id ? catalog.Find(reading.Kind, id) : null;
            if (card is null)
            {
                problems.Add($"{name}: choose the card or skip it.");
                continue;
            }

            if (reading.Level is { } level && catalog.ExpFor(card, level) is null)
            {
                problems.Add($"{name}: level {level} does not exist for this card.");
            }

            var stage = reading.Kind == CardKind.Member ? reading.Training : reading.Rank;
            if (stage is { } value && reading.Level is { } at && catalog.CapForStage(card, value) is { } cap && at > cap)
            {
                problems.Add($"{name}: level {at} is above the cap of {cap}.");
            }

            foreach (var (label, number) in new[] { ("training", reading.Training), ("awakening or limit break", reading.Rank), ("LIVE skill", reading.LiveSkill), ("GEKISO skill", reading.GekisoSkill) })
            {
                if (number is < 1 or > 5)
                {
                    problems.Add($"{name}: {label} must be 1 to 5.");
                }
            }
        }

        foreach (var repeat in used.Where(reading => reading.CardId is not null).GroupBy(reading => (reading.Kind, reading.CardId)).Where(group => group.Count() > 1))
        {
            problems.Add($"{string.Join(" and ", repeat.Select(reading => $"{reading.Kind} {reading.Index + 1}"))} are set to the same card.");
        }

        foreach (var (label, ranks, table) in new[] { ("character rank", bonuses.CharacterRanks, catalog.CharacterRankExp), ("bond rank", bonuses.BondRanks, catalog.BondRankExp) })
        {
            problems.AddRange(ranks.Values.Where(rank => !table.ContainsKey(rank)).Distinct().Select(rank => $"There is no {label} {rank}."));
        }

        foreach (var (id, level) in bonuses.BandItems)
        {
            if (catalog.BandItems.FirstOrDefault(item => item.Id == id) is not { } item)
            {
                problems.Add($"There is no band item {id}.");
            }
            else if (level < 1 || level > item.MostLevel)
            {
                problems.Add($"{item.Name}: the level must be 1 to {item.MostLevel}.");
            }
        }

        if (used.Length == 0 && bonuses.TgwRank is null && bonuses.CharacterRanks.Count == 0 && bonuses.BondRanks.Count == 0 && bonuses.BandItems.Count == 0)
        {
            problems.Add("There is nothing to save.");
        }

        return problems;
    }

    public static string Write(string playerId, IEnumerable<CardReading> readings, AccountBonuses bonuses, Catalog catalog, DateTimeOffset savedAt)
    {
        var used = readings.Where(reading => !reading.Skip).ToArray();
        var problems = Problems(playerId, used, bonuses, catalog);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", problems));
        }

        var player = new JsonObject { ["_profileId"] = playerId };
        AddRows(player, "_memberCards", used.Where(reading => reading.Kind == CardKind.Member).Select(reading => Row(
            ("_masterId", reading.CardId), ("_exp", Exp(reading, catalog)), ("_awakeCount", reading.Training), ("_rank", reading.Rank),
            ("_liveSkillLevel", reading.LiveSkill), ("_performanceSkillLevel", reading.GekisoSkill))));
        AddRows(player, "_supportCards", used.Where(reading => reading.Kind == CardKind.Snapshot).Select(reading => Row(
            ("_masterId", reading.CardId), ("_exp", Exp(reading, catalog)), ("_rank", reading.Rank))));
        AddRows(player, "_characters", bonuses.CharacterRanks.OrderBy(pair => pair.Key).Select(pair => Row(("_masterId", pair.Key), ("_exp", ExpAt(catalog.CharacterRankExp, pair.Value)), ("_rank", pair.Value))));
        AddRows(player, "_characterFriendships", bonuses.BondRanks.OrderBy(pair => pair.Key).Select(pair => Row(("_masterCharacterFriendshipId", pair.Key), ("_exp", ExpAt(catalog.BondRankExp, pair.Value)), ("_rank", pair.Value))));
        AddRows(player, "_bandItems", bonuses.BandItems.OrderBy(pair => pair.Key).Select(pair => Row(("_masterId", pair.Key), ("_level", pair.Value))));
        if (bonuses.TgwRank is { } tgw)
        {
            player["playerModifiers"] = new JsonObject { ["vipRank"] = tgw };
        }

        return new JsonObject
        {
            ["schema"] = "haneoka-game-save-v1",
            ["server"] = ServerFor(playerId),
            ["savedAt"] = savedAt.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            ["player"] = player
        }.ToJsonString(Options);
    }

    /// <summary>Card IDs in an existing account export. Only the two card lists are looked at.</summary>
    public static (HashSet<int> Members, HashSet<int> Snapshots) ReadCardIds(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var player = root.TryGetProperty("player", out var modern) ? modern : root.TryGetProperty("_player", out var older) ? older : root;
        HashSet<int> Ids(string name) => player.TryGetProperty(name, out var rows) && rows.ValueKind == JsonValueKind.Array
            ? rows.EnumerateArray().Where(row => row.TryGetProperty("_masterId", out _)).Select(row => row.GetProperty("_masterId").GetInt32()).ToHashSet()
            : [];
        return (Ids("_memberCards"), Ids("_supportCards"));
    }

    /// <summary>Haneoka's Team Builder ignores a character rank that comes without EXP, although its docs say rank is enough.</summary>
    private static long? ExpAt(IReadOnlyDictionary<int, long> table, int rank) => table.TryGetValue(rank, out var exp) ? exp : null;

    private static long? Exp(CardReading reading, Catalog catalog) =>
        reading.Level is { } level && catalog.Find(reading.Kind, reading.CardId!.Value) is { } card ? catalog.ExpFor(card, level) : null;

    private static JsonObject Row(params (string Name, long? Value)[] fields)
    {
        var row = new JsonObject();
        foreach (var (name, value) in fields.Where(field => field.Value is not null))
        {
            row[name] = value;
        }

        return row;
    }

    private static void AddRows(JsonObject player, string name, IEnumerable<JsonObject> rows)
    {
        var all = rows.ToArray();
        if (all.Length > 0)
        {
            player[name] = new JsonArray([.. all]);
        }
    }

    [GeneratedRegex("^[0-9]{11}$")] private static partial Regex PlayerId();
}
