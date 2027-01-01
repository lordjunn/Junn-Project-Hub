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

        File.WriteAllLines(Path.Combine(root, "account-readings.tsv"), lines);
    }
}
