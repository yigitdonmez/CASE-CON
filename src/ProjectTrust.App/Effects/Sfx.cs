namespace ProjectTrust.App.Effects;

/// <summary>Named sound cues. Views call <see cref="Sfx.Play"/> with one of these; the mapping to files lives in Sfx.</summary>
public enum SfxKind
{
    /// <summary>Generic button tap (soft).</summary>
    Tap,
    /// <summary>Rubber stamp thud (votes, lock-ins, verdicts).</summary>
    Stamp,
    /// <summary>Single typewriter key (typed narrator text; throttled).</summary>
    Type,
    /// <summary>Typewriter carriage return / bell (new case page).</summary>
    Bell,
    /// <summary>Paper / folder slide (reveals, page changes).</summary>
    Paper,
    /// <summary>Clock tick for the last seconds.</summary>
    Tick,
    /// <summary>Alarm / buzzer (time up, wrong).</summary>
    Alarm,
    /// <summary>Explosion (grenade, hot package).</summary>
    Boom,
    /// <summary>Revolver dry click / cylinder.</summary>
    Click,
    /// <summary>Gunshot (Son Tetik).</summary>
    Bang,
    /// <summary>Points counting up on the scoreboard (short blip).</summary>
    Count,
    /// <summary>Positive reveal (win, correct).</summary>
    Good,
    /// <summary>Negative reveal (betrayal, loss).</summary>
    Bad,
    /// <summary>Gavel / door slam for the final verdict.</summary>
    Gavel,
    /// <summary>Interrogation lamp switching on (Parmak İzi).</summary>
    Lamp,
    /// <summary>A settings switch (sound on/off).</summary>
    Toggle,
    /// <summary>A sheet opening over the screen (in-game rules).</summary>
    Open,
    /// <summary>A parcel landing in your hands / being sent (Sıcak Paket).</summary>
    Package,
    /// <summary>The polygraph switching on as the story starts (Sahte Dedektör).</summary>
    Polygraph,
}

/// <summary>
/// Sound effects. Fire-and-forget, never throws, respects the mute preference.
/// Backend: Sfx.Audio.cs (Plugin.Maui.Audio, files in Resources/Raw/sfx).
/// </summary>
public static partial class Sfx
{
    public static void Play(SfxKind kind) => PlayCore(kind);

    static partial void PlayCore(SfxKind kind);
}
