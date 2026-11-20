using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR.Client;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Services;

public enum ConnectionStatus { Disconnected, Connecting, Connected, Reconnecting }

/// <summary>
/// The single app-wide service: owns the SignalR connection, the latest personalized
/// RoomStateDto, the server clock offset and all send helpers. All events are raised
/// on the UI thread.
/// </summary>
public sealed class GameClient
{
    HubConnection? _conn;
    string? _connUrl;
    bool _leaving;

    public RoomStateDto? State { get; private set; }
    public TimeSpan ClockOffset { get; private set; }
    public DateTimeOffset ServerNow => DateTimeOffset.UtcNow + ClockOffset;
    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Disconnected;

    /// <summary>Local preview mode: no server, actions go to <see cref="DemoHandler"/>.</summary>
    public bool IsDemo { get; private set; }
    public Func<GameActionDto, Task>? DemoHandler { get; set; }

    public event Action<RoomStateDto>? StateChanged;
    public event Action<GameEventDto>? GameEvent;
    public event Action? Kicked;
    /// <summary>Raised when the room can no longer be rejoined (message is user facing).</summary>
    public event Action<string>? RoomLost;
    public event Action<ConnectionStatus>? StatusChanged;

    public string? YouId => State?.YouId;
    public PlayerDto? Me => State?.Players.FirstOrDefault(p => p.Id == State.YouId);
    public bool IsHost => State != null && State.HostId == State.YouId;
    public PlayerDto? Player(string? id) => id == null ? null : State?.Players.FirstOrDefault(p => p.Id == id);
    public string NameOf(string? id) => Player(id)?.Name ?? "?";

    // ------------------------------------------------------------------ connection

    static string NormalizeUrl(string url)
    {
        url = (url ?? "").Trim().TrimEnd('/');
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "http://" + url;
        return url;
    }

