using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JunnCardSync;

/// <summary>
/// The page that shows and controls a run, and the way to the correction page. Everything that starts, stops or answers
/// something is a POST and needs the key like every other request.
/// </summary>
internal sealed class RunServer(RunBoard board, Runner runner, IRunSteps steps, Action<string> chooseDevice, Action lookForDevice, Action openFolder) : LocalServer
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) } };
    private ReviewServer? _review;

    private sealed record PartRequest(Part Part);
    private sealed record GoOnRequest(int Question);
    private sealed record DeviceRequest(string Serial);

    protected override async Task Answer(HttpListenerContext context)
    {
        var request = context.Request;
        var path = request.Url!.AbsolutePath;
        switch (request.HttpMethod, path)
        {
            case ("GET", "/"):
                await Send(context, 200, "text/html; charset=utf-8", Page("run.html"));
                break;
            case ("GET", "/state"):
                await SendJson(context, Json, await board.After(int.TryParse(request.QueryString["seen"], out var seen) ? seen : -1, Patience));
                break;
            case ("GET", "/screen"):
                var picture = board.Picture;
                await Send(context, picture is null ? 404 : 200, "image/png", picture ?? []);
                break;
            case ("POST", "/start"):
                var options = await Read<RunOptions>(request);
                await SendJson(context, Json, new { Problem = options is null ? "The choices could not be read." : runner.Start(options) });
                break;
            case ("POST", "/stop"):
                board.Stop();
                await Done(context);
                break;
            case ("POST", "/skip"):
                if (await Read<PartRequest>(request) is { } skip) board.Skip(skip.Part);
                await Done(context);
                break;
            case ("POST", "/go-on"):
                if (await Read<GoOnRequest>(request) is { } go) board.GoOn(go.Question);
                await Done(context);
                break;
            case ("POST", "/device"):
                if (await Read<DeviceRequest>(request) is { Serial: not null } device) chooseDevice(device.Serial);
                await Done(context);
                break;
            case ("POST", "/look"):
                lookForDevice();
                await Done(context);
                break;
            case ("POST", "/folder"):
                openFolder();
                await Done(context);
                break;
            case ("GET", "/check"):
                // The results change during a run, so they can only be checked after it.
                _review = board.Running ? null : steps.Review();
                if (_review is null)
                {
                    context.Response.Redirect($"/?key={Key}");
                    context.Response.Close();
                    break;
                }

                await _review.Answer(context, "/");
                break;
            case ("GET", "/data" or "/image" or "/picture") or ("POST", "/save" or "/compare") when _review is { } review:
                await review.Answer(context, path);
                break;
            default:
                await Send(context, 404, "text/plain", []);
                break;
        }
    }

    private static Task Done(HttpListenerContext context) => Send(context, 204, "text/plain", []);

    /// <summary>Null when the page sent something else than expected.</summary>
    private static async Task<T?> Read<T>(HttpListenerRequest request) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(await Body(request), Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
