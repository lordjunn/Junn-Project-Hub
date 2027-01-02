using System.Text.Json;

namespace JunnCardSync;

internal enum CardKind { Member, Snapshot }

internal sealed record CatalogCard(
    CardKind Kind, int Id, string Title, string Name, int Rarity, int LevelGroup, int RankGroup, int Pfm, int Tec, int Vis)
{
    public int CharacterId { get; init; }
    /// <summary>Everyone on the card. A group snapshot has several.</summary>
    public IReadOnlyList<int> CharacterIds { get; init; } = [];
}

internal sealed record LevelRow(int Group, int Level, long Exp);

/// <summary>A growth stage and the level cap it unlocks. Key is rarity for members, rank group for snapshots.</summary>
internal sealed record CapRow(int Key, int Stage, int Cap);

internal sealed record Character(int Id, string Name, int Band = 0);

internal sealed record Band(int Id, string Name);

/// <summary>An instrument or similar, such as "Tomori's Mic". It raises the whole band a little with each level.</summary>
internal sealed record BandItem(int Id, string Name, int Band, int Place, int MostLevel, int CharacterId = 0);

internal sealed record Bond(int Id, int First, int Second)
{
    public int PartnerOf(int character) => character == First ? Second : First;
}

/// <summary>Haneoka's public card list and growth tables. Contains no account data.</summary>
internal sealed record Catalog(
    IReadOnlyList<CatalogCard> Cards,
    IReadOnlyList<LevelRow> MemberLevels,
    IReadOnlyList<LevelRow> SnapshotLevels,
    IReadOnlyList<CapRow> MemberCaps,
    IReadOnlyList<CapRow> SnapshotCaps)
{
    public IReadOnlyList<Character> Characters { get; init; } = [];
    public IReadOnlyList<Bond> Bonds { get; init; } = [];
    public IReadOnlyList<Band> Bands { get; init; } = [];
    public IReadOnlyList<BandItem> BandItems { get; init; } = [];

    /// <summary>EXP at which each character rank and bond rank starts.</summary>
    public IReadOnlyDictionary<int, long> CharacterRankExp { get; init; } = new Dictionary<int, long>();
    public IReadOnlyDictionary<int, long> BondRankExp { get; init; } = new Dictionary<int, long>();

    /// <summary>Pieces needed to reach each awakening stage.</summary>
    public IReadOnlyDictionary<int, int> AwakenPieces { get; init; } = new Dictionary<int, int>();

    public CatalogCard? Find(CardKind kind, int id) => Cards.FirstOrDefault(card => card.Kind == kind && card.Id == id);

    /// <summary>The smallest cumulative EXP that reaches a level.</summary>
    public long? ExpFor(CatalogCard card, int level) =>
        (card.Kind == CardKind.Member ? MemberLevels : SnapshotLevels)
            .FirstOrDefault(row => row.Group == card.LevelGroup && row.Level == level)?.Exp;

    /// <summary>Training stage (members) or limit break (snapshots) that gives this level cap.</summary>
    public int? StageForCap(CatalogCard card, int cap)
    {
        var (rows, key) = card.Kind == CardKind.Member ? (MemberCaps, card.Rarity) : (SnapshotCaps, card.RankGroup);
        return rows.FirstOrDefault(row => row.Key == key && row.Cap == cap)?.Stage;
    }

    public int? CapForStage(CatalogCard card, int stage)
    {
        var (rows, key) = card.Kind == CardKind.Member ? (MemberCaps, card.Rarity) : (SnapshotCaps, card.RankGroup);
        return rows.FirstOrDefault(row => row.Key == key && row.Stage == stage)?.Cap;
    }
}

internal static class CatalogClient
{
    private const string Api = "https://haneoka.org/api/v1/";
    private const int EnglishIndex = 1;

    public static async Task<Catalog> LoadAsync(HttpClient http, string server, CancellationToken cancel = default)
    {
        var cards = new List<CatalogCard>();
        await foreach (var value in ReadAll(http, "cards", server, cancel))
        {
            cards.Add(ParseCard(CardKind.Member, value));
        }

        await foreach (var value in ReadAll(http, "support-cards", server, cancel))
        {
            cards.Add(ParseCard(CardKind.Snapshot, value));
        }

        var characters = new List<Character>();
        await foreach (var value in ReadAll(http, "characters", server, cancel))
        {
            characters.Add(new(value.GetProperty("characterId").GetInt32(), English(value.GetProperty("characterName")), value.TryGetProperty("bandId", out var band) && band.ValueKind == JsonValueKind.Number ? band.GetInt32() : 0));
        }

        var bands = new List<Band>();
        await foreach (var value in ReadAll(http, "bands", server, cancel))
        {
            bands.Add(new(value.GetProperty("bandId").GetInt32(), English(value.GetProperty("bandName"))));
        }

        var bonds = new List<Bond>();
        await foreach (var value in ReadAll(http, "friendships", server, cancel))
        {
            var pair = value.GetProperty("characterIds").EnumerateArray().Select(id => id.GetInt32()).ToArray();
            if (pair.Length == 2)
            {
                bonds.Add(new(value.GetProperty("raw").GetProperty("_id").GetInt32(), pair[0], pair[1]));
            }
        }

        var items = new List<BandItem>();
        await foreach (var value in ReadAll(http, "band-items", server, cancel))
        {
            items.Add(ParseBandItem(value, characters));
        }

        using var growth = JsonDocument.Parse(await http.GetStringAsync(Url("progression", server), cancel));
        return ParseGrowth(growth.RootElement, cards) with { Characters = characters, Bands = bands, Bonds = bonds, BandItems = [.. items.OrderBy(item => item.Band).ThenBy(item => item.Place)] };
    }

