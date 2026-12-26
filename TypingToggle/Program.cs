using System.Net;
using TypingToggle;

const string StopEvent = @"Local\TypingToggle";

var store = new TokenStore(Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TypingToggle", "token"));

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

if (args is ["forget"])
{
    store.Delete();
    Console.WriteLine("Token deleted.");
    return 0;
}

if (args is not [var id] || !ulong.TryParse(id, out var channelId))
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  TypingToggle <channelid>");
    Console.WriteLine("  TypingToggle stop");
    Console.WriteLine("  TypingToggle forget");
    return 2;
}

using var channelLock = new Mutex(false, $@"Local\TypingToggle-{channelId}", out var isNew);
if (!isNew)
{
    Console.WriteLine("Already typing in that channel.");
    return 1;
}

var token = store.Load();
if (token is null)
{
    if (Console.IsInputRedirected)
    {
        Console.WriteLine("No saved token. Run this in a terminal to enter it.");
        return 1;
    }

    token = ReadToken();
    if (token.Length == 0)
    {
        Console.WriteLine("No token entered.");
        return 1;
    }

    store.Save(token);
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
var refused = await typer.RunAsync(token, channelId, cts.Token);

if (refused == HttpStatusCode.Unauthorized)
{
    stop.Set();
    store.Delete();
    Console.WriteLine("Saved token deleted. Run it again to enter a new one.");
}

return refused is null ? 0 : 1;

static string ReadToken()
{
    Console.Write("Token: ");
    var token = "";
    while (true)
    {
        var key = Console.ReadKey(true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return token.Trim();
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (token.Length > 0)
            {
                token = token[..^1];
                Console.Write("\b \b");
            }
        }
        else if (!char.IsControl(key.KeyChar))
        {
            token += key.KeyChar;
            Console.Write('*');
        }
    }
}
