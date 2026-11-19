using System.Text.Json.Serialization;

namespace ProjectTrust.Shared;

// =====================================================================
//  PROJECT TRUST - SHARED CONTRACTS (server <-> client)
//  Server is authoritative. After every change the server pushes a full,
//  PERSONALIZED RoomStateDto to each player (private info only to its owner).
//  Transient effects (shake, explosion, etc.) are pushed as GameEventDto.
//  All timestamps are UTC DateTimeOffset. Clients compute clock offset from
//  RoomStateDto.ServerNow.
// =====================================================================

public static class HubRoutes
{
    public const string Hub = "/hub";
    /// <summary>GET → <see cref="JoinBaseDto"/>: the address other phones should use (for the lobby QR code).</summary>
    public const string JoinBase = "/join-base";
    /// <summary>QR landing page: {base}/j/{CODE}.</summary>
    public static string JoinPage(string baseUrl, string code) => $"{baseUrl.TrimEnd('/')}/j/{code}";
}

/// <summary>Series length limits shared by the server and the lobby stepper.</summary>
public static class SeriesLimits
{
    public const int MinMiddleGames = 1;
    /// <summary>Equals the number of middle games in the pool (checked by GameRegistrationTests).</summary>
    public const int MaxMiddleGames = 10;
    public const int DefaultMiddleGames = 5;
}

/// <summary>Answer of <see cref="HubRoutes.JoinBase"/>.</summary>
public sealed record JoinBaseDto(string Base);

/// <summary>Client -> Server hub method names.</summary>
public static class HubMethods
{
    public const string CreateRoom = nameof(CreateRoom);       // (string playerName) -> JoinResultDto
    public const string JoinRoom = nameof(JoinRoom);           // (string code, string playerName) -> JoinResultDto
    public const string Rejoin = nameof(Rejoin);               // (string code, string playerId, string token) -> JoinResultDto
    public const string LeaveRoom = nameof(LeaveRoom);         // ()
    public const string UpdateSettings = nameof(UpdateSettings); // (RoomSettingsDto) host only
    public const string KickPlayer = nameof(KickPlayer);       // (string playerId) host only
    public const string AddBot = nameof(AddBot);               // () host only, for testing
    public const string StartSeries = nameof(StartSeries);     // () host only
    public const string SetReady = nameof(SetReady);           // () marks "Hazırım" on Intro / Results screens
    public const string SendAction = nameof(SendAction);       // (GameActionDto)
    public const string ReturnToLobby = nameof(ReturnToLobby); // () host only, from SeriesEnd
}

/// <summary>Server -> Client callback names.</summary>
public static class ClientMethods
{
    public const string RoomState = nameof(RoomState); // (RoomStateDto)
    public const string GameEvent = nameof(GameEvent); // (GameEventDto)
    public const string Kicked = nameof(Kicked);       // ()
}

public enum GameKind
{
    TakmaAd = 1,
    AcikArtirma = 2,
    FarkliEmoji = 3,
    SicakPaket = 4,
    Ortaklik = 5,
    ElBombasi = 6,
    Kaptan = 7,
    SahteDedektor = 8,
    Azinlik = 9,
    Soygun = 10,
    ParmakIzi = 11,
    // Finals
    LiderAvi = 101,
    SonKasa = 102,
    SonTetik = 103,
}

public enum RoomStage
{
    Lobby = 0,
    Intro = 1,        // reading / rules screen before each game
    Playing = 2,
    RoundResults = 3, // animated scoreboard after each game
    SeriesEnd = 4,    // final standings
}

public sealed record JoinResultDto(bool Ok, string? Error, string? RoomCode, string? PlayerId, string? Token);

/// <summary>How long the timed phases (talking, deciding, reveals) last: Fast x0.75, Relaxed x1.5.</summary>
public enum GameTempo { Normal = 0, Fast = 1, Relaxed = 2 }

/// <summary>Host's series settings (lobby only). The server sanitizes every update.</summary>
public sealed record RoomSettingsDto(int MiddleGameCount = 5)
{
    /// <summary>Middle games the host switched off (never all of them).</summary>
    public IReadOnlyList<GameKind> DisabledGames { get; init; } = [];
    public GameTempo Tempo { get; init; } = GameTempo.Normal;
    /// <summary>False = the room locks when the series starts. True = newcomers may join and play from the next game.</summary>
    public bool LateJoin { get; init; }

