using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Base for the 13 game screens. Layout = shared header + body.
/// The body is rebuilt (with a quick crossfade) whenever <see cref="BodyKey"/> changes
/// (normally the phase); every state update afterwards calls <see cref="Refresh"/> so
/// live data updates in place without losing input or running animations.
/// </summary>
public abstract class GameViewBase<T> : ContentView, IStateView, IRulesSheet where T : GameViewDto
{
    protected readonly GameClient Client;
    readonly GameHeader _header = new();
    readonly ContentView _body = new();
    string? _bodyKey;

    /// <summary>Full-screen overlay for flashes (explosions, bangs).</summary>
    protected readonly BoxView FlashLayer = new()
    {
        Color = Colors.White,
        IsVisible = false,
        InputTransparent = true,
        Opacity = 0,
    };

    protected RoomStateDto State { get; private set; } = null!;
    protected T Cur { get; private set; } = null!;
    protected T? Prev { get; private set; }

    protected GameViewBase(GameClient client)
    {
        Client = client;
        var grid = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)],
        };
        grid.Add(_header, 0, 0);
        grid.Add(_body, 0, 1);
        grid.Add(FlashLayer, 0, 0);
        Grid.SetRowSpan(FlashLayer, 2);
        grid.Add(_rulesLayer, 0, 0);
        Grid.SetRowSpan(_rulesLayer, 2);
        _header.RulesRequested += ShowRules;
        Content = grid;
    }

    // ---------- in-game rules sheet ----------
    readonly Grid _rulesLayer = new() { IsVisible = false };

    /// <summary>True while the rules sheet is open (the room page closes it on Android back).</summary>
    public bool RulesOpen => _rulesLayer.IsVisible;

    /// <summary>Slides the briefing's rules up over the game. The game keeps running underneath.</summary>
    void ShowRules()
    {
        if (State == null || _rulesLayer.IsVisible) return;
        var kind = GameInfo.KindOf(Cur);
        var rules = State.Series?.Rules ?? [];

        var list = new VerticalStackLayout { Spacing = 0 };
        for (var i = 0; i < rules.Count; i++)
        {
            list.Add(Views.Stages.IntroView.Article(i, rules[i], animate: false));
            if (i < rules.Count - 1) list.Add(Ui.Rule());
        }
        if (rules.Count == 0) list.Add(Ui.Text("Kurallar şu an yüklenemedi.", Theme.FontBody, Theme.TextMuted));

        var head = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        head.Add(Ui.CaseLabel("Brifing · madde madde", Theme.Ink), 0);
        head.Add(Ui.CaseLabel("Süre işliyor", Theme.Signal, TextAlignment.End), 1);
        var close = Ui.Button("Anladım, oyuna dön", HideRules, Theme.Ink, Theme.OnInk, 56, 20);
        var sheet = Ui.Card(Ui.Stack(10,
            head,
            Ui.Head(GameInfo.Title(kind), 40, Theme.Ink, TextAlignment.Start),
            Ui.Rule(Theme.Ink, 1.5),
            new ScrollView { Content = list, MaximumHeightRequest = 440 },
            close), padding: 18);
        sheet.VerticalOptions = LayoutOptions.End;
        sheet.Margin = new Thickness(10, 0, 10, 10);

        var backdrop = new BoxView { Color = Theme.Redact, Opacity = 0 };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => HideRules();
        backdrop.GestureRecognizers.Add(tap);

        _rulesLayer.Children.Clear();
        _rulesLayer.Add(backdrop);
        _rulesLayer.Add(sheet);
        _rulesLayer.IsVisible = true;
        Sfx.Play(SfxKind.Open);
        _ = backdrop.FadeToAsync(0.55, 160);
        _ = Anim.SlideIn(sheet, 0, 80);
    }

    /// <summary>Closes the rules sheet (no-op when it is closed).</summary>
    public void HideRules()
    {
        if (!_rulesLayer.IsVisible) return;
        _rulesLayer.IsVisible = false;
        _rulesLayer.Children.Clear();
    }

    // ---------- helpers for subclasses ----------
    protected string Me => State.YouId;
    protected IReadOnlyList<PlayerDto> Players => State.Players;
    protected IEnumerable<PlayerDto> Others => State.Players.Where(p => p.Id != State.YouId);
    protected PlayerDto? P(string? id) => id == null ? null : State.Players.FirstOrDefault(p => p.Id == id);
    protected string NameOf(string? id) => P(id)?.Name ?? "?";
    protected DateTimeOffset Now => Client.ServerNow;

    protected abstract string PhaseLabel(T v);
    protected virtual string BodyKey(T v) => v.Phase;
    protected abstract View BuildBody(T v);
    protected virtual void Refresh(T v) { }
    protected virtual void OnTick(DateTimeOffset now) { }
    public virtual void OnGameEvent(GameEventDto e) { }

    public void Update(RoomStateDto state)
    {
        if (state.Game is not T v) return;
        State = state;
        Prev = Cur;
        Cur = v;

        var kind = GameInfo.KindOf(v);
        _header.Set(GameInfo.Title(kind), PhaseLabel(v), state.Series);
        _header.SetDeadline(v.PhaseEndsAt, Now, v.PhaseSeconds);

        var key = BodyKey(v);
        if (key != _bodyKey)
        {
            var first = _bodyKey == null;
            _bodyKey = key;
            DropFocus();
            var body = BuildBody(v);
            if (first) _body.Content = body;
            else _ = Anim.Crossfade(_body, body);
            ScrollToTop(body);
        }
        Refresh(v);
#if DEMO
        // Dev aid for screenshots: TRUST_DEMO_RULES=1 opens the rules sheet on every game screen.
        if (Environment.GetEnvironmentVariable("TRUST_DEMO_RULES") == "1" && !_rulesLayer.IsVisible)
            Dispatcher.Dispatch(ShowRules);
#endif
    }

    /// <summary>
    /// Android: a focused field (e.g. the alias entry) that disappears with the old body hands focus to the first
    /// focusable view of the new one, and the scroll view jumps to it — the next screen opened scrolled down with
    /// its top cut off. Drop the focus (and the keyboard) before swapping bodies.
    /// </summary>
    static void DropFocus()
    {
#if ANDROID
        var activity = Platform.CurrentActivity;
        var focused = activity?.CurrentFocus;
        if (activity == null || focused == null) return;
        var imm = (Android.Views.InputMethods.InputMethodManager?)activity.GetSystemService(Android.Content.Context.InputMethodService);
        imm?.HideSoftInputFromWindow(focused.WindowToken, Android.Views.InputMethods.HideSoftInputFlags.None);
        focused.ClearFocus();
#endif
    }

    /// <summary>A new body always starts at its top (see <see cref="DropFocus"/>).</summary>
    void ScrollToTop(View body)
    {
#if ANDROID
        var scroll = body as ScrollView ?? (body as Layout)?.Children.OfType<ScrollView>().FirstOrDefault();
        if (scroll == null) return;
        // once right away and once after the crossfade, when Android's focus jump has had its chance
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(60), () => _ = scroll.ScrollToAsync(0, 0, false));
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(450), () => _ = scroll.ScrollToAsync(0, 0, false));
#endif
    }

    public void Tick(DateTimeOffset now)
    {
        if (Cur == null) return;
        _header.Tick(now);
        OnTick(now);
    }

    /// <summary>Standard scrollable body with page padding.</summary>
    protected static ScrollView Page(params View[] children) => Ui.Scroll(Ui.Body(children));

    /// <summary>
    /// Scrollable page with the main action pinned in a tray at the bottom (see <see cref="Ui.ActionBar"/>).
    /// Use when the player must act within a timer: on short phones the action never ends up below the fold.
    /// </summary>
    protected static View PageWithAction(View action, params View[] children) => WithAction(Page(children), action);

    /// <summary>Pins <paramref name="action"/> under an already-built scrolling view.</summary>
    protected static View WithAction(View scrolling, View action)
    {
        var g = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        g.Add(scrolling, 0, 0);
        g.Add(Ui.ActionBar(action), 0, 1);
        return g;
    }

    /// <summary>"x/y" helper for progress lines.</summary>
    protected Label Progress(string text) => Ui.Muted(text, Theme.FontBody);
}
