using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Hosting;

/// <summary>
/// QR joining. The lobby shows a QR code for <c>{base}/j/{CODE}</c>; a phone's camera opens that page, and its
/// "Uygulamada aç" button launches the app through <c>casecon://join?code=…&amp;server=…</c> with the room code and
/// this server's address filled in (no typing an IP).
///
/// <c>{base}</c> is the address other phones can reach: <c>Trust:PublicUrl</c> when set, else the public address
/// Render gives the service (<c>RENDER_EXTERNAL_URL</c>), otherwise the address the request came in on, or — when that is localhost (the host's own PC) — the PC's LAN IP.
/// </summary>
public static partial class JoinLinks
{
    public const string AppScheme = "casecon";
    public const string AndroidPackage = "com.casecon.app";

    [GeneratedRegex("^[A-Z0-9]{4}$")]
    private static partial Regex CodePattern();

    public static void MapJoinLinks(this WebApplication app)
    {
        app.MapGet(HubRoutes.JoinBase, (HttpRequest req, IConfiguration cfg) =>
            Results.Ok(new JoinBaseDto(BaseUrl(req, cfg))));

        app.MapGet("/j/{code}", (string code, HttpRequest req, IConfiguration cfg) =>
        {
            code = code.Trim().ToUpperInvariant();
            if (!CodePattern().IsMatch(code)) return Results.NotFound();
            return Results.Content(Page(code, BaseUrl(req, cfg)), "text/html; charset=utf-8");
        });
    }

    /// <summary>The base URL other devices should use to reach this server.</summary>
    public static string BaseUrl(HttpRequest req, IConfiguration cfg)
    {
        var configured = cfg["Trust:PublicUrl"];
        if (string.IsNullOrWhiteSpace(configured)) configured = cfg["RENDER_EXTERNAL_URL"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim().TrimEnd('/');

        var host = req.Host.Host;
        var port = req.Host.Port ?? req.HttpContext.Connection.LocalPort;
        if (!IsLocalOnly(host)) return $"{req.Scheme}://{req.Host}";

        var lan = LanIPv4();
        return lan == null ? $"{req.Scheme}://{req.Host}" : $"{req.Scheme}://{lan}:{port}";
    }

    /// <summary>Hosts that mean nothing to another phone (this PC, or the Android emulator's alias for it).</summary>
    static bool IsLocalOnly(string host) =>
        host is "localhost" or "10.0.2.2" or "0.0.0.0" ||
        (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));

    /// <summary>Best guess at the PC's Wi-Fi/Ethernet IPv4: an up, physical interface with a default gateway.</summary>
    static string? LanIPv4()
    {
        string[] virtualHints = ["vEthernet", "VirtualBox", "VMware", "Hyper-V", "Docker", "WSL", "Loopback", "Bluetooth", "TAP", "VPN"];
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                            && !virtualHints.Any(h => n.Name.Contains(h, StringComparison.OrdinalIgnoreCase)
                                                      || n.Description.Contains(h, StringComparison.OrdinalIgnoreCase)))
                .Select(n => n.GetIPProperties())
                .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                                                       && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(p => p.UnicastAddresses)
                .Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a.ToString())
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The deep link the app understands.</summary>
    public static string AppLink(string code, string server) =>
        $"{AppScheme}://join?code={code}&server={Uri.EscapeDataString(server)}";

    /// <summary>Chrome-on-Android intent URL (opens the app if installed).</summary>
    public static string IntentLink(string code, string server) =>
        $"intent://join?code={code}&server={Uri.EscapeDataString(server)}#Intent;scheme={AppScheme};package={AndroidPackage};end";

    /// <summary>Small paper-styled landing page (Turkish), matching the app's case-file look.</summary>
    static string Page(string code, string server)
    {
        var app = WebUtility.HtmlEncode(AppLink(code, server));
        var intent = WebUtility.HtmlEncode(IntentLink(code, server));
        var serverText = WebUtility.HtmlEncode(server);
        return $$"""
<!doctype html>
<html lang="tr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>CASE:CON · Dosya {{code}}</title>
<style>
  :root { --bg:#F2EDE4; --paper:#FBF8F2; --ink:#1C1B19; --muted:#6A6357; --stroke:#CFC5B2; }
  * { box-sizing: border-box; }
  body { margin:0; background:var(--bg); color:var(--ink); font-family: "Courier New", Courier, monospace; }
  main { max-width: 420px; margin: 0 auto; padding: 28px 18px 40px; }
  .label { font-size: 12px; letter-spacing: 2px; font-weight: 700; color: var(--muted); text-transform: uppercase; }
  .sheet { background: var(--paper); border: 2px solid var(--ink); padding: 18px; transform: rotate(-1deg);
           box-shadow: 2px 5px 12px rgba(0,0,0,.15); margin: 14px 0 26px; }
  .title { font-family: Impact, "Arial Narrow", sans-serif; font-size: 64px; letter-spacing: 2px; margin: 8px 0 0; }
  .code { font-family: Impact, "Arial Narrow", sans-serif; font-size: 88px; letter-spacing: 6px; line-height: 1; margin: 6px 0 4px; }
  hr { border: 0; border-top: 1.5px solid var(--ink); margin: 10px 0; }
  a.btn { display: block; text-align: center; background: var(--ink); color: var(--bg); text-decoration: none;
          font-family: Impact, "Arial Narrow", sans-serif; font-size: 26px; letter-spacing: 2px; padding: 18px 10px; }
  p { font-size: 15px; line-height: 1.45; }
  .small { font-size: 13px; color: var(--muted); word-break: break-all; }
</style>
</head>
<body>
<main>
  <div class="label">Dava dosyası · davet</div>
  <div class="sheet">
    <div class="label">Dosya no (oda kodu)</div>
    <div class="code">{{code}}</div>
    <hr>
    <p>Masadaki sorguya çağrıldın. Uygulamayı aç; oda kodu ve sunucu hazır gelir.</p>
  </div>
  <a class="btn" id="open" href="{{app}}">UYGULAMADA AÇ</a>
  <p>Uygulama açılmazsa: CASE:CON'u aç, <b>Sorguya gir</b>'e dokun ve kodu yaz: <b>{{code}}</b>.</p>
  <p class="small">Sunucu ayarı: {{serverText}}</p>
</main>
<script>
  if (/Android/i.test(navigator.userAgent)) document.getElementById('open').href = "{{intent}}".replace(/&amp;/g, '&');
</script>
</body>
</html>
""";
    }
}
