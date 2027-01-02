using System.Diagnostics;
using JunnCardSync;
using Xunit;
using Xunit.Abstractions;

namespace CardSync.Tests;

/// <summary>
/// Runs the reader over real screenshots kept outside the repository. Does nothing unless CARD_SYNC_CAPTURES is set,
/// so GitHub Actions never needs account data.
/// </summary>
public class CaptureCheck(ITestOutputHelper output)
{
    [Theory]
    [InlineData("walk", 0)]
    [InlineData("snaps", 1)]
    public async Task ReadsLocalCaptures(string folder, int kindNumber)
    {
        var root = Environment.GetEnvironmentVariable("CARD_SYNC_CAPTURES");
        if (string.IsNullOrEmpty(root)) return;
        var kind = (CardKind)kindNumber;
        using var http = new HttpClient();
        var catalog = await CatalogClient.LoadAsync(http, "intl");
        var clock = Stopwatch.StartNew();
        var files = Directory.GetFiles(Path.Combine(root, folder), "*.png").Order().ToArray();
        var readings = new CardReading[files.Length];
        var texts = new ScreenText[files.Length];
        var headers = new bool[files.Length];
        Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, index =>
        {
            var reader = new ScreenReader(new WindowsText());
            var image = WindowsText.Decode(File.ReadAllBytes(files[index]));
            headers[index] = reader.HasHeader(image, ScreenReader.HeaderFor(kind));
            texts[index] = reader.ReadCard(kind, image, catalog);
            readings[index] = ReadingBuilder.Build(kind, index, texts[index], catalog);
        });
        ReadingBuilder.FlagRepeats(readings);
        var lines = readings.Select((r, i) => $"{i:000}\t{r.CardId}\t{r.Level}\t{r.Training}\t{r.Rank}\t{r.LiveSkill}\t{r.GekisoSkill}\t{headers[i]}\t{catalog.Find(kind, r.CardId ?? -1)?.Title}\t{texts[i].Title}\t{string.Join(" / ", r.Notes)}\t{texts[i].LevelRow}").ToArray();
        File.WriteAllLines(Path.Combine(root, folder + "-readings.tsv"), lines);
        output.WriteLine($"{files.Length} in {clock.Elapsed.TotalSeconds:0}s, clean {readings.Count(r => r.Notes.Count == 0)}, headers {headers.Count(h => h)}");
        Assert.All(headers, Assert.True);
    }

    [Fact]
    public void ReadsLocalAccountScreens()
    {
        var root = Environment.GetEnvironmentVariable("CARD_SYNC_CAPTURES");
        if (string.IsNullOrEmpty(root)) return;
        var reader = new ScreenReader(new WindowsText());
        var lines = new List<string>();
        foreach (var file in new[] { "15-char-detail", "21-nextchar", "16-bonds", "17-bond-pair", "23-pair", "31-now", "46-band4" })
        {
            var image = WindowsText.Decode(File.ReadAllBytes(Path.Combine(root, file + ".png")));
            var at = new ScreenLayout(image.Width, image.Height);
            foreach (var (name, area) in new[] { ("reward", at.RewardTitle), ("header", at.Header), ("tgw", at.TgwRank), ("name", at.CharacterName), ("crank", at.CharacterRank), ("btitle", at.BondTitle), ("brank", at.BondRank) })
            {
                lines.Add($"{file}\t{name}\twhite [{reader.ReadWhite(image, area)}]\tplain [{reader.ReadPlain(image, area)}]");
            }
        }

        var screens = new AccountScreens(reader);
        foreach (var file in Directory.Exists(Path.Combine(root, "bonds")) ? Directory.GetFiles(Path.Combine(root, "bonds"), "*.png").Order().ToArray() : [])
        {
            var page = screens.Bond(WindowsText.Decode(File.ReadAllBytes(file)));
            lines.Add($"{Path.GetFileNameWithoutExtension(file)}\tbond\t{page?.Title}\t{page?.Rank}");
        }

        foreach (var file in new[] { "15-char-detail", "21-nextchar" })
        {
            lines.Add($"{file}\tcharacter rank\t{screens.CharacterRank(WindowsText.Decode(File.ReadAllBytes(Path.Combine(root, file + ".png"))))}");
        }

        foreach (var file in new[] { "ref-title", "n04", "o0", "ref-news", "ref-home2", "27-home", "09-back2", "10-snap-menu", "13-character", "32-shop", "31-now", "28-profile", "46-band4", "nav" }.Where(file => File.Exists(Path.Combine(root, file + ".png"))))
        {
            var image = WindowsText.Decode(File.ReadAllBytes(Path.Combine(root, file + ".png")));
            lines.Add($"{file}\tplace\t[{screens.Header(image)}]\thome {screens.IsHome(image)}\ttitle {screens.IsTitleScreen(image)}\tnews {screens.IsNewsBox(image)}\treward {screens.IsRewardBox(image)}\tid {screens.PlayerId(image)?.Length}");
        }

        File.WriteAllLines(Path.Combine(root, "account-readings.tsv"), lines);
    }

    /// <summary>Every kind of screen from another device, in a folder of its own.</summary>
    [Fact]
    public async Task ReadsLocalTabletScreens()
    {
        var root = Environment.GetEnvironmentVariable("CARD_SYNC_CAPTURES");
        if (string.IsNullOrEmpty(root) || !Directory.Exists(Path.Combine(root, "tab"))) return;
        using var http = new HttpClient();
        var catalog = await CatalogClient.LoadAsync(http, "intl");
        var icons = await CatalogClient.LoadPieceIconsAsync(http);
        var reader = new ScreenReader(new WindowsText());
        var screens = new AccountScreens(reader);
        var lines = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(root, "tab"), "*.png").Append(Path.Combine(root, "31-now.png")).Where(file => Environment.GetEnvironmentVariable("ONLY") is not { } only || file.Contains(only)).Order())
        {
            var image = WindowsText.Decode(File.ReadAllBytes(file));
            if (image.Width < 2000) continue;
            var at = new ScreenLayout(image.Width, image.Height);
            var header = screens.Header(image);
            var more = header switch
            {
                "Member Details" or "Snapshot Details" => Card(header == "Member Details" ? CardKind.Member : CardKind.Snapshot),
                "Character Details" => $"{reader.ReadWhite(image, at.CharacterName)} {screens.CharacterRank(image)}",
                "Items" => $"{reader.ReadPiece(image)}; {string.Join(", ", at.PieceRows(image).SelectMany(row => row).Select(cell => icons.OrderBy(pair => pair.Value.Difference(image, cell, at.Scale)).Select(pair => $"{pair.Key.Band}{pair.Key.RarityName} {pair.Value.Difference(image, cell, at.Scale):0}").First()))}",
                BandItemWalker.Header => string.Join(", ", screens.BandItems(image, catalog.BandItems).Select(row => $"{row.Item.Name} {row.Level} {row.Ready}")),
                "T.G.W CARD" => $"{screens.TgwRank(image)}",
                _ => $"bond {screens.Bond(image)}"
            };
            lines.Add($"{Path.GetFileNameWithoutExtension(file)}\t[{header}]\thome {screens.IsHome(image)}\ttitle {screens.IsTitleScreen(image)}\tmenu {screens.IsMenu(image)}\tpieces {screens.IsPieceList(image)}\tnews {screens.IsNewsBox(image)}\treward {screens.IsRewardBox(image)}\trankup {screens.RankUpOk(image)} notice {screens.IsNotice(image)} trailer {screens.IsTrailer(image)}\tid {screens.PlayerId(image)?.Length}\t{more}");

            string Card(CardKind kind)
            {
                var text = reader.ReadCard(kind, image, catalog);
                var read = ReadingBuilder.Build(kind, 0, text, catalog);
                return $"{catalog.Find(kind, read.CardId ?? -1)?.Title} level {read.Level} training {read.Training} rank {read.Rank} live {read.LiveSkill} gekiso {read.GekisoSkill} up {string.Join("+", read.Upgrades)} notes {string.Join(" / ", read.Notes)}";
            }
        }

        File.WriteAllLines(Path.Combine(root, "tab-readings.tsv"), lines);
    }

    [Fact]
    public async Task RecognisesLocalPieces()
    {
        var root = Environment.GetEnvironmentVariable("CARD_SYNC_CAPTURES");
        if (string.IsNullOrEmpty(root)) return;
        using var http = new HttpClient();
        var icons = await CatalogClient.LoadPieceIconsAsync(http);
        var lines = new List<string>();
        foreach (var file in new[] { "r2", "s0", "s1", "t0", "s3", "u0" }.Where(file => File.Exists(Path.Combine(root, file + ".png"))))
        {
            var image = WindowsText.Decode(File.ReadAllBytes(Path.Combine(root, file + ".png")));
            var at = new ScreenLayout(image.Width, image.Height);
            foreach (var cell in at.PieceRows(image).SelectMany(row => row))
            {
                var order = icons.Select(pair => (pair.Key, d: pair.Value.Difference(image, cell, at.Scale))).OrderBy(pair => pair.d).ToArray();
                lines.Add($"{file}\t{cell.X},{cell.Y}\tband {order[0].Key.Band} {order[0].Key.RarityName}\t{order[0].d:0.0}\t{order[1].d:0.0}");
            }
        }

        foreach (var file in new[] { "pl_sr", "pl_mmt", "pl_bd", "pl_ikka", "r2", "s0", "s1", "s3", "t0" }.Where(file => File.Exists(Path.Combine(root, file + ".png"))))
        {
            lines.Add($"{file}\tselected\t{new ScreenReader(new WindowsText()).ReadPiece(WindowsText.Decode(File.ReadAllBytes(Path.Combine(root, file + ".png"))))}");
        }

        File.WriteAllLines(Path.Combine(root, "piece-readings.tsv"), lines);
    }
}
