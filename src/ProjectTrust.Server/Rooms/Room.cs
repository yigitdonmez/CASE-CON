using System.Security.Cryptography;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Series;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Rooms;

/// <summary>
/// One room = one lock. Every public member must be called while holding <see cref="Gate"/>.
/// Mutations queue outgoing events; <see cref="RoomOutbox"/> turns state + events into messages.
/// </summary>
public sealed class Room
{
    public const int MinPlayers = 4, MaxPlayers = 8, MaxNameLength = 16;
    public static readonly TimeSpan EmptyRoomLifetime = TimeSpan.FromMinutes(10);

    private readonly List<Player> _players = [];
    private int _nextId = 1;

    public Room(string code, TimeProvider time, Random rng)
    {
        Code = code;
        Time = time;
        Rng = rng;
        Outbox = new RoomOutbox(this);
        EmptySince = time.GetUtcNow();
    }

    public object Gate { get; } = new();
    public SemaphoreSlim SendGate { get; } = new(1, 1);
    public string Code { get; }
    public TimeProvider Time { get; }
    public Random Rng { get; }
    public RoomOutbox Outbox { get; }
    public IReadOnlyList<Player> Players => _players;
    public string HostId { get; private set; } = "";
    public RoomSettingsDto Settings { get; private set; } = new();
    public SeriesRunner? Series { get; private set; }
    public RoomStage Stage => Series?.Stage ?? RoomStage.Lobby;
    public DateTimeOffset? EmptySince { get; private set; }

    public Player? Find(string? playerId) => _players.FirstOrDefault(p => p.Id == playerId);
    private bool IsHost(string playerId) => playerId == HostId;

    public void Emit(GameEvent e) => Outbox.Enqueue(e);

    // ---------------- membership ----------------

    public (Player? Player, string? Error) AddHuman(string? rawName, string connectionId)
    {
        var name = rawName?.Trim() ?? "";
        if (name.Length is 0 or > MaxNameLength) return (null, $"İsim 1-{MaxNameLength} karakter olmalı.");
        if (Stage != RoomStage.Lobby && !Settings.LateJoin) return (null, "Oyun devam ediyor, oda kilitli.");
        if (_players.Count >= MaxPlayers) return (null, "Oda dolu.");

        var player = NewPlayer(UniqueName(name), isBot: false);
        // Late joiner: starts level with the last place, plays from the next game.
        if (Series is not null) player.Score = _players.Where(p => p != player).Select(p => p.Score).DefaultIfEmpty(0).Min();
        Attach(player, connectionId);
        return (player, null);
    }

    public Player? AddBot(string requesterId)
    {
        if (!IsHost(requesterId) || Stage != RoomStage.Lobby || _players.Count >= MaxPlayers) return null;
        var n = 1;
        while (_players.Any(p => p.Name == $"Bot {n}")) n++;
        return NewPlayer($"Bot {n}", isBot: true);
    }

    private Player NewPlayer(string name, bool isBot)
    {
        var color = Enumerable.Range(0, MaxPlayers).First(c => _players.All(p => p.ColorIndex != c));
        var player = new Player
        {
            Id = $"p{_nextId++}",
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            Name = name,
            ColorIndex = color,
            IsBot = isBot,
        };
        _players.Add(player);
        return player;
    }

