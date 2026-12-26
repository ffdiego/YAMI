namespace YAMI.Online;

/// <summary>The address of a duel server as people write it.</summary>
public static class ServerAddress
{
    /// <summary>A name or a number, with or without port, or a whole <c>ws://</c> address. Null when it is not one.</summary>
    public static Uri? Parse(string written)
    {
        string text = written.Trim();
        bool bare = !text.Contains("://", StringComparison.Ordinal);
        if (!Uri.TryCreate(bare ? "ws://" + text : text, UriKind.Absolute, out var address) || address.Scheme is not ("ws" or "wss") || address.Host.Length == 0) return null;
        var whole = new UriBuilder(address);
        if (bare && address.IsDefaultPort && !text.Contains(":80", StringComparison.Ordinal)) whole.Port = LanHost.DefaultPort;
        if (whole.Path is "" or "/") whole.Path = "/ws";
        return whole.Uri;
    }
}