    public static double TempoFactor(GameTempo tempo) => tempo switch
    {
        GameTempo.Fast => 0.75,
        GameTempo.Relaxed => 1.5,
        _ => 1.0,
    };

    /// <summary>Middle games that can be planned with these settings.</summary>
    public IReadOnlyList<GameKind> EnabledMiddleGames => GameLists.Middle.Where(g => !DisabledGames.Contains(g)).ToList();
}

/// <summary>Which games can come up where (shared so the lobby can list the pool).</summary>
public static class GameLists
{
    public static readonly IReadOnlyList<GameKind> Middle =
    [
        GameKind.AcikArtirma, GameKind.FarkliEmoji, GameKind.SicakPaket, GameKind.Ortaklik, GameKind.ElBombasi,
        GameKind.Kaptan, GameKind.SahteDedektor, GameKind.Azinlik, GameKind.Soygun, GameKind.ParmakIzi,
    ];

    public static readonly IReadOnlyList<GameKind> Finals = [GameKind.LiderAvi, GameKind.SonKasa, GameKind.SonTetik];
}

public sealed record PlayerDto(
    string Id,
    string Name,
    int Score,
    int ColorIndex,     // 0..7, stable per room, client maps to palette
    bool IsHost,
    bool IsBot,
    bool IsConnected);

public sealed record SeriesInfoDto(
    int GameNumber,       // 1-based index of current game in series
    int TotalGames,       // 1 (TakmaAd) + middle + 1 (final)
    GameKind? CurrentGame,
    bool IsFinal)
{
    /// <summary>Rules of the current game (same lines as the briefing), for the in-game "Kurallar" sheet.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];
}

public sealed record IntroDto(
    GameKind Game,
    string Title,
    string Tagline,               // one short sentence
    IReadOnlyList<string> Rules,  // short bullet lines, Turkish
    int ReadSeconds,
    DateTimeOffset EndsAt,
    IReadOnlyList<string> ReadyPlayerIds);

public sealed record ScoreRowDto(
    string PlayerId,
    string Name,
    int ColorIndex,
    int Before,
    int Delta,
    int After,
    int RankBefore,   // 1-based, ties share rank
    int RankAfter);

public sealed record RoundResultsDto(
    GameKind Game,
    string Title,
    IReadOnlyList<string> Summary,     // what happened, e.g. "Gerçek değer 450 idi."
    IReadOnlyList<ScoreRowDto> Rows,   // ordered by RankAfter
    bool IsLastGame,
    DateTimeOffset EndsAt,
    IReadOnlyList<string> ReadyPlayerIds);

public sealed record RoomStateDto(
    string Code,
    RoomStage Stage,
    string YouId,
    string HostId,
    IReadOnlyList<PlayerDto> Players,
    RoomSettingsDto Settings,
    DateTimeOffset ServerNow,
    SeriesInfoDto? Series,
    IntroDto? Intro,          // set when Stage == Intro
    GameViewDto? Game,        // set when Stage == Playing (personalized)
    RoundResultsDto? Results, // set when Stage == RoundResults or SeriesEnd (SeriesEnd: Rows = final standings)
    int MinPlayers,
    int MaxPlayers);

/// <summary>Generic player action. Only the fields relevant to Type are used.</summary>
public sealed record GameActionDto(
    string Type,
    string? TargetPlayerId = null,
    string? Text = null,
    int? Number = null,
    string? Choice = null,
    bool? Flag = null,
    Dictionary<string, string>? Map = null);

/// <summary>Transient effect trigger. Data values are strings.</summary>
public sealed record GameEventDto(string Kind, Dictionary<string, string> Data);

