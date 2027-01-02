using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

/// <summary>Steps that do what a test tells them to. Nothing here is a phone.</summary>
internal sealed class FakeSteps(RunBoard board) : IRunSteps
{
    public List<Part> Asked { get; } = [];
    public Dictionary<Part, Func<bool>> Does { get; } = [];
    public Action Prepares = () => { };
    public Func<ReviewServer?> Reviews = () => null;
    public RunOptions? Options;

    public void Prepare(RunOptions options)
    {
        Options = options;
        Prepares();
    }

    public bool Read(Part part, RunOptions options)
    {
        Asked.Add(part);
        var finished = !Does.TryGetValue(part, out var does) || does();
        board.Result(part, "Read");
        return finished;
    }

    public ReviewServer? Review() => Reviews();
}

public class RunTests
{
    private readonly RunBoard _board = new();
    private readonly FakeSteps _steps;
    private readonly Runner _runner;

    public RunTests()
    {
        _board.SetDevice(new(DeviceState.Ready, "Test phone"));
        _steps = new(_board);
        _runner = new(_board, _steps);
    }

    internal static async Task<BoardState> Until(RunBoard board, Func<BoardState, bool> ready)
    {
        for (var end = DateTime.UtcNow.AddSeconds(15); DateTime.UtcNow < end;)
        {
            var state = board.State;
            if (ready(state))
            {
                return state;
            }

            await Task.Delay(5);
        }

        throw new TimeoutException("The run did not get there.");
    }

    private Task<BoardState> Ended() => Until(_board, state => state.EndedAt is not null);
    private PartState StateOf(Part part) => _board.State.Parts.Single(view => view.Id == part).State;

    [Fact]
    public async Task ReadsTheChosenPartsInTheOrderOfThePage()
    {
        Assert.Equal(Enum.GetValues<Part>(), _board.State.Parts.Select(part => part.Id));
        Assert.Null(_runner.Start(new([Part.Members, Part.PlayerId, Part.Members])));
        var state = await Ended();
        Assert.Equal([Part.Members, Part.PlayerId], _steps.Asked);
        // The list shows what is read from top to bottom, and the parts that were not chosen below it.
        Assert.Equal([Part.Members, Part.PlayerId, Part.TgwLevel, Part.BandItems, Part.Ranks, Part.Snapshots], state.Parts.Select(part => part.Id));
        Assert.Equal([PartState.Done, PartState.Done, PartState.Unchosen, PartState.Unchosen, PartState.Unchosen, PartState.Unchosen], state.Parts.Select(part => part.State));
        Assert.False(state.StoppedByUser);
    }

    [Fact]
    public async Task AFailedPartDoesNotStopTheNextOne()
    {
        _steps.Does[Part.PlayerId] = () => throw new InvalidOperationException("cable");
        _steps.Does[Part.TgwLevel] = () => false;
        _runner.Start(new([Part.PlayerId, Part.TgwLevel, Part.Ranks]));
        var state = await Ended();
        Assert.Equal((PartState.Failed, PartState.Failed, PartState.Done), (StateOf(Part.PlayerId), StateOf(Part.TgwLevel), StateOf(Part.Ranks)));
        Assert.Contains(state.Log, line => line.Warn && line.Text.Contains("cable"));
    }

    [Fact]
    public async Task StopEndsTheWholeRun()
    {
        _steps.Does[Part.PlayerId] = () => { _board.Stop(); return !_board.EndAsked; };
        _runner.Start(new([Part.PlayerId, Part.TgwLevel]));
        var state = await Ended();
        Assert.Equal([Part.PlayerId], _steps.Asked);
        Assert.Equal((PartState.Stopped, PartState.NotReached), (StateOf(Part.PlayerId), StateOf(Part.TgwLevel)));
        Assert.True(state.StoppedByUser);
    }

    [Fact]
    public async Task SkipEndsOnlyThePartItNames()
    {
        _steps.Does[Part.PlayerId] = () =>
        {
            _board.Skip(Part.Members);
            Assert.False(_board.EndAsked);
            _board.Skip(Part.PlayerId);
            return !_board.EndAsked;
        };
        _steps.Does[Part.TgwLevel] = () => !_board.EndAsked;
        _runner.Start(new([Part.PlayerId, Part.TgwLevel]));
        await Ended();
        Assert.Equal((PartState.Skipped, PartState.Done), (StateOf(Part.PlayerId), StateOf(Part.TgwLevel)));
    }

