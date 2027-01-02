namespace JunnCardSync;

/// <summary>What the user chose on the page.</summary>
internal sealed record RunOptions(
    IReadOnlyList<Part> Parts, string Server = "intl", bool OpenScreens = true, bool Bonds = true, bool Pieces = true, bool Video = false, int? MemberLimit = null, int? SnapshotLimit = null)
{
    public string? Problem() =>
        Parts is not { Count: > 0 } || Parts.Any(part => !Enum.IsDefined(part)) ? "Choose at least one part."
        : Server is not ("intl" or "jp") ? "Choose a game server."
        : new[] { MemberLimit, SnapshotLimit }.Any(limit => limit is < 1 or > CardWalker.MostCards) ? $"Type a number of cards from 1 to {CardWalker.MostCards}."
        : null;
}

internal interface IRunSteps
{
    /// <summary>Gets everything ready before the first part. The run ends when this fails.</summary>
    void Prepare(RunOptions options);
    /// <summary>Reads one part. False when it ended before it was complete.</summary>
    bool Read(Part part, RunOptions options);
    /// <summary>The correction page for everything read so far. Null when there is nothing yet.</summary>
    ReviewServer? Review();
}

/// <summary>Runs the chosen parts one after another. A part that fails does not stop the ones after it.</summary>
internal sealed class Runner(RunBoard board, IRunSteps steps)
{
    /// <summary>Starts a run in the background. Returns why it could not start, or null.</summary>
    public string? Start(RunOptions options)
    {
        if (options.Problem() is { } problem)
        {
            return problem;
        }

        var state = board.State;
        if (state.Device.State != DeviceState.Ready)
        {
            return "Connect the phone or tablet first.";
        }

        if (state.HasResults && state.Server is { } server && server != options.Server)
        {
            return "What you have read is from the other game server. Close Card Sync and start it again to read this one.";
        }

        if (!board.Begin(options.Parts))
        {
            return "Card Sync is reading already.";
        }

        // A thread of its own, because a run mostly waits.
        new Thread(() => Run(options)) { IsBackground = true, Name = "Run" }.Start();
        return null;
    }

    private void Run(RunOptions options)
    {
        try
        {
            steps.Prepare(options);
            foreach (var part in Enum.GetValues<Part>().Where(options.Parts.Contains))
            {
                if (board.StopAsked)
                {
                    break;
                }

                RunPart(part, options);
            }
        }
        catch (PartEnded)
        {
        }
        catch (Exception exception)
        {
            board.Say($"Card Sync could not start reading: {exception.Message}", warn: true);
        }
        finally
        {
            board.End();
        }
    }

    private void RunPart(Part part, RunOptions options)
    {
        board.BeginPart(part);
        var finished = false;
        try
        {
            finished = steps.Read(part, options);
        }
        catch (PartEnded)
        {
        }
        catch (Exception exception)
        {
            board.Say($"That part stopped: {exception.Message}", warn: true);
        }

        board.EndPart(part, finished ? PartState.Done : board.StopAsked ? PartState.Stopped : board.EndAsked ? PartState.Skipped : PartState.Failed);
    }
}