// =====================================================================
//  ACTION TYPES (GameActionDto.Type) and CHOICES
// =====================================================================
public static class Actions
{
    // TakmaAd
    public const string SubmitNickname = nameof(SubmitNickname); // Text: the alias you typed (can be changed until everyone is done)
    public const string SubmitGuess = nameof(SubmitGuess);   // Map: nickname -> playerId (all nicknames except your own)
    // AcikArtirma
    public const string Bid = nameof(Bid);                   // +10
    // FarkliEmoji, Kaptan(captain vote)
    public const string Vote = nameof(Vote);                 // TargetPlayerId
    // SahteDedektor, LiderAvi
    public const string Believe = nameof(Believe);           // Flag: true = İNANDIM, false = SAÇMALIYOR
    public const string NarratorReady = nameof(NarratorReady); // narrator skips prepare phase
    // SicakPaket, ElBombasi
    public const string Send = nameof(Send);                 // TargetPlayerId (+ Choice = package color for SicakPaket)
    public const string Steal = nameof(Steal);               // Choice = package color
    // Ortaklik, Azinlik, Soygun, SonKasa, SonTetik
    public const string Choose = nameof(Choose);             // Choice
    // Kaptan
    public const string SetAllocation = nameof(SetAllocation); // TargetPlayerId, Number (>=0)
    public const string SubmitDistribution = nameof(SubmitDistribution);
    public const string Approve = nameof(Approve);           // Flag: true = Kabul, false = Reddet
    // LiderAvi, SonKasa
    public const string PlaceBet = nameof(PlaceBet);         // Number (0..your score)
    // ParmakIzi
    public const string Press = nameof(Press);               // Flag: true = lamp was lit, false = pressed in the dark; Number = reaction ms
}

public static class Choices
{
    public const string Paylas = "Paylas";
    public const string Cal = "Cal";
    public const string Katil = "Katil";
    public const string Sabote = "Sabote";
    public const string Kac = "Kac";
    public const string Devam = "Devam";
    public const string Dur = "Dur";
    public const string A = "A";
    public const string B = "B";
    public const string C = "C";
}

public static class PackageColors
{
    public const string Mavi = "Mavi";
    public const string Kirmizi = "Kirmizi";
    public const string Sari = "Sari";
    public static readonly string[] All = [Mavi, Kirmizi, Sari];
}

// =====================================================================
//  EVENT KINDS (GameEventDto.Kind). Data keys listed in comments.
// =====================================================================
public static class EventKinds
{
    public const string BidPlaced = nameof(BidPlaced);           // playerId, amount
    public const string BombReceived = nameof(BombReceived);     // (only to receiver)
    public const string BombExploded = nameof(BombExploded);     // victimId
    public const string PackageReceived = nameof(PackageReceived); // color, fromId, toId
    public const string PackageStolen = nameof(PackageStolen);   // color, fromId, toId
    public const string TriggerClick = nameof(TriggerClick);     // round
    public const string TriggerBang = nameof(TriggerBang);       // round
    public const string Reveal = nameof(Reveal);                 // generic "results revealed" moment
    public const string PhaseChanged = nameof(PhaseChanged);     // phase
    public const string Pressed = nameof(Pressed);               // playerId (Parmak İzi: someone tapped)
}

// =====================================================================
//  GAME VIEWS (polymorphic, personalized per player)
//  Common: Phase (string, game-specific constants below), PhaseEndsAt.
// =====================================================================
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$view")]
[JsonDerivedType(typeof(TakmaAdView), "TakmaAd")]
[JsonDerivedType(typeof(AcikArtirmaView), "AcikArtirma")]
[JsonDerivedType(typeof(FarkliEmojiView), "FarkliEmoji")]
[JsonDerivedType(typeof(SicakPaketView), "SicakPaket")]
[JsonDerivedType(typeof(OrtaklikView), "Ortaklik")]
[JsonDerivedType(typeof(ElBombasiView), "ElBombasi")]
[JsonDerivedType(typeof(KaptanView), "Kaptan")]
[JsonDerivedType(typeof(SahteDedektorView), "SahteDedektor")]
[JsonDerivedType(typeof(AzinlikView), "Azinlik")]
[JsonDerivedType(typeof(SoygunView), "Soygun")]
[JsonDerivedType(typeof(ParmakIziView), "ParmakIzi")]
[JsonDerivedType(typeof(LiderAviView), "LiderAvi")]
[JsonDerivedType(typeof(SonKasaView), "SonKasa")]
[JsonDerivedType(typeof(SonTetikView), "SonTetik")]
public abstract record GameViewDto
{
    /// <summary>Which game this view belongs to (not sent over the wire; the "$view" tag already says it).</summary>
    [JsonIgnore] public abstract GameKind Kind { get; }

