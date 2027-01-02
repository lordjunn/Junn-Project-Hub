using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public sealed class ReviewServerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("card-sync-test").FullName;
    private readonly ReviewServer _server;
    private readonly HttpClient _http = new();
    private readonly FakeSite _site = new();
    private readonly Uri _page;

    public ReviewServerTests()
    {
        CardReading[] readings = [new() { Kind = CardKind.Member, Index = 0, CardId = 1, Level = 60, Training = 3 }];
        _server = new(ReadingTests.Cards, readings, new() { TgwRank = 4 }, _ => [1, 2, 3], new(new HttpClient(_site), Path.Combine(_folder, "pictures")), _folder);
        _page = new(_server.Start());
    }

    public void Dispose()
    {
        _server.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string At(string path, string extra = "") => $"http://{_page.Authority}{path}{_page.Query}{extra}";

    /// <summary>Windows reserves many ports, so a random one is sometimes refused. The next try has to work.</summary>
    [Fact]
    public void StartsEvenWhenSomePortsAreRefused()
    {
        for (var run = 0; run < 400; run++)
        {
            using var server = new ReviewServer(ReadingTests.Cards, [], new(), _ => null, new(_http, _folder), _folder);
            Assert.StartsWith("http://localhost:", server.Start());
        }
    }

    [Fact]
    public async Task ServesThePageDataAndPictures()
    {
        Assert.Contains("Check your cards", await _http.GetStringAsync(_page));
        var data = await _http.GetFromJsonAsync<JsonElement>(At("/data"));
        Assert.Equal(60, data.GetProperty("readings")[0].GetProperty("level").GetInt32());
        Assert.Equal(4, data.GetProperty("bonuses").GetProperty("tgwRank").GetInt32());
        Assert.Equal([1, 2, 3], await _http.GetByteArrayAsync(At("/image", "&kind=Member&index=0")));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/image", "&kind=Member&index=9"))).StatusCode);
    }

    private sealed class FakeSite : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public byte[]? Answer = [0x89, 0x50, 0x4E, 0x47, 1];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Asked.Add(request.RequestUri!.ToString());
            return Task.FromResult(Answer is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new(HttpStatusCode.OK) { Content = new ByteArrayContent(Answer) });
        }
    }

    [Fact]
    public async Task PicturesAreFetchedOnceAndKept()
    {
        for (var time = 0; time < 3; time++)
        {
            var reply = await _http.GetAsync(At("/picture", "&name=face-7"));
            Assert.Equal("image/png", reply.Content.Headers.ContentType!.MediaType);
        }

        Assert.Equal("https://haneoka.org/img/160/assets/intl/Assets/AddressableResources/Character/Image/7/character_face_icon.png", Assert.Single(_site.Asked));
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync(At("/picture", "&name=rarity-4"))).StatusCode);
    }

    [Fact]
    public async Task AMissingPictureIsSimplyNotThere()
    {
        _site.Answer = null;
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/picture", "&name=face-7"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/picture", "&name=face-7"))).StatusCode);
        Assert.Single(_site.Asked);
    }

    [Fact]
    public async Task SomethingThatIsNotAPictureIsNotKept()
    {
        _site.Answer = "<html>"u8.ToArray();
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/picture", "&name=rarity-3"))).StatusCode);
        Assert.False(Directory.Exists(Path.Combine(_folder, "pictures")));
    }

    [Theory]
    [InlineData("face-07")]
    [InlineData("face-..%2F7")]
    [InlineData("face-7-1")]
    [InlineData("rarity-5")]
    [InlineData("..%2Fsave")]
    [InlineData("")]
    public async Task OtherPictureNamesAreRefused(string name)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(At("/picture", "&name=" + name))).StatusCode);
        Assert.Empty(_site.Asked);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/data")]
    [InlineData("/data?key=wrong")]
    public async Task RefusesRequestsWithoutTheKey(string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync($"http://{_page.Authority}{path}")).StatusCode);

    [Fact]
    public async Task RefusesAnotherHostName()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _page);
        request.Headers.Host = "example.com";
        Assert.NotEqual(HttpStatusCode.OK, (await _http.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task SavesCorrectedCards()
    {
        var reply = await Save("""{"playerId":"30000000001","tgwRank":5,"characterRanks":{"7":12},"bondRanks":{},"bandItems":{"11":16},"cards":[{"kind":0,"index":0,"cardId":2,"level":55,"training":3,"rank":1,"liveSkill":2,"gekisoSkill":null,"skip":false}]}""");
        Assert.True(reply.GetProperty("saved").GetBoolean());
        var player = JsonDocument.Parse(await File.ReadAllTextAsync(reply.GetProperty("path").GetString()!)).RootElement.GetProperty("player");
        Assert.Equal((2, 250000), (player.GetProperty("_memberCards")[0].GetProperty("_masterId").GetInt32(), player.GetProperty("_memberCards")[0].GetProperty("_exp").GetInt32()));
        Assert.Equal(16, player.GetProperty("_bandItems")[0].GetProperty("_level").GetInt32());
        Assert.Equal(5, player.GetProperty("playerModifiers").GetProperty("vipRank").GetInt32());
        Assert.True(_server.Saved.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task ExplainsProblemsInsteadOfSaving()
    {
        var reply = await Save("""{"playerId":"","cards":[{"kind":0,"index":0,"cardId":null,"skip":false}]}""");
        Assert.False(reply.GetProperty("saved").GetBoolean());
        Assert.Equal(2, reply.GetProperty("problems").GetArrayLength());
        Assert.Empty(Directory.GetFiles(_folder, "*.json"));
    }

    [Fact]
    public async Task ComparesWithAnOlderExport()
    {
        var reply = await (await _http.PostAsync(At("/compare"), new StringContent("""{"_player":{"_memberCards":[{"_masterId":3}],"_supportCards":[]}}"""))).Content.ReadFromJsonAsync<JsonElement>();
        var members = reply.GetProperty("parts")[0];
        Assert.Equal("Paper Lanterns (Aoi Tanaka)", members.GetProperty("missed")[0].GetString());
        Assert.Equal("Morning Encore (Aoi Tanaka)", members.GetProperty("added")[0].GetString());
        Assert.False((await (await _http.PostAsync(At("/compare"), new StringContent("nope"))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ok").GetBoolean());
    }

    private async Task<JsonElement> Save(string json) =>
        await (await _http.PostAsync(At("/save"), new StringContent(json))).Content.ReadFromJsonAsync<JsonElement>();
}
