using TypingToggle;

const string StopEvent = @"Local\TypingToggle";

if (args is ["stop"])
{
    if (!EventWaitHandle.TryOpenExisting(StopEvent, out var running))
    {
        Console.WriteLine("Nothing is running.");
        return 1;
    }

    running.Set();
    Console.WriteLine("Stopped. The indicator goes away within about 10 seconds.");
    return 0;
}

if (args is not [var token, var id] || !ulong.TryParse(id, out var channelId))
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  TypingToggle <token> <channelid>");
    Console.WriteLine("  TypingToggle stop");
    return 2;
}

using var channelLock = new Mutex(false, $@"Local\TypingToggle-{channelId}", out var isNew);
if (!isNew)
{
    Console.WriteLine("Already typing in that channel.");
    return 1;
}

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopEvent);
ThreadPool.RegisterWaitForSingleObject(stop, (_, _) => cts.Cancel(), null, Timeout.Infinite, true);

using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
{
    Timeout = TimeSpan.FromSeconds(10)
};

Console.WriteLine("Press Ctrl+C or run 'TypingToggle stop' to stop.");
var typer = new Typer(http, message => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {message}"));
return await typer.RunAsync(token, channelId, cts.Token) ? 0 : 1;
