using System.Net;

namespace TypingToggle.Tests;

public class TyperTests
{
    private readonly FakeHandler _handler = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly List<string> _log = [];
    private readonly List<double> _waits = [];
    private int _maxWaits = 1;

    private Task<HttpStatusCode?> Run() => new Typer(new HttpClient(_handler), (_, message) => _log.Add(message), Delay).RunAsync("fake-token", 123, _cts.Token);

    private Task Delay(TimeSpan time, CancellationToken ct)
    {
        _waits.Add(time.TotalSeconds);
        if (_waits.Count == _maxWaits)
            _cts.Cancel();
        return Task.Delay(0, ct);
    }

    [Fact]
    public async Task SendsTypingRequest()
    {
        Assert.Null(await Run());

        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://discord.com/api/v10/channels/123/typing", request.RequestUri!.ToString());
        Assert.Equal("fake-token", Assert.Single(request.Headers.GetValues("Authorization")));
        Assert.Null(request.Content);
    }

    [Fact]
    public async Task RepeatsEveryEightSeconds()
    {
        _maxWaits = 3;

        Assert.Null(await Run());
        Assert.Equal([8, 8, 8], _waits);
        Assert.Equal(3, _handler.Requests.Count);
    }

    [Fact]
    public async Task CancelInterruptsWait()
    {
        var waiting = new TaskCompletionSource();
        var typer = new Typer(new HttpClient(_handler), (_, _) => { }, (_, ct) =>
        {
            waiting.SetResult();
            return Task.Delay(Timeout.Infinite, ct);
        });

        var run = typer.RunAsync("fake-token", 123, _cts.Token);
        await waiting.Task;
        _cts.Cancel();

        Assert.Null(await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Single(_handler.Requests);
    }

    [Fact]
    public async Task CancelInterruptsRequest()
    {
        _handler.Hang = true;

        var run = Run();
        _cts.Cancel();

        Assert.Null(await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Empty(_waits);
    }

    [Fact]
    public async Task WaitsForRetryAfter()
    {
        _maxWaits = 2;
        _handler.Add(429, """{"message":"slow down","retry_after":2.5,"global":true}""");

        Assert.Null(await Run());
        Assert.Equal([2.5, 8], _waits);
    }

    [Fact]
    public async Task UsesRetryAfterHeaderWithoutJson()
    {
        var response = _handler.Add(429, "<html>");
        response.Headers.Add("Retry-After", "30");

        Assert.Null(await Run());
        Assert.Equal([30], _waits);
    }

    [Theory]
    [InlineData(401, "Invalid token")]
    [InlineData(403, "No access to that channel")]
    [InlineData(404, "Channel not found")]
    [InlineData(400, "Unexpected response")]
    [InlineData(302, "Unexpected response")]
    public async Task StopsWhenRefused(int status, string reason)
    {
        _handler.Add(status, """{"message":"x","code":50001}""");

        Assert.Equal((HttpStatusCode)status, await Run());
        Assert.Single(_handler.Requests);
        Assert.Equal([$"{reason} (status {status}, code 50001)"], _log);
    }

    [Fact]
    public async Task BacksOffOnServerAndNetworkErrors()
    {
        _maxWaits = 8;
        for (var i = 0; i < 6; i++)
            _handler.Add(503, "");
        _handler.AddNetworkError();

        Assert.Null(await Run());
        Assert.Equal([2, 4, 8, 16, 32, 60, 60, 8], _waits);
    }

    [Fact]
    public async Task NeverLogsToken()
    {
        _maxWaits = 4;
        _handler.AddNetworkError();
        _handler.Add(500, "fake-token");
        _handler.Add(429, "fake-token");
        _handler.Add(401, "fake-token");

        Assert.Equal(HttpStatusCode.Unauthorized, await Run());
        Assert.Equal(4, _log.Count);
        Assert.DoesNotContain(_log, line => line.Contains("fake-token"));
    }

    [Fact]
    public async Task GlobalLimitPausesAllChannels()
    {
        _handler.Add(429, """{"retry_after":5,"global":true}""");
        var limited = new TaskCompletionSource();
        var resume = new TaskCompletionSource();
        var sent = 0;
        var typer = new Typer(new HttpClient(_handler), (_, message) =>
        {
            if (message.StartsWith("Rate limited"))
                limited.SetResult();
            else if (message == "Typing" && Interlocked.Increment(ref sent) == 2)
                _cts.Cancel();
        }, (time, ct) => time.TotalSeconds == 5 ? resume.Task : Task.Delay(Timeout.Infinite, ct));

        var first = typer.RunAsync("fake-token", 1, _cts.Token);
        await limited.Task;
        var second = typer.RunAsync("fake-token", 2, _cts.Token);
        Assert.Single(_handler.Requests);

        resume.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(3, _handler.Requests.Count);
    }

    [Fact]
    public async Task InvalidTokenStopsAllChannels()
    {
        _handler.Add(204, "");
        _handler.Add(401, "");
        var typer = new Typer(new HttpClient(_handler), (_, _) => { },
            (time, ct) => Task.Delay(time.TotalSeconds == 8 ? Timeout.Infinite : 0, ct));

        var results = await typer.RunAllAsync("fake-token", [1, 2], _cts.Token).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal([null, HttpStatusCode.Unauthorized], results);
    }

    [Fact]
    public async Task NoAccessStopsOnlyThatChannel()
    {
        _maxWaits = 4;
        _handler.Add(403, "");
        var typer = new Typer(new HttpClient(_handler), (_, _) => { }, Delay);

        var results = await typer.RunAllAsync("fake-token", [1, 2], _cts.Token);

        Assert.Equal([HttpStatusCode.Forbidden, null], results);
        Assert.Equal(4, _handler.Requests.Count);
    }

    [Theory]
    [InlineData(4, 8)]
    [InlineData(16, 16)]
    public async Task SendsAtMostOncePerSecond(int count, double interval)
    {
        var typer = new Typer(new HttpClient(_handler), (_, _) => { }, (time, ct) =>
        {
            _waits.Add(time.TotalSeconds);
            return Task.Delay(Timeout.Infinite, ct);
        });

        var run = typer.RunAllAsync("fake-token", Enumerable.Range(1, count).Select(i => (ulong)i).ToArray(), _cts.Token);
        _cts.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Single(_handler.Requests);
        Assert.Equal(Enumerable.Range(1, count - 1).Select(i => (double)i).Append(interval), _waits.Order());
    }

    private class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage?> _responses = new();
        public List<HttpRequestMessage> Requests { get; } = [];
        public bool Hang { get; set; }

        public HttpResponseMessage Add(int status, string body)
        {
            var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
            _responses.Enqueue(response);
            return response;
        }

        public void AddNetworkError() => _responses.Enqueue(null);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            if (Hang)
                await Task.Delay(Timeout.Infinite, ct);
            if (!_responses.TryDequeue(out var response))
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            return response ?? throw new HttpRequestException("offline");
        }
    }
}