    async Task<HubConnection> EnsureConnectedAsync(string serverUrl)
    {
        var url = NormalizeUrl(serverUrl);
        if (_conn != null && _connUrl == url && _conn.State == HubConnectionState.Connected)
            return _conn;

        await DisposeConnectionAsync();

        var conn = new HubConnectionBuilder()
            .WithUrl(url + HubRoutes.Hub)
            .WithAutomaticReconnect(new ForeverRetryPolicy())
            .AddJsonProtocol(o => HubJson.Configure(o.PayloadSerializerOptions))
            .Build();
        conn.ServerTimeout = TimeSpan.FromSeconds(20);
        conn.KeepAliveInterval = TimeSpan.FromSeconds(5);

        conn.On<RoomStateDto>(ClientMethods.RoomState, s => OnUi(() => ApplyState(s)));
        conn.On<GameEventDto>(ClientMethods.GameEvent, e => OnUi(() => GameEvent?.Invoke(e)));
        conn.On(ClientMethods.Kicked, () => OnUi(() =>
        {
            Prefs.ClearRoom();
            State = null;
            Kicked?.Invoke();
        }));

        conn.Reconnecting += _ => { OnUi(() => SetStatus(ConnectionStatus.Reconnecting)); return Task.CompletedTask; };
        conn.Reconnected += async _ =>
        {
            OnUi(() => SetStatus(ConnectionStatus.Connected));
            await RejoinAfterReconnectAsync(conn);
        };
        conn.Closed += _ => { OnUi(() => SetStatus(ConnectionStatus.Disconnected)); return Task.CompletedTask; };

        _conn = conn;
        _connUrl = url;
        SetStatus(ConnectionStatus.Connecting);
        // A LAN server answers at once (or not at all: a wrong IP should fail fast). An online server may be asleep
        // (Render's free plan wakes up in about a minute), so it gets time to wake.
        var online = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(online ? 90 : 8));
        try
        {
            await conn.StartAsync(cts.Token);
        }
        catch
        {
            SetStatus(ConnectionStatus.Disconnected);
            await DisposeConnectionAsync();
            throw;
        }
        SetStatus(ConnectionStatus.Connected);
        return conn;
    }

    async Task RejoinAfterReconnectAsync(HubConnection conn)
    {
        var (code, pid, token) = Prefs.Room;
        if (code == null || pid == null || token == null || _leaving) return;
        try
        {
            var r = await conn.InvokeAsync<JoinResultDto>(HubMethods.Rejoin, code, pid, token);
            if (!r.Ok)
            {
                Prefs.ClearRoom();
                OnUi(() => { State = null; RoomLost?.Invoke(r.Error ?? "Odaya geri dönülemedi."); });
            }
        }
        catch
        {
            // Connection dropped again; the retry policy will call us again.
        }
    }

    async Task DisposeConnectionAsync()
    {
        var c = _conn;
        _conn = null;
        _connUrl = null;
        if (c == null) return;
        try { await c.DisposeAsync(); } catch { }
    }

    void ApplyState(RoomStateDto s)
    {
        ClockOffset = s.ServerNow - DateTimeOffset.UtcNow;
        State = s;
        StateChanged?.Invoke(s);
    }

    void SetStatus(ConnectionStatus s)
    {
        if (Status == s) return;
        Status = s;
        StatusChanged?.Invoke(s);
    }

    static void OnUi(Action a)
    {
        if (MainThread.IsMainThread) a();
        else MainThread.BeginInvokeOnMainThread(a);
    }

    static string FriendlyError(Exception ex) => ex switch
    {
        OperationCanceledException => "Sunucu yanıt vermedi. Adresi kontrol edip tekrar dene.",
        HttpRequestException => "Sunucuya bağlanılamadı. Sunucu adresini ve Wi-Fi bağlantını kontrol et.",
        UriFormatException => "Sunucu adresi geçersiz.",
        ArgumentException => "Sunucu adresi geçersiz.",
        _ => "Bağlantı hatası: " + ex.Message,
    };

    // ------------------------------------------------------------------ join / leave

    /// <returns>null on success, otherwise a Turkish error message.</returns>
    public Task<string?> CreateRoomAsync(string serverUrl, string name) =>
        JoinCoreAsync(serverUrl, name, c => c.InvokeAsync<JoinResultDto>(HubMethods.CreateRoom, name));

    public Task<string?> JoinRoomAsync(string serverUrl, string code, string name) =>
        JoinCoreAsync(serverUrl, name, c => c.InvokeAsync<JoinResultDto>(HubMethods.JoinRoom, code, name));

    public Task<string?> RejoinAsync(string serverUrl, string code, string playerId, string token) =>
        JoinCoreAsync(serverUrl, Prefs.PlayerName, c => c.InvokeAsync<JoinResultDto>(HubMethods.Rejoin, code, playerId, token));

    async Task<string?> JoinCoreAsync(string serverUrl, string name, Func<HubConnection, Task<JoinResultDto>> call)
    {
        ExitDemo();
        _leaving = false;
        try
        {
            var conn = await EnsureConnectedAsync(serverUrl);
            var r = await call(conn);
            if (!r.Ok || r.RoomCode == null || r.PlayerId == null || r.Token == null)
                return r.Error ?? "Odaya girilemedi.";
            Prefs.ServerUrl = serverUrl.Trim();
            Prefs.PlayerName = name;
            Prefs.SaveRoom(r.RoomCode, r.PlayerId, r.Token);
            return null;
        }
        catch (Exception ex)
        {
            return FriendlyError(ex);
        }
    }

    /// <summary>Called when the app returns to the foreground: re-establish a dead connection.</summary>
    public async Task<string?> ResumeAsync()
    {
        if (IsDemo || _leaving || Status != ConnectionStatus.Disconnected) return null;
        var (code, pid, token) = Prefs.Room;
        if (code == null || pid == null || token == null) return null;
        var err = await RejoinAsync(Prefs.ServerUrl, code, pid, token);
        return err;
    }

    public async Task LeaveAsync()
    {
        _leaving = true;
        Prefs.ClearRoom();
        State = null;
        if (IsDemo) { ExitDemo(); return; }
        try
        {
            if (_conn?.State == HubConnectionState.Connected)
                await _conn.InvokeAsync(HubMethods.LeaveRoom);
        }
        catch { }
        await DisposeConnectionAsync();
        SetStatus(ConnectionStatus.Disconnected);
    }

    // ------------------------------------------------------------------ sends

    async Task Invoke(string method, params object?[] args)
    {
        if (IsDemo)
        {
            if (method == HubMethods.UpdateSettings && args[0] is RoomSettingsDto settings && State is { } cur)
                ApplyState(cur with { Settings = settings with
                {
                    MiddleGameCount = Math.Clamp(settings.MiddleGameCount, SeriesLimits.MinMiddleGames,
                        Math.Max(SeriesLimits.MinMiddleGames, settings.EnabledMiddleGames.Count)),
                } });
            else if (method == HubMethods.SendAction && args[0] is GameActionDto a && DemoHandler != null)
                await DemoHandler(a);
            else if (DemoHandler != null)
                await DemoHandler(new GameActionDto("@" + method));
            return;
        }
        if (_conn?.State != HubConnectionState.Connected) return;
        try { await _conn.SendCoreAsync(method, args); }
        catch { /* the next RoomState is the truth; ignore transient send failures */ }
    }

    /// <summary>
    /// The QR/share link for a room: {base}/j/{CODE}, where the server tells us the address other phones can
    /// reach (its LAN IP even if we are connected through localhost). Null when the server can't be reached.
    /// </summary>
    public async Task<string?> GetJoinUrlAsync(string code)
    {
        if (IsDemo) return HubRoutes.JoinPage("http://192.168.1.20:5000", code);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var dto = await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<JoinBaseDto>(
                http, Prefs.ServerUrl.TrimEnd('/') + HubRoutes.JoinBase);
            return dto == null ? null : HubRoutes.JoinPage(dto.Base, code);
        }
        catch
        {
            return null;
        }
    }

    public Task UpdateSettings(RoomSettingsDto settings) => Invoke(HubMethods.UpdateSettings, settings);
    public Task KickPlayer(string playerId) => Invoke(HubMethods.KickPlayer, playerId);
    public Task AddBot() => Invoke(HubMethods.AddBot);
    public Task StartSeries() => Invoke(HubMethods.StartSeries);
    public Task SetReady() => Invoke(HubMethods.SetReady);
    public Task ReturnToLobby() => Invoke(HubMethods.ReturnToLobby);
    public Task SendAction(GameActionDto action) => Invoke(HubMethods.SendAction, action);

    public Task Act(string type, string? target = null, string? text = null, int? number = null,
        string? choice = null, bool? flag = null, Dictionary<string, string>? map = null) =>
        SendAction(new GameActionDto(type, target, text, number, choice, flag, map));

    // ------------------------------------------------------------------ demo

    public void EnterDemo(Func<GameActionDto, Task> handler)
    {
        _ = DisposeConnectionAsync();
        IsDemo = true;
        DemoHandler = handler;
        SetStatus(ConnectionStatus.Connected);
    }

    public void ExitDemo()
    {
        if (!IsDemo) return;
        IsDemo = false;
        DemoHandler = null;
        State = null;
        SetStatus(ConnectionStatus.Disconnected);
    }

    public void InjectState(RoomStateDto s) { if (IsDemo) ApplyState(s); }
    public void InjectEvent(GameEventDto e) { if (IsDemo) GameEvent?.Invoke(e); }

    sealed class ForeverRetryPolicy : IRetryPolicy
    {
        static readonly int[] Delays = [0, 1000, 2000, 3000, 5000];
        public TimeSpan? NextRetryDelay(RetryContext ctx) =>
            TimeSpan.FromMilliseconds(ctx.PreviousRetryCount < Delays.Length ? Delays[ctx.PreviousRetryCount] : 5000);
    }
}
