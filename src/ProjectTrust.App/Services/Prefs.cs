namespace ProjectTrust.App.Services;

/// <summary>Persisted user settings and last-room credentials (for rejoin).</summary>
public static class Prefs
{
    public const string DefaultServer = "http://10.0.2.2:5000"; // Android emulator -> host machine

    public static string PlayerName
    {
        get => Preferences.Default.Get("name", "");
        set => Preferences.Default.Set("name", value);
    }

    public static string ServerUrl
    {
        get => Preferences.Default.Get("server", DefaultServer);
        set => Preferences.Default.Set("server", value);
    }

    /// <summary>Sound effects on/off (default on).</summary>
    public static bool SoundOn
    {
        get => Preferences.Default.Get("sound", true);
        set => Preferences.Default.Set("sound", value);
    }

    public static (string? Code, string? PlayerId, string? Token) Room
    {
        get
        {
            var code = Preferences.Default.Get<string?>("room.code", null);
            var pid = Preferences.Default.Get<string?>("room.player", null);
            var tok = Preferences.Default.Get<string?>("room.token", null);
            return string.IsNullOrEmpty(code) || string.IsNullOrEmpty(pid) || string.IsNullOrEmpty(tok)
                ? (null, null, null) : (code, pid, tok);
        }
    }

    public static bool HasRoom => Room.Code != null;

    public static void SaveRoom(string code, string playerId, string token)
    {
        Preferences.Default.Set("room.code", code);
        Preferences.Default.Set("room.player", playerId);
        Preferences.Default.Set("room.token", token);
    }

    public static void ClearRoom()
    {
        Preferences.Default.Remove("room.code");
        Preferences.Default.Remove("room.player");
        Preferences.Default.Remove("room.token");
    }
}
