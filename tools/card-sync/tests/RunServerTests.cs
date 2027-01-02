using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public sealed class RunServerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("card-sync-test").FullName;
    private readonly RunBoard _board = new();
    private readonly FakeSteps _steps;
    private readonly RunServer _server;
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private readonly Uri _page;
    private readonly List<string> _did = [];

    public RunServerTests()
    {
        _board.SetDevice(new(DeviceState.Ready, "Test phone"));
        _steps = new(_board);
        _server = new(_board, new(_board, _steps), _steps, serial => _did.Add("device " + serial), () => _did.Add("look"), () => _did.Add("folder"));
        _page = new(_server.Start());
    }

    public void Dispose()
    {
        _board.Stop();
        _server.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string At(string path, string extra = "") => $"http://{_page.Authority}{path}{_page.Query}{extra}";
    private Task<HttpResponseMessage> Post(string path, string json = "{}") => _http.PostAsync(At(path), new StringContent(json));
    private async Task<string?> Start(string json) => (await (await Post("/start", json)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("problem").GetString();

    [Fact]
    public async Task ServesThePageAndTheState()
    {
        Assert.Contains("use it at your own risk", await _http.GetStringAsync(_page));
        var state = await _http.GetFromJsonAsync<JsonElement>(At("/state"));
        Assert.Equal(("ready", "Test phone"), (state.GetProperty("device").GetProperty("state").GetString(), state.GetProperty("device").GetProperty("name").GetString()));
        Assert.Equal(["playerId", "tgwLevel", "bandItems", "ranks", "members", "snapshots"], state.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("id").GetString()));
    }

    [Theory]
    [InlineData("/start")]
    [InlineData("/stop")]
    [InlineData("/skip")]
    [InlineData("/go-on")]
    [InlineData("/device")]
    [InlineData("/look")]
    [InlineData("/folder")]
    [InlineData("/save")]
    public async Task NothingIsStartedOrStoppedWithoutTheKeyOrByALink(string path)
    {
        var body = """{"parts":["playerId"],"serial":"A"}""";
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.PostAsync($"http://{_page.Authority}{path}", new StringContent(body))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.PostAsync($"http://{_page.Authority}{path}?key=wrong", new StringContent(body))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At(path))).StatusCode);
        using var other = new HttpRequestMessage(HttpMethod.Post, At(path)) { Content = new StringContent(body) };
        other.Headers.Host = "example.com";
        Assert.NotEqual(HttpStatusCode.OK, (await _http.SendAsync(other)).StatusCode);
        Assert.Empty(_did);
        Assert.Null(_board.State.StartedAt);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/state")]
    [InlineData("/screen")]
    [InlineData("/check")]
    public async Task NothingIsShownWithoutTheKey(string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync($"http://{_page.Authority}{path}")).StatusCode);

    [Fact]
    public async Task StartsWithTheChoicesOfThePage()
    {
        Assert.Null(await Start("""{"parts":["members","snapshots"],"server":"jp","openScreens":false,"bonds":false,"pieces":false,"video":true,"memberLimit":7,"snapshotLimit":null}"""));
        await RunTests.Until(_board, state => state.EndedAt is not null);
        Assert.Equal([Part.Members, Part.Snapshots], _steps.Asked);
        Assert.Equal(("jp", false, false, false, true, 7, null), (_steps.Options!.Server, _steps.Options.OpenScreens, _steps.Options.Bonds, _steps.Options.Pieces, _steps.Options.Video, _steps.Options.MemberLimit, _steps.Options.SnapshotLimit));
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"parts":["everything"]}""")]
    [InlineData("""{"parts":[0]}""")]
    public async Task AnOddRequestStartsNothing(string body)
    {
        Assert.NotNull(await Start(body));
        Assert.Null(_board.State.StartedAt);
    }

    [Fact]
    public async Task AQuestionIsAnsweredAndARunIsStopped()
    {
        _steps.Does[Part.PlayerId] = () => { _board.Ask("Open it."); return true; };
        _steps.Does[Part.TgwLevel] = () => { _board.Ask("Open that."); return true; };
        await Start("""{"parts":["playerId","tgwLevel"]}""");
        var question = (await RunTests.Until(_board, state => state.Question is not null)).Question!;
        await Post("/go-on", $$"""{"question":{{question.Id}}}""");
        await RunTests.Until(_board, state => state.Question is { } next && next.Id != question.Id);

        // A page that waits for news must not hold up its own Stop button.
        var waiting = _http.GetAsync(At("/state", $"&seen={_board.State.Version}"));
        await Task.Delay(100);
        Assert.False(waiting.IsCompleted);
        Assert.Equal(HttpStatusCode.NoContent, (await Post("/stop")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await waiting.WaitAsync(TimeSpan.FromSeconds(5))).StatusCode);
        var state = await RunTests.Until(_board, state => state.EndedAt is not null);
        Assert.Equal((PartState.Done, PartState.Stopped), (state.Parts[0].State, state.Parts[1].State));
    }

    [Fact]
    public async Task PassesOnTheSmallerButtons()
    {
        await Post("/device", """{"serial":"B"}""");
        await Post("/look");
        await Post("/folder");
        await Post("/device", "{}");
        Assert.Equal(["device B", "look", "folder"], _did);
    }

    [Fact]
    public async Task ShowsTheLastPicture()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/screen"))).StatusCode);
        _board.Show([1, 2, 3]);
        Assert.Equal([1, 2, 3], await _http.GetByteArrayAsync(At("/screen")));
        Assert.Equal(1, _board.State.Picture);
        _board.Begin([Part.PlayerId]);
        Assert.Equal(0, _board.State.Picture);
    }

    [Fact]
    public async Task TheCorrectionPageOpensOnlyWithResultsAndNotDuringARun()
    {
        var home = (await _http.GetAsync(At("/check"))).Headers.Location!.ToString();
        Assert.Equal("/" + _page.Query, home);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/data"))).StatusCode);

        CardReading[] readings = [new() { Kind = CardKind.Member, Index = 0, CardId = 1, Level = 60, Training = 3 }];
        _steps.Reviews = () => new(ReadingTests.Cards, readings, new(), _ => [9], new(_http, _folder), _folder);
        Assert.Contains("Check your cards", await _http.GetStringAsync(At("/check")));
        Assert.Equal(60, (await _http.GetFromJsonAsync<JsonElement>(At("/data"))).GetProperty("readings")[0].GetProperty("level").GetInt32());
        Assert.Equal([9], await _http.GetByteArrayAsync(At("/image", "&kind=Member&index=0")));
        var saved = await (await Post("/save", """{"playerId":"30000000001","cards":[{"kind":0,"index":0,"cardId":1,"level":60,"training":3,"skip":false}]}""")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(saved.GetProperty("saved").GetBoolean());

        _steps.Does[Part.PlayerId] = () => { _board.Ask("Open it."); return true; };
        await Start("""{"parts":["playerId"]}""");
        await RunTests.Until(_board, state => state.Question is not null);
        Assert.Equal(HttpStatusCode.Redirect, (await _http.GetAsync(At("/check"))).StatusCode);
    }
}