    public required string Phase { get; init; }
    public DateTimeOffset? PhaseEndsAt { get; init; }
    /// <summary>Full length of the current phase in seconds (for countdown bars). Set by the server.</summary>
    public double? PhaseSeconds { get; init; }
}

// ---------- 1. Takma Ad ----------
public static class TakmaAdPhases
{
    public const string Write = nameof(Write);       // 30s, secretly type your own alias (Actions.SubmitNickname)
    public const string Discuss = nameof(Discuss);   // 60s, the aliases are on the table
    public const string Guessing = nameof(Guessing); // 60s, match every alias to its owner
}
public static class TakmaAdRules
{
    public const int MinLength = 2, MaxLength = 16;
}
/// <summary>Why a typed alias was refused (TakmaAdView.NicknameError).</summary>
public static class NicknameErrors
{
    public const string Length = nameof(Length);     // too short / too long
    public const string Taken = nameof(Taken);       // someone already wrote it
    public const string RealName = nameof(RealName); // it's a player's real name
}
public sealed record TakmaAdView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.TakmaAd;

    public required string YourNickname { get; init; }                // "" until you write one
    public required IReadOnlyList<string> Nicknames { get; init; }    // all aliases (empty during Write)
    public string? NicknameError { get; init; }  // Write: why your last alias was refused (NicknameErrors), else null
    public bool YouSubmitted { get; init; }   // wrote (Write) / guessed (Guessing)
    public int SubmittedCount { get; init; }
}

// ---------- 2. Açık Artırma ----------
public static class AcikArtirmaPhases
{
    public const string Bidding = nameof(Bidding); // ends 15s after last bid (first window 30s)
}
public sealed record BidDto(string PlayerId, int Amount, DateTimeOffset At);
public sealed record AcikArtirmaView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.AcikArtirma;

    public required string ItemName { get; init; }
    public required string ItemEmoji { get; init; }
    public int EstimatedPrice { get; init; }    // public estimate; the hidden true value varies around it
    public string? YourHint { get; init; }      // only for the hinted player, e.g. "400 - 600 arası"
    public int CurrentBid { get; init; }        // starts at 0
    public string? CurrentBidderId { get; init; }
    public required IReadOnlyList<BidDto> Bids { get; init; } // newest last
    public int BidStep { get; init; } = 10;
}

// ---------- 3. Farklı Emoji ----------
public static class FarkliEmojiPhases
{
    public const string Discuss = nameof(Discuss); // 120s
    public const string Voting = nameof(Voting);   // 20s
}
public sealed record FarkliEmojiView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.FarkliEmoji;

    public required string YourEmoji { get; init; } // odd player does NOT know they are odd
    public string? YourVoteTargetId { get; init; }
    public int VotedCount { get; init; }
}

// ---------- 4. Sıcak Paket ----------
public static class SicakPaketRules
{
    /// <summary>A received package cannot be sent on for this many seconds (HeldSince + this).</summary>
    public const int SendCooldownSeconds = 5;
}
public static class SicakPaketPhases
{
    public const string Playing = nameof(Playing); // 120s
}
public sealed record PackageDto(
    string Color,
    string HolderId,
    DateTimeOffset HeldSince,
    DateTimeOffset StealableAt,  // HeldSince + 30s
    bool MustBeSent,             // holder is the first receiver and has not passed it yet
    int? YourKnownValue);        // only set for the player who first received this package
public sealed record SicakPaketView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.SicakPaket;

    public required IReadOnlyList<PackageDto> Packages { get; init; }
}

