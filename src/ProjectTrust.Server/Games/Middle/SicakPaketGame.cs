using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class SicakPaketGame : MiniGameBase
{
    public const double GameSeconds = 120, MustSendSeconds = 15, StealableAfterSeconds = 30;
    public static readonly int[] Values = [2, -1, -2];

    public sealed class Package(string color, int value, string firstReceiverId, DateTimeOffset now)
    {
        public string Color { get; } = color;
        public int Value { get; } = value;
        public string FirstReceiverId { get; } = firstReceiverId;
        public string HolderId { get; set; } = firstReceiverId;
        public DateTimeOffset HeldSince { get; set; } = now;
        public bool FirstPassDone { get; set; }
        public bool MustBeSent => !FirstPassDone;
        public DateTimeOffset StealableAt => HeldSince + TimeSpan.FromSeconds(StealableAfterSeconds);
    }

    private readonly List<Package> _packages = [];

    public override GameKind Kind => GameKind.SicakPaket;
    public IReadOnlyList<Package> Packages => _packages;
    public Package Get(string color) => _packages.Single(p => p.Color == color);

    protected override void OnStart()
    {
        var values = Rng.Shuffled(Values);
        var receivers = Rng.Shuffled(PlayerIds);
        for (var i = 0; i < PackageColors.All.Length; i++)
        {
            var pkg = new Package(PackageColors.All[i], values[i], receivers[i], Now);
            _packages.Add(pkg);
            // Only the receiver is told; who received first stays secret from the event stream.
            Ctx.Emit(EventKinds.PackageReceived, new() { ["color"] = pkg.Color, ["fromId"] = "", ["toId"] = pkg.HolderId }, pkg.HolderId);
        }
        EnterPhase(SicakPaketPhases.Playing, GameSeconds);
    }

    protected override void OnTick(DateTimeOffset now)
    {
        foreach (var pkg in _packages.Where(p => p.MustBeSent && now >= p.HeldSince + TimeSpan.FromSeconds(MustSendSeconds)))
            Transfer(pkg, Rng.Pick(OthersThan(pkg.HolderId).ToList()), stolen: false);
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        var pkg = _packages.FirstOrDefault(p => p.Color == action.Choice);
        if (pkg is null) return;
        switch (action.Type)
        {
            case Actions.Send when pkg.HolderId == playerId && Now >= SendableAt(pkg) && Ctx.IsPlayer(action.TargetPlayerId) && action.TargetPlayerId != playerId:
                Transfer(pkg, action.TargetPlayerId!, stolen: false);
                break;
            case Actions.Steal when pkg.HolderId != playerId && !pkg.MustBeSent && Now >= pkg.StealableAt:
                Transfer(pkg, playerId, stolen: true);
                break;
        }
    }

    public static DateTimeOffset SendableAt(Package pkg) => pkg.HeldSince + TimeSpan.FromSeconds(SicakPaketRules.SendCooldownSeconds);

    private void Transfer(Package pkg, string toId, bool stolen)
    {
        var fromId = pkg.HolderId;
        pkg.HolderId = toId;
        pkg.HeldSince = Now;
        pkg.FirstPassDone = true;
        Ctx.Emit(stolen ? EventKinds.PackageStolen : EventKinds.PackageReceived,
            new() { ["color"] = pkg.Color, ["fromId"] = fromId, ["toId"] = toId });
    }

    protected override void OnPhaseEnd()
    {
        Summary.Add("Süre doldu! Paketler açıldı:");
        foreach (var pkg in _packages)
        {
            Deltas[pkg.HolderId] += pkg.Value;
            Summary.Add($"{ColorName(pkg.Color)} paket ({Signed(pkg.Value)}) son olarak {Name(pkg.HolderId)} oyuncusunda kaldı. İlk alan: {Name(pkg.FirstReceiverId)}.");
        }
        EmitReveal();
        Finish();
    }

    public static string ColorName(string color) => color switch
    {
        PackageColors.Mavi => "Mavi",
        PackageColors.Kirmizi => "Kırmızı",
        _ => "Sarı",
    };

    protected override GameViewDto CreateView(string playerId) => new SicakPaketView
    {
        Phase = Phase,
        Packages = _packages.Select(p => new PackageDto(
            p.Color, p.HolderId, p.HeldSince, p.StealableAt,
            MustBeSent: p.MustBeSent && p.HolderId == playerId,
            YourKnownValue: p.FirstReceiverId == playerId ? p.Value : null)).ToList(),
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        var mine = _packages.Where(p => p.HolderId == botId).ToList();
        foreach (var pkg in mine)
        {
            if (Rng.Chance(pkg.MustBeSent ? 0.5 : 0.25))
            {
                HandleAction(botId, new GameActionDto(Actions.Send, TargetPlayerId: Rng.Pick(OthersThan(botId).ToList()), Choice: pkg.Color));
                return;
            }
        }
        var stealable = _packages.Where(p => p.HolderId != botId && !p.MustBeSent && now >= p.StealableAt).ToList();
        if (stealable.Count > 0 && Rng.Chance(0.2))
            HandleAction(botId, new GameActionDto(Actions.Steal, Choice: Rng.Pick(stealable).Color));
    }
}
