using YAMI.Online;

namespace YAMI.Server;

/// <summary>The duel server over ASP.NET Core: the WebSocket endpoint <c>/ws</c> and a status page <c>/</c>.</summary>
public static class OnlineServerEndpoints
{
    public static void Map(this OnlineServer server, WebApplication app)
    {
        app.UseWebSockets(new() { KeepAliveInterval = TimeSpan.FromSeconds(30) });
        app.MapGet("/", () => Results.Json(server.Status()));
        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await server.HandleAsync(socket, context.RequestAborted);
        });
    }
}