// ---------- 5. Ortaklık ----------
public static class OrtaklikPhases
{
    public const string Talk = nameof(Talk);     // 15s
    public const string Choose = nameof(Choose); // 8s
    public const string Reveal = nameof(Reveal); // 4s
}
public sealed record PairDto(string PlayerAId, string PlayerBId);
public sealed record PairResultDto(string PlayerAId, string ChoiceA, int DeltaA, string PlayerBId, string ChoiceB, int DeltaB);
public sealed record OrtaklikView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.Ortaklik;

    public int Round { get; init; }          // 1-based
    public int TotalRounds { get; init; }
    public required IReadOnlyList<PairDto> Pairs { get; init; }
    public string? YourPartnerId { get; init; } // null = sitting out this round
    public string? YourChoice { get; init; }
    public IReadOnlyList<PairResultDto>? RoundResults { get; init; } // during Reveal
    public int YourTotal { get; init; }      // your running total in this game
}

// ---------- 6. El Bombası ----------
public static class ElBombasiPhases
{
    public const string Playing = nameof(Playing);
    public const string Exploded = nameof(Exploded); // short pause before results
}
public sealed record ElBombasiView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.ElBombasi;

    public bool YouHaveBomb { get; init; }
    public DateTimeOffset? ReceivedAt { get; init; }
    public DateTimeOffset? CanSendAt { get; init; }   // ReceivedAt + 5s
    public string? VictimId { get; init; }            // set in Exploded
    public string? LastSenderId { get; init; }        // set in Exploded: who passed it to the victim (+1), null if nobody
}

// ---------- 7. Kaptan ----------
public static class KaptanPhases
{
    public const string CaptainVote = nameof(CaptainVote); // 30s
    public const string Distribute = nameof(Distribute);   // 60s
    public const string Approval = nameof(Approval);       // 20s
    public const string Reveal = nameof(Reveal);           // 5s
}
public sealed record KaptanView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.Kaptan;

    public string? CaptainId { get; init; }
    public int Pool { get; init; }
    public required IReadOnlyDictionary<string, int> Allocation { get; init; } // live, visible to all
    public int Unallocated { get; init; }
    public string? YourVoteTargetId { get; init; }  // captain vote
    public bool? YourApproval { get; init; }
    public int VotedCount { get; init; }
    public int? AcceptCount { get; init; }          // Reveal only
    public int? RejectCount { get; init; }          // Reveal only
    public bool? Accepted { get; init; }            // Reveal only
}

// ---------- 8. Sahte Dedektör ----------
public static class SahteDedektorPhases
{
    public const string Prepare = nameof(Prepare); // 10s, narrator reads command
    public const string Story = nameof(Story);     // 45s
    public const string Voting = nameof(Voting);   // 15s
    public const string Reveal = nameof(Reveal);   // 5s
}
public sealed record SahteDedektorView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.SahteDedektor;

    public int Round { get; init; }
    public int TotalRounds { get; init; }   // ceil(log2(n))
    public required string NarratorId { get; init; }
    public bool? YourCommandIsTruth { get; init; } // narrator only: true = GERÇEK BİR ANINI ANLAT, false = İLGİNÇ BİR ANI UYDUR
    public bool? YourVote { get; init; }
    public int VotedCount { get; init; }
    public bool? RevealedTruth { get; init; }        // Reveal only
    public IReadOnlyDictionary<string, bool>? RevealedVotes { get; init; } // Reveal only
}

// ---------- 9. Azınlık ----------
public static class AzinlikPhases
{
    public const string Talk = nameof(Talk);     // 20s
    public const string Choose = nameof(Choose); // 10s, then flip phone
    public const string Flip = nameof(Flip);     // 4s countdown "3-2-1"
    public const string Reveal = nameof(Reveal); // 6s
}
public sealed record AzinlikView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.Azinlik;

    public string? YourChoice { get; init; }
    public int ChosenCount { get; init; }
    public IReadOnlyDictionary<string, string>? RevealedChoices { get; init; } // Reveal only: playerId -> A/B/C
    public IReadOnlyList<string>? WinningOptions { get; init; }                // Reveal only
}

// ---------- 10. Soygun ----------
public static class SoygunPhases
{
    public const string Talk = nameof(Talk);     // 60s
    public const string Choose = nameof(Choose); // 10s
    public const string Reveal = nameof(Reveal); // 6s
}
public sealed record SoygunView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.Soygun;

    public string? YourChoice { get; init; }
    public int ChosenCount { get; init; }
    public IReadOnlyDictionary<string, string>? RevealedChoices { get; init; } // Reveal only
}

