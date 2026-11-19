using ProjectTrust.App.Pages;
using ProjectTrust.App.Services;

namespace ProjectTrust.App;

public partial class App : Application
{
    readonly GameClient _client;

    public App(GameClient client)
    {
        _client = client;
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
        _ = ProjectTrust.App.Effects.Sfx.WarmUpAsync(); // background: preload sound effects
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new HomePage(_client)) { Title = "CASE:CON" };
#if WINDOWS
        // Phone-like window for desktop testing.
        window.Width = 430;
        window.Height = 900;
#if DEBUG
        // Dev aid: TRUST_WIN_SIZE=360x640 opens the window at a given phone size (screen-size checks).
        var size = Environment.GetEnvironmentVariable("TRUST_WIN_SIZE")?.Split('x');
        if (size is [var sw, var sh] && double.TryParse(sw, out var ww) && double.TryParse(sh, out var wh))
        {
            window.Width = ww;
            window.Height = wh;
        }
#endif
        window.Created += (_, _) => window.Dispatcher.Dispatch(() => FitToScreen(window));
#endif
#if DEBUG
        // Dev aid: TRUST_DEMO=1 opens the demo directly, TRUST_DEMO=auto also cycles all scenes.
        var demoEnv = Environment.GetEnvironmentVariable("TRUST_DEMO");
        if (!string.IsNullOrEmpty(demoEnv))
        {
            var demo = new Demo.DemoController(_client);
            window.Page = new RoomPage(_client, demo);
            demo.Start();
            if (demoEnv == "auto") demo.AutoPlay(3500);
        }
        if (Environment.GetEnvironmentVariable("TRUST_SHOT_HOME") == "1")
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(3), () => _ = Demo.DemoController.CaptureAsync("home"));
#endif
        return window;
    }

#if WINDOWS
    /// <summary>
    /// Keeps the whole window inside the screen's work area (above the taskbar). A 900-tall window on a 1080p
    /// laptop at 125% scaling is taller than the screen, and the action bar pinned at the bottom of the game
    /// screens (send guess, confirm deposit…) ended up out of reach.
    /// </summary>
    static void FitToScreen(Window window)
    {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
        var app = native.AppWindow;
        var work = Microsoft.UI.Windowing.DisplayArea
            .GetFromWindowId(app.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        var (pos, size) = (app.Position, app.Size);
        var h = Math.Min(size.Height, work.Height);
        var y = Math.Clamp(pos.Y, work.Y, work.Y + work.Height - h);
        var x = Math.Clamp(pos.X, work.X, Math.Max(work.X, work.X + work.Width - size.Width));
        if (h != size.Height || y != pos.Y || x != pos.X)
            app.MoveAndResize(new Windows.Graphics.RectInt32(x, y, size.Width, h));
    }
#endif

    /// <summary>Swaps the root page of the (single) window.</summary>
    public static void SetRoot(Page page)
    {
        var window = Current?.Windows.FirstOrDefault();
        if (window != null) window.Page = page;
    }
}
