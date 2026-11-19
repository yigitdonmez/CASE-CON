namespace ProjectTrust.App.Services;

/// <summary>
/// Incoming "casecon://join?code=ABCD&amp;server=http…" links (from scanning the lobby QR code — the landing page's
/// "Uygulamada aç" button). The platform layer calls <see cref="Receive"/>; the home page consumes it.
/// </summary>
public static class JoinLink
{
    public sealed record Invite(string Code, string? Server);

    /// <summary>The latest invite that nobody has used yet.</summary>
    public static Invite? Pending { get; private set; }

    /// <summary>Raised on the UI thread when a new invite arrives.</summary>
    public static event Action? Arrived;

    public static void Receive(string? uri)
    {
        var invite = Parse(uri);
        if (invite == null) return;
        Pending = invite;
        MainThread.BeginInvokeOnMainThread(() => Arrived?.Invoke());
    }

    /// <summary>Takes the pending invite (so it is used once).</summary>
    public static Invite? Take()
    {
        var p = Pending;
        Pending = null;
        return p;
    }

    public static Invite? Parse(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var u)) return null;
        if (!u.Scheme.Equals("casecon", StringComparison.OrdinalIgnoreCase) || !u.Host.Equals("join", StringComparison.OrdinalIgnoreCase))
            return null;

        string? code = null, server = null;
        foreach (var part in u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            var value = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
            if (kv[0] == "code") code = value;
            else if (kv[0] == "server") server = value;
        }

        code = new string((code ?? "").ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).Take(4).ToArray());
        if (code.Length != 4) return null;
        if (server != null && !(Uri.TryCreate(server, UriKind.Absolute, out var s) && (s.Scheme == "http" || s.Scheme == "https")))
            server = null;
        return new Invite(code, server?.TrimEnd('/'));
    }
}