// ---------- 11. Parmak İzi ----------
public static class ParmakIziPhases
{
    public const string Armed = nameof(Armed);   // untimed: dark until LightAt, then a 3s window
    public const string Reveal = nameof(Reveal); // 4s, round results
}
/// <summary>Your tap this round: reaction in ms (null if early) and whether you tapped before the lamp.</summary>
public sealed record PressDto(int? Ms, bool Early);
/// <summary>One line of a round's result. Ms null + Early false = didn't tap in time.</summary>
public sealed record RoundPressDto(string PlayerId, int? Ms, bool Early, bool Fastest);
public sealed record ParmakIziView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.ParmakIzi;

    public int Round { get; init; }
    public int TotalRounds { get; init; }
    public DateTimeOffset? LightAt { get; init; }       // Armed only: when the lamp lights (server time)
    public PressDto? YourPress { get; init; }
    public int PressedCount { get; init; }
    public required IReadOnlyList<RoundPressDto> Presses { get; init; } // Reveal only, fastest first
    public required IReadOnlyDictionary<string, int> Tally { get; init; } // points so far in this game
}

// ---------- Final A. Lider Avı ----------
public static class LiderAviPhases
{
    public const string Betting = nameof(Betting); // 20s, listeners bet
    public const string Story = nameof(Story);     // 60s
    public const string Voting = nameof(Voting);   // 15s
    public const string Reveal = nameof(Reveal);   // 6s
}
public sealed record LiderAviView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.LiderAvi;

    public required string NarratorId { get; init; }
    public int NarratorIndex { get; init; }        // 1-based when several tied leaders narrate in turn
    public int NarratorCount { get; init; }
    public bool? YourCommandIsTruth { get; init; } // narrator only
    public int YourMaxBet { get; init; }           // max(0, your current score)
    public int? YourBet { get; init; }
    public bool? YourVote { get; init; }
    public int BetCount { get; init; }
    public int VotedCount { get; init; }
    public bool? RevealedTruth { get; init; }
    public IReadOnlyDictionary<string, int>? RevealedDeltas { get; init; }
}

// ---------- Final B. Son Kasa ----------
public static class SonKasaPhases
{
    public const string Deposit = nameof(Deposit); // 20s
    public const string Talk = nameof(Talk);       // 60s
    public const string Choose = nameof(Choose);   // 10s
    public const string Reveal = nameof(Reveal);   // 6s
}
public sealed record SonKasaView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.SonKasa;

    public int YourMaxDeposit { get; init; }  // max(0, your current score)
    public int? YourDeposit { get; init; }
    public int VaultTotal { get; init; }      // total is public, individual deposits are secret
    public int DepositedCount { get; init; }
    public string? YourChoice { get; init; }
    public int ChosenCount { get; init; }
    public IReadOnlyDictionary<string, string>? RevealedChoices { get; init; }
    public IReadOnlyDictionary<string, int>? RevealedDeltas { get; init; }
}

// ---------- Final C. Son Tetik ----------
public static class SonTetikPhases
{
    public const string Decide = nameof(Decide);   // 15s, talk + choose Devam/Dur
    public const string Trigger = nameof(Trigger); // 3s, trigger pulled animation
    public const string Ended = nameof(Ended);     // 5s
}
public static class SonTetikStatus
{
    public const string Active = nameof(Active);
    public const string Stopped = nameof(Stopped);
    public const string Dead = nameof(Dead);
}
public sealed record SonTetikView : GameViewDto
{
    [JsonIgnore] public override GameKind Kind => GameKind.SonTetik;

    public int Round { get; init; }                 // 1..10
    public int ChambersLeft { get; init; }          // 10,9,...,1 -> bang chance = 1/ChambersLeft
    public required IReadOnlyDictionary<string, string> Statuses { get; init; } // playerId -> SonTetikStatus (public)
    public required IReadOnlyDictionary<string, int> Banks { get; init; }       // public accumulated points
    public string? YourChoice { get; init; }
    public bool? LastTriggerBanged { get; init; }
}
