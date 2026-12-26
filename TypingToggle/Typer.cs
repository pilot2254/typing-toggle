using System.Net;
using System.Text.Json;

namespace TypingToggle;

public class Typer(HttpClient http, Action<ulong, string> log, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private Task _globalPause = Task.CompletedTask;
    private TimeSpan _interval = TimeSpan.FromSeconds(8);

    public async Task<HttpStatusCode?[]> RunAllAsync(string token, IReadOnlyCollection<ulong> channels, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Discord allows about one typing request per second across all channels.
        _interval = TimeSpan.FromSeconds(Math.Max(8, channels.Count));
        return await Task.WhenAll(channels.Select(async (channelId, i) =>
        {
            var refused = await RunAsync(token, channelId, cts.Token, TimeSpan.FromSeconds(i));
            if (refused == HttpStatusCode.Unauthorized)
                cts.Cancel();
            return refused;
        }));
    }

    public async Task<HttpStatusCode?> RunAsync(string token, ulong channelId, CancellationToken ct, TimeSpan startDelay = default)
    {
        var failures = 0;
        try
        {
            if (startDelay > TimeSpan.Zero)
                await _delay(startDelay, ct);

            while (true)
            {
                await _globalPause;
                ct.ThrowIfCancellationRequested();
                TimeSpan wait;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post,
                        $"https://discord.com/api/v10/channels/{channelId}/typing");
                    request.Headers.TryAddWithoutValidation("Authorization", token);
                    request.Headers.UserAgent.ParseAdd("TypingToggle/1.0");

                    using var response = await http.SendAsync(request, ct);
                    var status = (int)response.StatusCode;

                    if (response.StatusCode == HttpStatusCode.NoContent)
                    {
                        failures = 0;
                        wait = _interval;
                        log(channelId, "Typing");
                    }
                    else if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    {
                        var body = await ReadJsonAsync(response, ct);
                        wait = GetRetryAfter(body, response);
                        var isGlobal = IsGlobal(body);
                        if (isGlobal)
                            _globalPause = _delay(wait, ct);
                        log(channelId, $"Rate limited, waiting {wait.TotalSeconds:0.#}s");
                        if (isGlobal)
                            continue;
                    }
                    else if (status >= 500)
                    {
                        wait = Backoff(failures++);
                        log(channelId, $"Discord returned {status}, retrying in {wait.TotalSeconds}s");
                    }
                    else
                    {
                        var reason = status switch
                        {
                            401 => "Invalid token",
                            403 => "No access to that channel",
                            404 => "Channel not found",
                            _ => "Unexpected response"
                        };
                        var body = await ReadJsonAsync(response, ct);
                        log(channelId, $"{reason} (status {status}, code {GetNumber(body, "code")?.ToString() ?? "none"})");
                        return response.StatusCode;
                    }
                }
                catch (Exception e) when (!ct.IsCancellationRequested && e is (HttpRequestException or TaskCanceledException))
                {
                    wait = Backoff(failures++);
                    log(channelId, $"Network error, retrying in {wait.TotalSeconds}s");
                }

                await _delay(wait, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            log(channelId, "Stopped");
            return null;
        }
    }

    private static TimeSpan Backoff(int failures) => TimeSpan.FromSeconds(Math.Min(60, 2 << Math.Min(failures, 5)));

    private static TimeSpan GetRetryAfter(JsonElement body, HttpResponseMessage response)
    {
        var seconds = GetNumber(body, "retry_after") ?? response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 10;
        return TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 86400));
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(ct));
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static bool IsGlobal(JsonElement json) =>
        json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty("global", out var value)
        && value.ValueKind == JsonValueKind.True;

    private static double? GetNumber(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;
}
