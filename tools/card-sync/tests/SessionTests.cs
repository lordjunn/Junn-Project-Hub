using System.Net.Http.Json;
using System.Text.Json;
using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

/// <summary>Runs the real steps against an invented device whose every screen reads "Member Details".</summary>
public sealed class SessionTests : IDisposable
{
    private sealed class FakeDevice(int width) : IDevice
    {
        public int Taps, Opened, Pictures, FailAfter = int.MaxValue;
        public bool InFront = true;
        public ScreenImage Capture()
        {
            if (++Pictures > FailAfter) throw new InvalidOperationException("The cable came out.");
            var pixels = new byte[width * 200 * 4];
            Array.Fill(pixels, (byte)(20 + Taps * 30));
            return new(width, 200, pixels) { Png = [(byte)Taps] };
        }
        public bool IsGameInFront() => InFront;
        public void Tap(int x, int y) => Taps++;
        public void Swipe(int a, int b, int c, int d, int e) { }
        public void OpenGame() => Opened++;
        public IRecording StartRecording() => throw new InvalidOperationException("No video here.");
    }

    private sealed class OneText : ITextReader
    {
        public IReadOnlyList<TextLine> Read(ScreenImage image) => [new("Member Details", 0, 0, 100, 30)];
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("card-sync-test").FullName;
    private readonly RunBoard _board = new();
    private readonly HttpClient _http = new();
    private FakeDevice? _device = new(320);
    private readonly Session _session;
    private readonly Runner _runner;
    private int _loads;

    public SessionTests()
    {
        _board.SetDevice(new(DeviceState.Ready, "Test phone"));
        _session = new(_board, () => _device, _ => { _loads++; return ReadingTests.Cards; }, () => throw new HttpRequestException(), () => new OneText(), new(_http, _folder), () => _folder, _ => { });
        _runner = new(_board, _session);
    }

    public void Dispose()
    {
        _board.Stop();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private async Task Members(int limit, bool open = false)
    {
        Assert.Null(_runner.Start(new([Part.Members], OpenScreens: open, MemberLimit: limit)));
        var question = (await RunTests.Until(_board, state => state.Question is not null || state.EndedAt is not null)).Question;
        if (question is not null) _board.GoOn(question.Id);
    }

    private Task<BoardState> Ended() => RunTests.Until(_board, state => state.EndedAt is not null);

    [Fact]
    public async Task AsksForTheScreenThenReadsTheCards()
    {
        Assert.Null(_runner.Start(new([Part.Members], OpenScreens: false, MemberLimit: 2)));
        var state = await RunTests.Until(_board, state => state.Question is not null);
        Assert.Contains("Member List", state.Question!.Text);
        Assert.Equal((0, 0), (_device!.Taps, _device.Opened));
        _board.GoOn(state.Question.Id);
        state = await Ended();
        var members = state.Parts.Single(part => part.Id == Part.Members);
        Assert.Equal((PartState.Done, 2, 2, "2 read", 2), (members.State, members.Count, members.Total, members.Result, members.ToCheck));
        Assert.Equal(1, _device.Taps);
        Assert.Equal(2, Directory.GetFiles(_folder, "member-*.png").Length);
        Assert.Equal([1], _board.Picture!);
    }

    [Fact]
    public async Task ASecondRequestSaysTheGameIsNotInFront()
    {
        _device!.InFront = false;
        await Members(1);
        var state = await RunTests.Until(_board, state => state.Question?.Text.Contains("not in front") == true);
        _device.InFront = true;
        _board.GoOn(state.Question!.Id);
        Assert.Equal(PartState.Done, (await Ended()).Parts.Single(part => part.Id == Part.Members).State);
    }

    [Fact]
    public async Task OnAnUntriedScreenShapeItOpensNothingByItself()
    {
        _device = new(400);
        _runner.Start(new([Part.PlayerId]));
        var home = await RunTests.Until(_board, state => state.Question is not null);
        Assert.False(home.Question!.CanSkip);
        _board.GoOn(home.Question.Id);
        var asked = await RunTests.Until(_board, state => state.Question is { } next && next.Id != home.Question.Id);
        Assert.Contains("stopped tapping", asked.Question!.Text);
        Assert.Equal(0, _device.Taps);
        _board.Skip(Part.PlayerId);
        Assert.Equal(PartState.Skipped, (await Ended()).Parts[0].State);
    }

    [Fact]
    public async Task CardsReadBeforeTheCableCameOutAreKept()
    {
        _device!.FailAfter = 3;
        await Members(50);
        var members = (await Ended()).Parts.Single(part => part.Id == Part.Members);
        Assert.Equal(PartState.Failed, members.State);
        Assert.True(members.Count is 1 or 2);
        Assert.Equal($"{members.Count} read", members.Result);
        Assert.NotNull(_session.Review());
    }

    [Fact]
    public async Task WithoutADeviceTheRunOnlySaysSo()
    {
        _device = null;
        _runner.Start(new([Part.Members]));
        Assert.Contains((await Ended()).Log, line => line.Warn && line.Text.Contains("No phone or tablet"));
        Assert.Null(_session.Review());
    }

    [Fact]
    public async Task SavedCorrectionsAreStillThereAfterwards()
    {
        await Members(1);
        await Ended();
        var old = _session.Review()!;
        Save(old, 1, level: 60);
        Assert.Equal(0, _board.State.Parts.Single(part => part.Id == Part.Members).ToCheck);
        var (level, done, player) = await Shown(_session.Review()!);
        Assert.Equal((60, true, "30000000001"), (level, done, player));

        // The page from before this run must not put its values on the new cards.
        await Members(1);
        await Ended();
        Assert.Equal(1, _loads);
        Save(old, 1, level: 55);
        Assert.Equal((null, false), ((await Shown(_session.Review()!)).Level, _board.State.Parts.Single(part => part.Id == Part.Members).ToCheck == 0));
    }

    private static void Save(ReviewServer page, int run, int level)
    {
        var request = new SaveRequest("30000000001", null, null, null, [new(CardKind.Member, 0, 1, level, 3, 1, 1, 1, false, Checked: true)], null, run);
        Assert.True(page.Save(request).Saved);
    }

    private async Task<(int? Level, bool Checked, string? Player)> Shown(ReviewServer page)
    {
        using (page)
        {
            var address = new Uri(page.Start());
            var data = await _http.GetFromJsonAsync<JsonElement>($"http://{address.Authority}/data{address.Query}");
            var card = data.GetProperty("readings")[0];
            return (card.GetProperty("level").ValueKind == JsonValueKind.Number ? card.GetProperty("level").GetInt32() : null, card.GetProperty("checked").GetBoolean(), data.GetProperty("bonuses").GetProperty("playerId").GetString());
        }
    }
}