    [Fact]
    public async Task AQuestionWaitsForItsOwnAnswer()
    {
        var wanted = 0;
        _board.WantsUser += () => Interlocked.Increment(ref wanted);
        _steps.Does[Part.PlayerId] = () => { _board.Ask("Open it."); _board.Ask("And this."); return true; };
        _runner.Start(new([Part.PlayerId]));
        var first = (await Until(_board, state => state.Question is not null)).Question!;
        Assert.Equal(("Open it.", true), (first.Text, first.CanSkip));
        _board.GoOn(first.Id);
        var second = (await Until(_board, state => state.Question is { } question && question.Id != first.Id)).Question!;
        _board.GoOn(first.Id);
        await Task.Delay(50);
        Assert.Equal(second, _board.State.Question);
        _board.GoOn(second.Id);
        Assert.Null((await Ended()).Question);
        Assert.Equal(PartState.Done, StateOf(Part.PlayerId));
        await Until(_board, _ => wanted == 3);
    }

    [Fact]
    public async Task StopAndSkipAlsoEndAQuestion()
    {
        foreach (var part in new[] { Part.PlayerId, Part.TgwLevel }) _steps.Does[part] = () => { _board.Ask("Open it."); return true; };
        _runner.Start(new([Part.PlayerId, Part.TgwLevel]));
        await Until(_board, state => state.Question is not null);
        _board.Skip(Part.PlayerId);
        await Until(_board, state => state.Question is not null && state.Parts[1].State == PartState.Reading);
        _board.Stop();
        await Ended();
        Assert.Equal((PartState.Skipped, PartState.Stopped), (StateOf(Part.PlayerId), StateOf(Part.TgwLevel)));
    }

    [Fact]
    public async Task ARunThatCannotBeginSaysWhy()
    {
        _steps.Prepares = () => throw new HttpRequestException("no internet");
        _runner.Start(new([Part.PlayerId]));
        var state = await Ended();
        Assert.Empty(_steps.Asked);
        Assert.Contains(state.Log, line => line.Warn && line.Text.Contains("no internet"));
        Assert.Equal(PartState.NotReached, StateOf(Part.PlayerId));
    }

    [Fact]
    public async Task OnlyOneRunAtATime()
    {
        using var hold = new ManualResetEventSlim();
        _steps.Does[Part.PlayerId] = () => { hold.Wait(); return true; };
        Assert.Null(_runner.Start(new([Part.PlayerId])));
        Assert.NotNull(_runner.Start(new([Part.PlayerId])));
        hold.Set();
        await Ended();
        Assert.Single(_steps.Asked);
        Assert.Null(_runner.Start(new([Part.TgwLevel])));
    }

    [Fact]
    public void RefusesChoicesThatMakeNoSense()
    {
        Assert.NotNull(_runner.Start(new([])));
        Assert.NotNull(_runner.Start(new(null!)));
        Assert.NotNull(_runner.Start(new([(Part)99])));
        Assert.NotNull(_runner.Start(new([Part.Members], Server: "other")));
        Assert.NotNull(_runner.Start(new([Part.Members], MemberLimit: 0)));
        Assert.NotNull(_runner.Start(new([Part.Members], SnapshotLimit: CardWalker.MostCards + 1)));
        _board.SetDevice(new(DeviceState.None));
        Assert.NotNull(_runner.Start(new([Part.Members])));
        Assert.Null(_board.State.StartedAt);
    }

    [Fact]
    public async Task ResultsOfTwoServersAreNotMixed()
    {
        _steps.Prepares = () => _board.SetServer("intl");
        _runner.Start(new([Part.PlayerId]));
        await Ended();
        Assert.NotNull(_runner.Start(new([Part.PlayerId], Server: "jp")));
        Assert.Null(_runner.Start(new([Part.PlayerId])));
    }

