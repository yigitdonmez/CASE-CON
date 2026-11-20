using ProjectTrust.Server.Hosting;
using ProjectTrust.Server.Rooms;
using ProjectTrust.Shared;

var builder = WebApplication.CreateBuilder(args);

// Listen on all interfaces so phones on the same Wi-Fi can reach the PC's LAN IP. Hosts such as Render tell the
// app which port to use through PORT (they terminate HTTPS in front of it).
var port = builder.Configuration["PORT"];
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? $"http://0.0.0.0:{(string.IsNullOrWhiteSpace(port) ? "5000" : port)}");

builder.Services.AddSignalR().AddJsonProtocol(o => HubJson.Configure(o.PayloadSerializerOptions));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(_ => true)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRoomSender, HubRoomSender>();
builder.Services.AddSingleton(sp => new RoomManager(sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<IRoomSender>()));
builder.Services.AddHostedService<RoomTicker>();

var app = builder.Build();

app.UseCors();
app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow }));
app.MapHub<GameHub>(HubRoutes.Hub);
app.MapJoinLinks(); // QR joining: /join-base and the /j/{code} landing page

app.Run();

public partial class Program;