    /// <summary>The public pictures of all general and band pieces.</summary>
    public static async Task<IReadOnlyDictionary<GeneralPiece, PieceIcon>> LoadPieceIconsAsync(HttpClient http)
    {
        var icons = new Dictionary<GeneralPiece, PieceIcon>();
        foreach (var piece in GeneralPiece.All)
        {
            var picture = await http.GetByteArrayAsync($"https://haneoka.org/assets/intl/Assets/AddressableResources/Item/piece/item_icon_piece_{piece.Picture:000}.png");
            icons[piece] = new PieceIcon(WindowsText.Decode(picture, transparency: true));
        }

        return icons;
    }

    /// <summary>The list of levels gives the highest one. The list of effects is longer, so it must not be used for that.</summary>
    internal static BandItem ParseBandItem(JsonElement value, IReadOnlyList<Character> characters)
    {
        string name = English(value.GetProperty("name")), owner = name.Split("'s ")[0];
        var band = value.GetProperty("bandId").GetInt32();
        return new(
            value.GetProperty("bandItemId").GetInt32(), name, band, value.GetProperty("displayOrder").GetInt32(),
            value.GetProperty("levels").EnumerateArray().Max(level => Int(level, "level")),
            characters.FirstOrDefault(character => character.Band == band && character.Name.Split(' ', '/').Contains(owner))?.Id ?? 0);
    }

    internal static CatalogCard ParseCard(CardKind kind, JsonElement value)
    {
        var member = kind == CardKind.Member;
        var raw = value.GetProperty("raw");
        var main = value.TryGetProperty("characterId", out var character) && character.ValueKind == JsonValueKind.Number ? character.GetInt32() : 0;
        return new CatalogCard(
            kind,
            value.GetProperty(member ? "cardId" : "supportCardId").GetInt32(),
            English(value.GetProperty("prefix")),
            English(value.GetProperty("cardName")),
            value.GetProperty("rarity").GetInt32(),
            value.GetProperty(member ? "memberCardLevelGroup" : "supportCardLevelGroup").GetInt32(),
            value.GetProperty(member ? "memberCardRankGroup" : "supportCardRankGroup").GetInt32(),
            raw.GetProperty("_performancePowerMax").GetInt32(),
            raw.GetProperty("_technicPowerMax").GetInt32(),
            raw.GetProperty("_visualPowerMax").GetInt32())
        {
            CharacterId = main,
            CharacterIds = value.TryGetProperty("characterIds", out var everyone) && everyone.ValueKind == JsonValueKind.Array ? [.. everyone.EnumerateArray().Select(id => id.GetInt32())] : main == 0 ? [] : [main]
        };
    }

    internal static Catalog ParseGrowth(JsonElement root, IReadOnlyList<CatalogCard> cards)
    {
        static List<LevelRow> Levels(JsonElement rows) => rows.EnumerateArray()
            .Select(row => new LevelRow(Int(row, "group"), Int(row, "level"), row.GetProperty("exp").GetInt64())).ToList();
        static List<CapRow> Caps(JsonElement rows, string key, string stage) => rows.EnumerateArray()
            .Select(row => row.GetProperty("raw"))
            .Select(raw => new CapRow(Int(raw, key), Int(raw, stage), Int(raw, "_limitLevel"))).ToList();
        static Dictionary<int, long> Ranks(JsonElement rows) => rows.EnumerateArray().ToDictionary(row => Int(row, "rank"), row => row.GetProperty("exp").GetInt64());
        return new Catalog(
            cards,
            Levels(root.GetProperty("memberCardLevels")),
            Levels(root.GetProperty("supportCardLevels")),
            Caps(root.GetProperty("memberCardLevelLimits"), "_rarity", "_awakeCount"),
            Caps(root.GetProperty("supportCardRanks"), "_group", "_rank"))
        {
            CharacterRankExp = Ranks(root.GetProperty("characterRanks")),
            BondRankExp = Ranks(root.GetProperty("friendshipRanks")),
            AwakenPieces = root.GetProperty("memberCardRanks").EnumerateArray().Select(row => row.GetProperty("raw")).ToDictionary(raw => Int(raw, "_rank"), raw => Int(raw, "_requiredRankUpItemCount"))
        };
    }

    private static int Int(JsonElement row, string name) => row.GetProperty(name).GetInt32();

    private static string English(JsonElement names)
    {
        var all = names.EnumerateArray().Select(name => name.ValueKind == JsonValueKind.String ? name.GetString() : null).ToArray();
        return (all.Length > EnglishIndex && !string.IsNullOrEmpty(all[EnglishIndex]) ? all[EnglishIndex] : all.FirstOrDefault(name => !string.IsNullOrEmpty(name))) ?? "";
    }

    private static string Url(string path, string server) =>
        Api + path + (server == "jp" ? (path.Contains('?') ? "&" : "?") + "server=jp" : "");

    private static async IAsyncEnumerable<JsonElement> ReadAll(
        HttpClient http, string resource, string server,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        string? cursor = null;
        for (var page = 0; page < 200; page++)
        {
            var path = $"{resource}?limit=100" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            using var document = JsonDocument.Parse(await http.GetStringAsync(Url(path, server), cancel));
            foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
            {
                yield return item.GetProperty("value").Clone();
            }

            cursor = document.RootElement.TryGetProperty("nextCursor", out var next) ? next.GetString() : null;
            if (string.IsNullOrEmpty(cursor))
            {
                yield break;
            }
        }

        throw new InvalidOperationException($"Haneoka's {resource} list did not end.");
    }
}