    [Fact]
    public async Task WaitingForNewsEndsWhenSomethingChanges()
    {
        var waiting = _board.After(_board.State.Version, TimeSpan.FromSeconds(30));
        Assert.False(waiting.IsCompleted);
        _board.Say("News.");
        Assert.Equal("News.", (await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Log[^1].Text);
        Assert.Equal(_board.State.Version, (await _board.After(_board.State.Version, TimeSpan.Zero)).Version);
    }

    [Fact]
    public async Task KnowsWhetherAPageIsOpen()
    {
        var soon = TimeSpan.FromMilliseconds(80);
        Assert.False(await _board.IsWatched(soon));
        var page = _board.After(_board.State.Version, TimeSpan.FromSeconds(30));
        _board.Say("News.");
        await page;
        Assert.False(await _board.IsWatched(soon));
        page = _board.After(_board.State.Version, TimeSpan.FromSeconds(30));
        Assert.True(await _board.IsWatched(soon));
        _board.Say("More.");
        await page;
    }

    [Fact]
    public void LinesKeepTheRealTime()
    {
        var now = new DateTimeOffset(2027, 1, 2, 14, 30, 0, TimeSpan.FromHours(8));
        var board = new RunBoard(() => now);
        board.Begin([Part.PlayerId]);
        now = now.AddSeconds(112);
        board.Say("Read.");
        Assert.Equal((now, now.AddSeconds(-112)), (board.State.Log[0].At, board.State.StartedAt));
    }
}

public class DeviceTests
{
    private readonly RunBoard _board = new();
    private IReadOnlyList<AdbDevice> _devices = [];
    private DeviceFinder Finder() => new(_board, () => _devices);

    private static AdbDevice Device(string serial, string state = "device") => new(serial, state, "Model_" + serial);

    [Fact]
    public void ReadsAdbsList()
    {
        var found = AdbPhone.ParseDevices("* daemon started successfully\r\nList of devices attached\r\nDEMO1   device product:x model:Test_Phone device:y transport_id:1\r\nDEMO2   unauthorized transport_id:2\r\n\r\n");
        Assert.Equal([new("DEMO1", "device", "Test_Phone"), new("DEMO2", "unauthorized", null)], found);
        Assert.Empty(AdbPhone.ParseDevices("List of devices attached\n\n"));
    }

    [Fact]
    public void SaysWhatIsMissing()
    {
        var finder = Finder();
        finder.Look();
        Assert.Equal(DeviceState.None, _board.State.Device.State);
        _devices = [Device("A", "unauthorized")];
        finder.Look();
        Assert.Equal((DeviceState.NotAllowed, null), (_board.State.Device.State, finder.Serial));
        _devices = [Device("A")];
        finder.Look();
        Assert.Equal((DeviceState.Ready, "Model A", "A"), (_board.State.Device.State, _board.State.Device.Name, finder.Serial));
    }

    [Fact]
    public void AsksWhichOfTwoAndRemembersIt()
    {
        var finder = Finder();
        _devices = [Device("A"), Device("B")];
        finder.Look();
        Assert.Equal(DeviceState.Several, _board.State.Device.State);
        Assert.Equal(["A", "B"], _board.State.Device.Choices!.Select(choice => choice.Serial));
        finder.Choose("C");
        Assert.Null(finder.Serial);
        finder.Choose("B");
        finder.Look();
        Assert.Equal("B", finder.Serial);
        _devices = [];
        finder.Look();
        Assert.Null(finder.Serial);
    }

    [Fact]
    public void AdbTroubleIsShownAndTriedAgain()
    {
        var fail = true;
        var finder = new DeviceFinder(_board, () => fail ? throw new InvalidOperationException("port in use") : [Device("A")]);
        finder.Look();
        Assert.Equal((DeviceState.Problem, "port in use"), (_board.State.Device.State, _board.State.Device.Problem));
        fail = false;
        finder.Look();
        Assert.Equal("A", finder.Serial);
    }

    [Fact]
    public void LeavesTheDeviceAloneDuringARun()
    {
        var finder = Finder();
        _devices = [Device("A")];
        finder.Look();
        _board.Begin([Part.PlayerId]);
        _devices = [Device("B")];
        finder.Look();
        finder.Choose("B");
        Assert.Equal("A", finder.Serial);
    }

    [Fact]
    public void NothingNewDoesNotWakeThePage()
    {
        var finder = Finder();
        _devices = [Device("A"), Device("B")];
        finder.Look();
        var version = _board.State.Version;
        finder.Look();
        Assert.Equal(version, _board.State.Version);
    }
}
