using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests;

public class HubIntegrationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private sealed class Client : IAsyncDisposable
    {
        public required HubConnection Connection { get; init; }
        public ConcurrentQueue<RoomStateDto> States { get; } = new();
        public RoomStateDto? Last => States.LastOrDefault();
        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private async Task<Client> ConnectAsync()
    {
        var server = factory.Server;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, HubRoutes.Hub), o =>
            {
                o.HttpMessageHandlerFactory = _ => server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .AddJsonProtocol(o => HubJson.Configure(o.PayloadSerializerOptions)) // same setup as the app
            .Build();
        var client = new Client { Connection = connection };
        connection.On<RoomStateDto>(ClientMethods.RoomState, s => client.States.Enqueue(s));
        await connection.StartAsync();
        return client;
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 10_000)
    {
        var start = Environment.TickCount64;
        while (!condition())
        {
            if (Environment.TickCount64 - start > timeoutMs) throw new TimeoutException();
            await Task.Delay(25);
        }
    }

    /// <summary>Settings carry enums and lists: they must survive the real SignalR JSON round trip.</summary>
    [Fact]
    public async Task Host_settings_travel_over_the_hub()
    {
        await using var host = await ConnectAsync();
        var created = await host.Connection.InvokeAsync<JoinResultDto>(HubMethods.CreateRoom, "Ayşe");
        Assert.True(created.Ok);
        var wanted = new RoomSettingsDto(4)
        {
            DisabledGames = [GameKind.ElBombasi, GameKind.Soygun],
            Tempo = GameTempo.Relaxed,
            LateJoin = true,
        };
        await host.Connection.InvokeAsync(HubMethods.UpdateSettings, wanted);
        await WaitUntil(() => host.Last?.Settings.Tempo == GameTempo.Relaxed);
        var s = host.Last!.Settings;
        Assert.Equal(4, s.MiddleGameCount);
        Assert.Equal([GameKind.ElBombasi, GameKind.Soygun], s.DisabledGames);
        Assert.True(s.LateJoin);
    }

    [Fact]
    public async Task Health_endpoint_responds()
    {
        var response = await factory.CreateClient().GetAsync("/health");
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Four_clients_create_join_and_start()
    {
        var clients = new List<Client>();
        try
        {
            for (var i = 0; i < 4; i++) clients.Add(await ConnectAsync());

            var host = await clients[0].Connection.InvokeAsync<JoinResultDto>(HubMethods.CreateRoom, "Ayşe");
            Assert.True(host.Ok);
            var names = new[] { "Bora", "Cem", "Deniz" };
            for (var i = 1; i < 4; i++)
            {
                var r = await clients[i].Connection.InvokeAsync<JoinResultDto>(HubMethods.JoinRoom, host.RoomCode, names[i - 1]);
                Assert.True(r.Ok, r.Error);
            }

            await WaitUntil(() => clients.All(c => c.Last?.Players.Count == 4));
            Assert.All(clients, c => Assert.Equal(host.PlayerId, c.Last!.HostId));
            Assert.Equal(4, clients.Select(c => c.Last!.YouId).Distinct().Count());

            await clients[0].Connection.InvokeAsync(HubMethods.StartSeries);
            await WaitUntil(() => clients.All(c => c.Last?.Stage == RoomStage.Intro));
            Assert.All(clients, c => Assert.Equal(GameKind.TakmaAd, c.Last!.Intro!.Game));

            foreach (var c in clients) await c.Connection.InvokeAsync(HubMethods.SetReady);
            await WaitUntil(() => clients.All(c => c.Last?.Game is TakmaAdView));
            Assert.All(clients, c => Assert.Empty(((TakmaAdView)c.Last!.Game!).Nicknames)); // nothing public while writing

            var late = await ConnectAsync();
            clients.Add(late);
            var rejected = await late.Connection.InvokeAsync<JoinResultDto>(HubMethods.JoinRoom, host.RoomCode, "Geç");
            Assert.False(rejected.Ok);
            Assert.StartsWith("Oyun devam ediyor", rejected.Error);
        }
        finally
        {
            foreach (var c in clients) await c.DisposeAsync();
        }
    }
}
