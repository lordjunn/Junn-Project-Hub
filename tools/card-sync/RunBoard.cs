namespace JunnCardSync;

internal enum Part { PlayerId, TgwLevel, BandItems, Ranks, Members, Snapshots }

/// <summary>How a part did in the latest run. Unchosen means it was not part of that run.</summary>
internal enum PartState { Unchosen, Waiting, Reading, Done, Stopped, Skipped, Failed, NotReached }

internal enum DeviceState { Looking, None, NotAllowed, Several, Ready, Problem }

internal sealed record DeviceChoice(string Serial, string Name);
internal sealed record DeviceView(DeviceState State, string? Name = null, IReadOnlyList<DeviceChoice>? Choices = null, string? Problem = null);

/// <summary>Result stays from run to run, so the page can show what was read earlier.</summary>
internal sealed record PartView(Part Id, PartState State = PartState.Unchosen, int Count = 0, int? Total = null, string? Detail = null, string? Result = null, int ToCheck = 0);

internal sealed record LogLine(int Id, DateTimeOffset At, string Text, bool Warn);
internal sealed record Question(int Id, string Text, bool CanSkip);
internal sealed record ReadyLine(Part Part, string Words, string Names, bool Sure);

/// <summary>Everything the page shows, copied at one moment.</summary>
internal sealed record BoardState(
    int Version, DeviceView Device, bool Running, bool Stopping, DateTimeOffset? StartedAt, DateTimeOffset? EndedAt, bool StoppedByUser, string? Server,
    IReadOnlyList<PartView> Parts, IReadOnlyList<LogLine> Log, Question? Question, IReadOnlyList<ReadyLine> Ready, IReadOnlyList<string> Recordings, int Picture)
{
    public bool HasResults => Parts.Any(part => part.Result is not null);
}

/// <summary>Thrown inside a part when the user stops the run or skips the part.</summary>
internal sealed class PartEnded : Exception;

/// <summary>
/// Sits between a run, which works on its own thread, and the page. The run reports here and asks here whether to stop;
/// the page reads the state and leaves its answers. Nothing in it touches the phone.
/// </summary>
internal sealed class RunBoard(Func<DateTimeOffset>? clock = null)
{
    private const int MostLines = 300;
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private readonly Lock _lock = new();
    private readonly Dictionary<Part, PartView> _parts = Enum.GetValues<Part>().ToDictionary(part => part, part => new PartView(part));
    /// <summary>The order of the list: what is read first is at the top.</summary>
    private Part[] _order = Enum.GetValues<Part>();
    private readonly List<LogLine> _log = [];
    private readonly List<ReadyLine> _ready = [];
    private readonly List<string> _recordings = [];
    private TaskCompletionSource _changed = New();
    private TaskCompletionSource _answer = New();
    private DeviceView _device = new(DeviceState.Looking);
    private Question? _question;
    private DateTimeOffset? _startedAt, _endedAt;
    private Part? _current;
    private byte[]? _picture;
    private string? _server;
    private bool _running, _stop, _skip;
    private int _version, _lines, _questions, _pictures, _looks, _waiting;

    /// <summary>Raised for each new line, for the small window beside the page.</summary>
    public event Action<LogLine>? Said;
    /// <summary>Raised when the user should look: a question, or the end of a run.</summary>
    public event Action? WantsUser;

    private static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public BoardState State { get { lock (_lock) return Copy(); } }
    public bool Running { get { lock (_lock) return _running; } }
    public byte[]? Picture { get { lock (_lock) return _picture; } }
    /// <summary>True when the part that is running should end, because of Stop or Skip.</summary>
    public bool EndAsked { get { lock (_lock) return _stop || _skip; } }
    public bool StopAsked { get { lock (_lock) return _stop; } }

    /// <summary>Answers at once when something changed since the version the page has, otherwise after a while.</summary>
    public async Task<BoardState> After(int seen, TimeSpan patience)
    {
        Task changed;
        lock (_lock)
        {
            _looks++;
            if (_version != seen)
            {
                return Copy();
            }

            changed = _changed.Task;
            _waiting++;
        }

        await Task.WhenAny(changed, Task.Delay(patience));
        lock (_lock)
        {
            _waiting--;
            return Copy();
        }
    }

    /// <summary>
    /// True when a page asks for news within this time. Call it right after a change: that answers every waiting page, so
    /// one that is still open asks again at once, and one that was closed does not.
    /// </summary>
    public async Task<bool> IsWatched(TimeSpan within)
    {
        int looks;
        lock (_lock)
        {
            looks = _looks;
        }

        await Task.Delay(within);
        lock (_lock)
        {
            return _waiting > 0 || _looks != looks;
        }
    }

