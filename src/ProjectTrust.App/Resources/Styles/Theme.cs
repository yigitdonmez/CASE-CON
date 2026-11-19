namespace ProjectTrust.App.Styles;

/// <summary>
/// Single source of truth for the design system. Direction: "Sorgu Odası" (interrogation room) —
/// case-file paper, carbon ink, redaction black, one red that only ever means danger / betrayal / accusation.
/// See DESIGN.md at the repo root for the rules behind these tokens.
/// </summary>
public static class Theme
{
    // ---------- Paper ----------
    /// <summary>Page background (under the paper texture image).</summary>
    public static readonly Color Bg = Color.FromArgb("#F2EDE4");
    /// <summary>Plain sheet of paper (cards).</summary>
    public static readonly Color Paper = Color.FromArgb("#FBF8F2");
    /// <summary>Manila folder (secret / classified).</summary>
    public static readonly Color Manila = Color.FromArgb("#E8D9B5");
    public static readonly Color ManilaDark = Color.FromArgb("#D4C095");
    public static readonly Color Surface = Color.FromArgb("#EAE3D6");
    public static readonly Color Surface2 = Color.FromArgb("#DED5C4");
    /// <summary>Hairlines, rules, card outlines.</summary>
    public static readonly Color Stroke = Color.FromArgb("#CFC5B2");

    // ---------- Ink ----------
    public static readonly Color Ink = Color.FromArgb("#1C1B19");
    public static readonly Color Text = Ink;
    public static readonly Color TextMuted = Color.FromArgb("#6A6357");
    public static readonly Color TextFaint = Color.FromArgb("#A39A89");
    /// <summary>Redaction bars, the interrogation lamp's darkness.</summary>
    public static readonly Color Redact = Color.FromArgb("#0D0D0D");
    public static readonly Color OnAccent = Color.FromArgb("#F2EDE4");
    public static readonly Color OnInk = OnAccent;

    // ---------- Meaningful colors (each has exactly one job) ----------
    /// <summary>Primary action = black ink stamp / ink-filled tab.</summary>
    public static readonly Color Accent = Ink;
    public static readonly Color AccentSoft = Surface;
    /// <summary>RED = danger, betrayal, accusation, explosions, running out of time. Nothing else.</summary>
    public static readonly Color Signal = Color.FromArgb("#E1251B");
    /// <summary>Oxblood wax-seal red: small brand touches on the home and lobby screens only (stamps, rules).
    /// Never in a game, never for meaning: danger stays <see cref="Signal"/>.</summary>
    public static readonly Color Seal = Color.FromArgb("#7E1A16");
    public static readonly Color SignalSoft = Color.FromArgb("#F6D9D3");
    /// <summary>Faded typewriter blue = calm information, "you", confirmations.</summary>
    public static readonly Color Blue = Color.FromArgb("#2F4A6D");
    public static readonly Color BlueSoft = Color.FromArgb("#DCE2E8");
    /// <summary>Positive points (archival green ink).</summary>
    public static readonly Color Success = Color.FromArgb("#2E6B4A");
    public static readonly Color SuccessSoft = Color.FromArgb("#DCE6DA");
    public static readonly Color Danger = Signal;
    public static readonly Color DangerSoft = SignalSoft;
    public static readonly Color Warm = Signal;
    public static readonly Color WarmSoft = SignalSoft;
    public static readonly Color Info = Blue;

    /// <summary>Private information is a manila folder, never a colored role background.</summary>
    public static readonly Color Secret = Ink;
    public static readonly Color SecretBg = Manila;

    /// <summary>Full-screen flash for explosions/bangs.</summary>
    public static readonly Color Flash = Signal;

    // ---------- Suspect palette (ColorIndex 0..7): muted "ink" tones that sit on paper ----------
    public static readonly Color[] PlayerColors =
    [
        Color.FromArgb("#B8423A"), // brick
        Color.FromArgb("#2F5D8C"), // navy
        Color.FromArgb("#3E7A55"), // bottle green
        Color.FromArgb("#C08A1E"), // ochre
        Color.FromArgb("#6B4E8F"), // plum
        Color.FromArgb("#C8642B"), // rust
        Color.FromArgb("#2E7F7B"), // teal
        Color.FromArgb("#A9497A"), // magenta ink
    ];

    public static Color PlayerColor(int index) => PlayerColors[((index % 8) + 8) % 8];

    // ---------- Package colors (Sıcak Paket) ----------
    public static Color PackageColor(string color) => color switch
    {
        "Mavi" => Color.FromArgb("#2F5D8C"),
        "Kirmizi" => Color.FromArgb("#B8423A"),
        "Sari" => Color.FromArgb("#C08A1E"),
        _ => Ink,
    };

    // ---------- Type scale (Darker Grotesque runs small: sizes are a step larger than usual) ----------
    public const double FontDisplay = 64;
    public const double FontH1 = 40;
    public const double FontH2 = 26;
    public const double FontBody = 19;
    public const double FontCaption = 15;
    public const double FontButton = 22;
    /// <summary>Typewriter labels (Courier) look bigger than they are: keep them small.</summary>
    public const double FontLabel = 13;

    /// <summary>Body text: Darker Grotesque Medium.</summary>
    public const string FontRegular = "BodyMedium";
    /// <summary>Emphasis: Darker Grotesque ExtraBold.</summary>
    public const string FontBold = "BodyBold";
    /// <summary>Condensed poster display (titles, big numbers, stamps): Anton. Always uppercase.</summary>
    public const string FontHead = "Anton";
    /// <summary>Typewriter (case-file labels, file numbers, narrator lines): Courier Prime.</summary>
    public const string FontType = "TypeRegular";
    public const string FontTypeBold = "TypeBold";
    /// <summary>Worn typewriter for rubber-stamp words (GİZLİ, SUÇLU…): Special Elite.</summary>
    public const string FontStamp = "Stamp";
    /// <summary>Dot-matrix: ONLY for machine readouts inside the fiction (the polygraph, the vault display).</summary>
    public const string FontDot = "Doto";

    // ---------- Shape & spacing: paper has sharp corners ----------
    public const double Radius = 3;
    public const double RadiusSmall = 2;
    public const double Gap = 12;
    public const double Pad = 18;
    public const double ButtonHeight = 60;
    public const double BigButtonHeight = 88;
}
