#if DEMO
using ProjectTrust.App.Demo;
#endif
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.App.Views.Games;
using ProjectTrust.App.Views.Stages;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Pages;

/// <summary>
/// The single in-room page. Its content is a pure function of the latest RoomStateDto:
/// it picks a screen by Stage / game view type and forwards state, events and clock ticks.
/// </summary>
public sealed class RoomPage : ContentPage
{
    readonly GameClient _client;
#if DEMO
    readonly DemoController? _demo;
#endif
    readonly ContentView _host = new();
    readonly Border _banner;
    readonly Label _bannerText;
    IStateView? _current;
    string? _currentKey;
    IDispatcherTimer? _timer;
    bool _closing;
    readonly Grid _layout;

#if DEMO
    public RoomPage(GameClient client, DemoController demo) : this(client)
    {
        _demo = demo;
        _layout.Add(demo.BuildBar(), 0, 2);
    }
#endif

    public RoomPage(GameClient client)
    {
        _client = client;

        // Teleprinter strip: ink paper, typed message, a red "signal lost" mark on the left.
        _bannerText = Ui.Type("Bağlantı koptu, yeniden bağlanılıyor…", Theme.FontLabel + 1, Theme.OnInk, true);
        _bannerText.VerticalTextAlignment = TextAlignment.Center;
        var lost = new BoxView { Color = Theme.Signal, WidthRequest = 10, HeightRequest = 10, VerticalOptions = LayoutOptions.Center };
        Anim.StartBreathing(lost, 0.35, 900);
        var bannerRow = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 12 };
        bannerRow.Add(lost, 0);
        bannerRow.Add(_bannerText, 1);
        _banner = new Border
        {
            Content = bannerRow,
            BackgroundColor = Theme.Ink,
            Padding = new Thickness(Theme.Pad, 10),
            StrokeThickness = 0,
            IsVisible = false,
        };

        var grid = _layout = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
        };
        grid.Add(_banner, 0, 0);
        grid.Add(_host, 0, 1);

        _host.Content = Ui.Stack(12, new ActivityIndicator { IsRunning = true }, Ui.Muted("Odaya bağlanılıyor…", Theme.FontBody));
        ((View)_host.Content).VerticalOptions = LayoutOptions.Center;

        // Paper fills the whole screen; the UI itself is scaled to the device and kept out of the system bars.
        Content = new Grid
        {
            Children = { Ui.PaperBackground(), new ScaleLayout(grid) { SafeAreaEdges = SafeAreaEdges.All } },
        };

        _client.StateChanged += OnState;
        _client.GameEvent += OnEvent;
        _client.Kicked += OnKicked;
        _client.RoomLost += OnRoomLost;
        _client.StatusChanged += OnStatus;

        if (_client.State != null) OnState(_client.State);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        try { DeviceDisplay.Current.KeepScreenOn = true; } catch { }
        _timer ??= Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
        if (Window != null)
        {
            Window.Resumed -= OnResumed;
            Window.Resumed += OnResumed;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _timer?.Stop();
        try { DeviceDisplay.Current.KeepScreenOn = false; } catch { }
    }

    void OnTick(object? sender, EventArgs e) => _current?.Tick(_client.ServerNow);

    async void OnResumed(object? sender, EventArgs e)
    {
        if (_closing || _client.IsDemo) return;
        var err = await _client.ResumeAsync();
        if (err != null) OnStatus(_client.Status);
    }

    void OnStatus(ConnectionStatus s)
    {
        if (_client.IsDemo) { _banner.IsVisible = false; return; }
        _banner.IsVisible = s != ConnectionStatus.Connected;
        _bannerText.Text = s switch
        {
            ConnectionStatus.Reconnecting or ConnectionStatus.Connecting => "Bağlantı koptu, yeniden bağlanılıyor…",
            ConnectionStatus.Disconnected => "Bağlantı yok. Uygulamaya geri dönünce tekrar denenecek.",
            _ => "",
        };
    }

    // ------------------------------------------------------------------ state routing

    static string KeyFor(RoomStateDto s) => s.Stage switch
    {
        RoomStage.Lobby => "lobby",
        RoomStage.Intro => $"intro:{s.Series?.GameNumber}:{s.Intro?.Game}",
        RoomStage.Playing => $"game:{s.Series?.GameNumber}:{s.Game?.GetType().Name}",
        RoomStage.RoundResults => $"results:{s.Series?.GameNumber}:{s.Results?.Game}",
        RoomStage.SeriesEnd => "end",
        _ => "?",
    };

    IStateView? Create(RoomStateDto s) => s.Stage switch
    {
        RoomStage.Lobby => new LobbyView(_client, this),
        RoomStage.Intro when s.Intro != null => new IntroView(_client),
        RoomStage.Playing when s.Game != null => GameViews.Create(s.Game, _client),
        RoomStage.Playing => new LateJoinView(),   // joined mid-game: plays from the next one
        RoomStage.RoundResults when s.Results != null => new ScoreboardView(_client),
        RoomStage.SeriesEnd when s.Results != null => new SeriesEndView(_client),
        _ => null,
    };

    void OnState(RoomStateDto s)
    {
        if (_closing) return;
        var key = KeyFor(s);
        if (key != _currentKey || _current == null)
        {
            var view = Create(s);
            if (view == null) return;
            _currentKey = key;
            _current = view;
            view.Update(s);
            _ = Anim.Crossfade(_host, (View)view);
        }
        else
        {
            _current.Update(s);
        }
    }

    void OnEvent(GameEventDto e)
    {
        if (!_closing) _current?.OnGameEvent(e);
    }

    // ------------------------------------------------------------------ leaving

    void Detach()
    {
        _closing = true;
        _timer?.Stop();
        _client.StateChanged -= OnState;
        _client.GameEvent -= OnEvent;
        _client.Kicked -= OnKicked;
        _client.RoomLost -= OnRoomLost;
        _client.StatusChanged -= OnStatus;
        if (Window != null) Window.Resumed -= OnResumed;
#if DEMO
        _demo?.Stop();
#endif
    }

    void OnKicked()
    {
        Detach();
        App.SetRoot(new HomePage(_client, "Host seni odadan çıkardı."));
    }

    void OnRoomLost(string message)
    {
        Detach();
        App.SetRoot(new HomePage(_client, message));
    }

    public async Task LeaveAsync()
    {
        Detach();
        await _client.LeaveAsync();
        App.SetRoot(new HomePage(_client));
    }

    public async Task ConfirmLeaveAsync()
    {
        var ok = await DisplayAlertAsync("Odadan ayrıl", "Odadan ayrılmak istediğine emin misin?", "Ayrıl", "Vazgeç");
        if (ok) await LeaveAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_current is IRulesSheet { RulesOpen: true } sheet) { sheet.HideRules(); return true; }
        _ = ConfirmLeaveAsync();
        return true;
    }
}
