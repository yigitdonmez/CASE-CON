using System.Globalization;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Data;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

/// <summary>
/// Takma Ad (opener): everyone secretly writes their own alias, the aliases go on the table, a short discussion
/// follows, then everyone matches every alias to its owner. All correct = points.
/// </summary>
public sealed class TakmaAdGame : MiniGameBase
{
    public const double WriteSeconds = 30, DiscussSeconds = 60, GuessingSeconds = 60;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly Dictionary<string, string> _nicknameOf = [];     // playerId -> alias
    private readonly Dictionary<string, string> _errorOf = [];        // playerId -> NicknameErrors (Write only)
    private readonly Dictionary<string, string> _ownerOf = [];        // alias -> playerId (after Write)
    private List<string> _nicknames = [];                             // display order (independent of player order)
    private readonly Dictionary<string, Dictionary<string, string>> _guesses = [];

    public override GameKind Kind => GameKind.TakmaAd;

    /// <summary>The player's alias ("" until they write one; always set once the Write phase is over).</summary>
    public string NicknameOf(string playerId) => _nicknameOf.GetValueOrDefault(playerId, "");

    protected override void OnStart() => EnterPhase(TakmaAdPhases.Write, WriteSeconds);

    /// <summary>Trims and collapses inner whitespace.</summary>
    public static string Clean(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool Same(string a, string b) => string.Compare(a, b, Tr, CompareOptions.IgnoreCase) == 0;

    /// <summary>Null when the alias is fine for this player, else a <see cref="NicknameErrors"/> code.</summary>
    private string? Check(string playerId, string alias)
    {
        if (alias.Length < TakmaAdRules.MinLength || alias.Length > TakmaAdRules.MaxLength) return NicknameErrors.Length;
        if (PlayerIds.Any(id => Same(Name(id), alias))) return NicknameErrors.RealName;
        if (_nicknameOf.Any(kv => kv.Key != playerId && Same(kv.Value, alias))) return NicknameErrors.Taken;
        return null;
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        switch (action.Type)
        {
            case Actions.SubmitNickname when Phase == TakmaAdPhases.Write:
                var alias = Clean(action.Text);
                if (Check(playerId, alias) is { } error) { _errorOf[playerId] = error; return; }
                _errorOf.Remove(playerId);
                _nicknameOf[playerId] = alias; // may change it until everyone has written one
                if (_nicknameOf.Count == PlayerIds.Count) EndPhaseNow();
                break;
            case Actions.SubmitGuess when Phase == TakmaAdPhases.Guessing:
                if (!IsValidGuess(playerId, action.Map)) return;
                _guesses[playerId] = new Dictionary<string, string>(action.Map!);
                if (_guesses.Count == PlayerIds.Count) EndPhaseNow();
                break;
        }
    }

    // Partial guesses are accepted (missing entries simply count as wrong).
    private bool IsValidGuess(string playerId, Dictionary<string, string>? map) =>
        map is not null && map.All(kv =>
            _ownerOf.ContainsKey(kv.Key) && kv.Key != _nicknameOf[playerId] &&
            Ctx.IsPlayer(kv.Value) && kv.Value != playerId);

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case TakmaAdPhases.Write:
                LockAliases();
                EnterPhase(TakmaAdPhases.Discuss, DiscussSeconds);
                break;
            case TakmaAdPhases.Discuss:
                EnterPhase(TakmaAdPhases.Guessing, GuessingSeconds);
                break;
            case TakmaAdPhases.Guessing:
                Score();
                Finish();
                break;
        }
    }

    /// <summary>A free alias from the pool (used for players who didn't write one, and by bots).</summary>
    private string RandomFreeAlias(string playerId)
    {
        var free = GamePools.Nicknames.Where(n => Check(playerId, n) is null).ToList();
        return free.Count > 0 ? Rng.Pick(free) : $"Şüpheli {PlayerIds.ToList().IndexOf(playerId) + 1}";
    }

    /// <summary>Players who didn't write one get a random free alias; then the aliases go public.</summary>
    private void LockAliases()
    {
        foreach (var id in PlayerIds)
            if (!_nicknameOf.ContainsKey(id)) _nicknameOf[id] = RandomFreeAlias(id);
        foreach (var (id, alias) in _nicknameOf) _ownerOf[alias] = id;
        _nicknames = Rng.Shuffled(_ownerOf.Keys);
        _errorOf.Clear();
    }

    private bool GuessedAll(string playerId) =>
        _guesses.TryGetValue(playerId, out var map) &&
        _nicknames.Where(n => n != _nicknameOf[playerId]).All(n => map.GetValueOrDefault(n) == _ownerOf[n]);

    public const int PerfectPoints = 2, SolePerfectPoints = 3, HiddenPoints = 1;

    /// <summary>Nobody matched this player's alias to them.</summary>
    private bool StayedHidden(string playerId)
    {
        var alias = _nicknameOf[playerId];
        return _guesses.All(g => g.Value.GetValueOrDefault(alias) != playerId);
    }

    private void Score()
    {
        var perfect = PlayerIds.Where(GuessedAll).ToList();
        var points = perfect.Count == 1 ? SolePerfectPoints : PerfectPoints;
        foreach (var id in perfect) Deltas[id] += points;
        var hidden = PlayerIds.Where(StayedHidden).ToList();
        foreach (var id in hidden) Deltas[id] += HiddenPoints;

        Summary.Add("Takma adların sahipleri:");
        foreach (var nick in _nicknames) Summary.Add($"{nick} → {Name(_ownerOf[nick])}");
        Summary.Add(perfect.Count switch
        {
            0 => "Kimse tüm takma adları doğru bilemedi.",
            1 => $"Hepsini tek başına doğru bilen: {Name(perfect[0])} (+{SolePerfectPoints})",
            _ => $"Hepsini doğru bilenler: {string.Join(", ", perfect.Select(Name))} (+{PerfectPoints})",
        });
        if (hidden.Count > 0)
            Summary.Add($"Kimsenin bulamadığı: {string.Join(", ", hidden.Select(Name))} (+{HiddenPoints})");
    }

    protected override GameViewDto CreateView(string playerId) => new TakmaAdView
    {
        Phase = Phase,
        YourNickname = NicknameOf(playerId),
        NicknameError = Phase == TakmaAdPhases.Write ? _errorOf.GetValueOrDefault(playerId) : null,
        Nicknames = _nicknames.ToList(),
        YouSubmitted = Phase switch
        {
            TakmaAdPhases.Write => _nicknameOf.ContainsKey(playerId),
            TakmaAdPhases.Guessing => _guesses.ContainsKey(playerId),
            _ => false,
        },
        SubmittedCount = Phase switch
        {
            TakmaAdPhases.Write => _nicknameOf.Count,
            TakmaAdPhases.Guessing => _guesses.Count,
            _ => 0,
        },
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == TakmaAdPhases.Write && !_nicknameOf.ContainsKey(botId) && Rng.Chance(0.5))
        {
            HandleAction(botId, new GameActionDto(Actions.SubmitNickname, Text: RandomFreeAlias(botId)));
        }
        else if (Phase == TakmaAdPhases.Guessing && !_guesses.ContainsKey(botId) && Rng.Chance(0.5))
        {
            var nicks = _nicknames.Where(n => n != _nicknameOf[botId]).ToList();
            var people = Rng.Shuffled(OthersThan(botId));
            var map = nicks.Select((n, i) => (n, people[i])).ToDictionary(x => x.n, x => x.Item2);
            HandleAction(botId, new GameActionDto(Actions.SubmitGuess, Map: map));
        }
    }
}
