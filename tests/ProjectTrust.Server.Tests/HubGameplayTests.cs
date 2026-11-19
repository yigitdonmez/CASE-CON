using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests;

/// <summary>Plays real games over the hub (real JSON, real room loop) with a fake clock.</summary>
public class HubGameplayTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);

    private WebApplicationFactory<Program> Factory => factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
    {
        s.RemoveAll<TimeProvider>();
        s.AddSingleton<TimeProvider>(_time);
    }));

    private async Task<(HubConnection conn, ConcurrentQueue<RoomStateDto> states)> Connect(WebApplicationFactory<Program> f)
    {
        var server = f.Server;
        var conn = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, HubRoutes.Hub), o =>
            {
                o.HttpMessageHandlerFactory = _ => server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .AddJsonProtocol(o => HubJson.Configure(o.PayloadSerializerOptions))
            .Build();
        var states = new ConcurrentQueue<RoomStateDto>();
        conn.On<RoomStateDto>(ClientMethods.RoomState, s => states.Enqueue(s));
        await conn.StartAsync();
        return (conn, states);
    }

    private static async Task<RoomStateDto> WaitFor(ConcurrentQueue<RoomStateDto> states, Func<RoomStateDto, bool> ok, int timeoutMs = 10_000)
    {
        var start = Environment.TickCount64;
        while (true)
        {
            var last = states.LastOrDefault();
            if (last != null && ok(last)) return last;
            if (Environment.TickCount64 - start > timeoutMs)
                throw new TimeoutException($"Last state: {last?.Stage} {last?.Game?.GetType().Name} {last?.Game?.Phase}");
            await Task.Delay(25);
        }
    }

    /// <summary>Moves the fake clock past the current phase / stage.</summary>
    private void Skip(double seconds = 200) => _time.Advance(TimeSpan.FromSeconds(seconds));

    [Fact]
    public async Task A_human_can_lock_guesses_and_fill_the_vault()
    {
        var f = Factory;
        var (host, states) = await Connect(f);
        await using var _ = host;
        var created = await host.InvokeAsync<JoinResultDto>(HubMethods.CreateRoom, "Ayşe");
        for (var i = 0; i < 3; i++) await host.InvokeAsync(HubMethods.AddBot);
        await host.InvokeAsync(HubMethods.UpdateSettings, new RoomSettingsDto(1));
        await WaitFor(states, s => s.Players.Count == 4 && s.Settings.MiddleGameCount == 1);
        await host.InvokeAsync(HubMethods.StartSeries);

        // ---- Takma Ad ----
        await WaitFor(states, s => s.Stage == RoomStage.Intro);
        await host.InvokeAsync(HubMethods.SetReady);
        await WaitFor(states, s => s.Game is TakmaAdView);
        await host.SendAsync(HubMethods.SendAction, new GameActionDto(Actions.SubmitNickname, Text: "Gölge"));
        await WaitFor(states, s => s.Game is TakmaAdView { YourNickname: "Gölge" });
        Skip();
        await WaitFor(states, s => s.Game is TakmaAdView { Phase: TakmaAdPhases.Discuss });
        Skip();
        var guessing = await WaitFor(states, s => s.Game is TakmaAdView { Phase: TakmaAdPhases.Guessing });
        var view = (TakmaAdView)guessing.Game!;
        var others = guessing.Players.Where(p => p.Id != guessing.YouId).Select(p => p.Id).ToList();
        var map = view.Nicknames.Where(n => n != view.YourNickname).Select((n, i) => (n, others[i])).ToDictionary(x => x.n, x => x.Item2);
        await host.SendAsync(HubMethods.SendAction, new GameActionDto(Actions.SubmitGuess, Map: map));
        // Accepted: the "sent" state shows up, or the round closes because everyone is in (the clock is frozen,
        // so a rejected guess would leave the phase open until the timeout).
        await WaitFor(states, s => s.Game is TakmaAdView { YouSubmitted: true } || s.Stage == RoomStage.RoundResults);

        // ---- through to the final ----
        for (var k = 0; k < 60; k++)
        {
            if (states.Last().Game is SonKasaView or LiderAviView or SonTetikView) break;
            Skip();
            await host.InvokeAsync(HubMethods.SetReady);
            await Task.Delay(400);
        }
        // The final is random; the two that take points (vault deposit, stake on the leader) must accept them.
        switch (states.Last().Game)
        {
            case SonKasaView kasa:
                var deposit = Math.Min(1, kasa.YourMaxDeposit);
                await host.SendAsync(HubMethods.SendAction, new GameActionDto(Actions.PlaceBet, Number: deposit));
                await WaitFor(states, x => x.Game is SonKasaView v && v.YourDeposit == deposit);
                break;
            case LiderAviView lider when lider.Phase == LiderAviPhases.Betting && lider.NarratorId != created.PlayerId:
                var bet = Math.Min(1, lider.YourMaxBet);
                await host.SendAsync(HubMethods.SendAction, new GameActionDto(Actions.PlaceBet, Number: bet));
                await WaitFor(states, x => x.Game is not LiderAviView { Phase: LiderAviPhases.Betting } v || v.YourBet == bet);
                break;
        }
    }
}
