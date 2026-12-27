using YAMI.Core;
using YAMI.Online;
using YAMI.Server;

// Usage: dotnet run --project src/YAMI.Server -- --dat ../passion/data.dat [--urls http://*:6666]
string? dat = null;
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--dat") dat = args[i + 1];
dat ??= Environment.GetEnvironmentVariable("YUGIRE_DAT");
if (dat is null || !File.Exists(dat))
{
    Console.Error.WriteLine(dat is null
        ? "Pass the local data.dat: --dat PATH (or YUGIRE_DAT). The DAT never travels over the network."
        : $"data.dat not found at {Path.GetFullPath(dat)} (relative paths start at {Environment.CurrentDirectory}).");
    return 2;
}
IReadOnlyList<Card> catalog;
using (var archive = new Archive(dat)) catalog = Catalog.Load(archive);

// appsettings.json sits next to the binary, whatever the working directory.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
if (builder.Configuration["urls"] is null) builder.WebHost.UseUrls($"http://*:{LanHost.DefaultPort}"); // IPv4 and IPv6
var app = builder.Build();
double timeoutSeconds = app.Configuration.GetValue("Online:MoveTimeoutSeconds", OnlineServer.DefaultMoveTimeout.TotalSeconds);
// Readable per-match logs; a relative folder is taken from the working directory, an empty value turns them off.
string? matchLogs = app.Configuration.GetValue<string?>("Online:MatchLogDirectory", "match-logs");
var server = new OnlineServer(catalog, message => app.Logger.LogInformation("{Message}", message),
    TimeSpan.FromSeconds(timeoutSeconds), matchLogs);
server.Map(app);
app.Logger.LogInformation("Catalogue {Count} cards, hash {Hash}; move time limit {Seconds} s; match logs {Logs}", catalog.Count,
    OnlineIdentity.CatalogHash(catalog), server.MoveTimeout.TotalSeconds, server.MatchLogDirectory ?? "off");
await app.RunAsync();
return 0;
