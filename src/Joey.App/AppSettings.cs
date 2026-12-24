using System.Text.Json;
using Joey.Online;

/// <summary><c>appsettings.json</c>, beside the executable: what whoever installs the game decides. The player's own choices are in the Options.</summary>
sealed record AppSettings
{
    public sealed record OnlineSettings
    {
        /// <summary>Empty: the local network.</summary>
        public string? MasterServer { get; init; }
        public int HostPort { get; init; } = LanHost.DefaultPort;
        public int SearchPort { get; init; } = LanHost.DefaultSearchPort;
    }

    public OnlineSettings Online { get; init; } = new();

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "appsettings.json");

    private static AppSettings? current;
    public static AppSettings Current => current ??= Read(FilePath);

    private static AppSettings Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), options) ?? new();
            if (settings.Online is null) settings = settings with { Online = new() };
            return Port(settings.Online.HostPort) && Port(settings.Online.SearchPort) ? settings : throw new JsonException("a port must be between 1 and 65535.");
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[settings] {path}: {ex.Message} Using the defaults.");
            return new();
        }

        static bool Port(int port) => port is > 0 and <= 65535;
    }
}