    public void SetDevice(DeviceView device) => Change(() => _device = device);

    /// <summary>The server that results were read from. Results of two servers cannot be mixed.</summary>
    public void SetServer(string server) => Change(() => _server = server);

    /// <summary>False when a run is going on already.</summary>
    public bool Begin(IReadOnlyCollection<Part> parts)
    {
        lock (_lock)
        {
            if (_running)
            {
                return false;
            }

            _running = true;
            _stop = _skip = false;
            (_startedAt, _endedAt, _current, _picture, _pictures) = (_clock(), null, null, null, 0);
            _log.Clear();
            _order = [.. parts.Union(Enum.GetValues<Part>())];
            foreach (var part in Enum.GetValues<Part>())
            {
                _parts[part] = _parts[part] with { State = parts.Contains(part) ? PartState.Waiting : PartState.Unchosen, Count = 0, Total = null, Detail = null };
            }

            Changed();
            return true;
        }
    }

    public void BeginPart(Part part) => Change(() =>
    {
        _skip = false;
        _current = part;
        _parts[part] = _parts[part] with { State = PartState.Reading };
    });

    public void Progress(Part part, int count, int? total = null, string? detail = null) => Change(() => _parts[part] = _parts[part] with { Count = count, Total = total, Detail = detail });

    public void Result(Part part, string result, int toCheck = 0) => Change(() => _parts[part] = _parts[part] with { Result = result, ToCheck = toCheck });

    public void Ready(Part part, IEnumerable<ReadyLine> lines) => Change(() =>
    {
        _ready.RemoveAll(line => line.Part == part);
        _ready.AddRange(lines);
    });

    public void AddRecordings(IEnumerable<string> paths) => Change(() => _recordings.AddRange(paths));

    public void EndPart(Part part, PartState state) => Change(() =>
    {
        _current = null;
        _parts[part] = _parts[part] with { State = state };
    });

    public void End()
    {
        Change(() =>
        {
            foreach (var part in _parts.Values.Where(part => part.State is PartState.Waiting or PartState.Reading).ToArray())
            {
                _parts[part.Id] = part with { State = PartState.NotReached };
            }

            (_running, _endedAt, _question) = (false, _clock(), null);
        });
        WantsUser?.Invoke();
    }

    public void Say(string text, bool warn = false)
    {
        LogLine line = new(0, _clock(), text, warn);
        Change(() =>
        {
            line = line with { Id = ++_lines };
            _log.Add(line);
            if (_log.Count > MostLines)
            {
                _log.RemoveAt(0);
            }
        });
        Said?.Invoke(line);
    }

    public void Show(byte[]? picture) => Change(() => (_picture, _pictures) = (picture ?? _picture, _pictures + 1));

    /// <summary>Waits until the user says to go on. Ends the part instead when they skip it or stop the run.</summary>
    public void Ask(string text)
    {
        Task answer;
        lock (_lock)
        {
            if (_stop || _skip)
            {
                throw new PartEnded();
            }

            _question = new(++_questions, text, _current is not null);
            _answer = New();
            answer = _answer.Task;
            Changed();
        }

        WantsUser?.Invoke();
        answer.Wait();
        if (EndAsked)
        {
            throw new PartEnded();
        }
    }

    /// <summary>The number keeps a late click from answering the next question.</summary>
    public void GoOn(int question)
    {
        lock (_lock)
        {
            if (_question?.Id == question)
            {
                Answered();
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (_running)
            {
                _stop = true;
                Answered();
            }
        }
    }

    /// <summary>Skips one part. The page says which, so a late click cannot skip the next one.</summary>
    public void Skip(Part part)
    {
        lock (_lock)
        {
            if (_running && _current == part)
            {
                _skip = true;
                Answered();
            }
        }
    }

    private void Answered()
    {
        _question = null;
        _answer.TrySetResult();
        Changed();
    }

    private void Change(Action change)
    {
        lock (_lock)
        {
            change();
            Changed();
        }
    }

    private void Changed()
    {
        _version++;
        var waiting = _changed;
        _changed = New();
        waiting.TrySetResult();
    }

    private BoardState Copy() => new(_version, _device, _running, _running && (_stop || _skip), _startedAt, _endedAt, _stop, _server, [.. _order.Select(part => _parts[part])], [.. _log], _question, [.. _ready], [.. _recordings], _pictures);
}