    private string UniqueName(string name)
    {
        if (_players.All(p => !string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase))) return name;
        for (var n = 2; ; n++)
        {
            var suffix = $" {n}";
            var candidate = (name.Length + suffix.Length > MaxNameLength ? name[..(MaxNameLength - suffix.Length)] : name) + suffix;
            if (_players.All(p => !string.Equals(p.Name, candidate, StringComparison.CurrentCultureIgnoreCase))) return candidate;
        }
    }

    public void Attach(Player player, string connectionId)
    {
        player.ConnectionId = connectionId;
        Outbox.ForgetLastState(player.Id);
        EmptySince = null;
        EnsureHost();
    }

    /// <summary>Connection lost: the player stays in the game and gets default actions.</summary>
    public void Detach(string playerId)
    {
        if (Find(playerId) is not { } p) return;
        p.ConnectionId = null;
        AfterHumanLeft();
    }

    /// <summary>Explicit leave: removed in the lobby, kept as disconnected during a series.</summary>
    public void Leave(string playerId)
    {
        if (Find(playerId) is not { } p) return;
        if (Stage == RoomStage.Lobby) _players.Remove(p);
        else p.ConnectionId = null;
        AfterHumanLeft();
    }

    /// <summary>Returns the kicked player's connection id (if any) so it can be notified.</summary>
    public string? Kick(string requesterId, string targetId)
    {
        if (!IsHost(requesterId) || requesterId == targetId || Find(targetId) is not { } target) return null;
        var connection = target.ConnectionId;
        if (Stage == RoomStage.Lobby) _players.Remove(target);
        else
        {
            target.ConnectionId = null;
            target.Token = "";  // cannot rejoin; keeps playing on defaults
        }
        if (connection is not null) Outbox.EnqueueKick(connection);
        AfterHumanLeft();
        return connection;
    }

    private void AfterHumanLeft()
    {
        EnsureHost();
        if (!_players.Any(p => p.IsConnectedHuman)) EmptySince ??= Time.GetUtcNow();
    }

    /// <summary>The host must be a connected human whenever one exists (next in join order).</summary>
    private void EnsureHost()
    {
        if (Find(HostId) is { IsConnectedHuman: true }) return;
        var hostIndex = _players.FindIndex(p => p.Id == HostId);
        var next = _players.Skip(hostIndex + 1).Concat(_players.Take(Math.Max(0, hostIndex + 1)))
            .FirstOrDefault(p => p.IsConnectedHuman);
        if (next is not null) HostId = next.Id;
        else if (Find(HostId) is null) HostId = _players.FirstOrDefault(p => !p.IsBot)?.Id ?? "";
    }

    // ---------------- host commands ----------------

    public void UpdateSettings(string requesterId, RoomSettingsDto? settings)
    {
        if (!IsHost(requesterId) || Stage != RoomStage.Lobby || settings is null) return;
        var disabled = (settings.DisabledGames ?? []).Where(GameCatalog.MiddleGames.Contains).Distinct().ToList();
        if (disabled.Count >= GameCatalog.MiddleGames.Count) disabled = Settings.DisabledGames.ToList(); // keep at least one game
        var enabled = GameCatalog.MiddleGames.Count - disabled.Count;
        Settings = settings with
        {
            DisabledGames = disabled,
            MiddleGameCount = Math.Min(SeriesPlanner.ClampMiddleCount(settings.MiddleGameCount), enabled),
            Tempo = Enum.IsDefined(settings.Tempo) ? settings.Tempo : GameTempo.Normal,
        };
    }

    /// <param name="planOverride">Fixed game order (tests / tooling); normally planned randomly.</param>
    public bool StartSeries(string requesterId, IReadOnlyList<GameKind>? planOverride = null)
    {
        if (!IsHost(requesterId) || Stage != RoomStage.Lobby || _players.Count < MinPlayers) return false;
        Series = new SeriesRunner(this, planOverride ?? SeriesPlanner.Plan(Settings, Rng));
        Series.Start();
        return true;
    }

    public void ReturnToLobby(string requesterId)
    {
        if (IsHost(requesterId) && Stage == RoomStage.SeriesEnd) Series = null;
    }

    // ---------------- gameplay ----------------

    public void SetReady(string playerId)
    {
        if (Find(playerId) is not null) Series?.SetReady(playerId);
    }

    public void HandleAction(string playerId, GameActionDto? action)
    {
        if (action is null || Find(playerId) is null) return;
        Series?.HandleAction(playerId, action);
    }

    public void Tick()
    {
        Series?.Tick();
    }

    public bool IsExpired(DateTimeOffset now) => EmptySince is { } since && now - since >= EmptyRoomLifetime;
}
