using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Pages;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Stages;

/// <summary>
/// "Sorgu odası": the room code is the case file number, the players are suspects' polaroids
/// pinned loosely on the page. The host (kurucu) tunes the series and starts the interrogation.
/// </summary>
public sealed class LobbyView : ContentView, IStateView
{
    readonly GameClient _client;
    readonly RoomPage _page;
    readonly Label _case, _code, _copied, _count, _waiting, _totalGames;
    readonly Grid _players = new()
    {
        ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)],
        RowSpacing = 4,
    };
    readonly View _hostSheet, _guestSheet;
    readonly NumberStepper _middle;
    readonly Label _guestSummary;
    readonly Dictionary<GameTempo, (Border Cell, Label Text)> _tempoCells = new();
    readonly Dictionary<bool, (Border Cell, Label Text)> _lockCells = new();
    readonly Dictionary<GameKind, (Border Tag, Label Text)> _poolTags = new();
    readonly Button _start, _addBot;
    readonly HashSet<string> _knownIds = new();
    string _sig = "";
    RoomStateDto? _s;

    // ---- QR joining ----
    readonly Image _qrImage = new() { WidthRequest = 104, HeightRequest = 104, Aspect = Aspect.AspectFit };
    readonly Border _qrTile;
    readonly Grid _qrOverlay = new() { IsVisible = false };
    string? _joinUrl, _joinFor;

    public LobbyView(GameClient client, RoomPage page)
    {
        _client = client;
        _page = page;

        // ---- case file number (room code) ----
        _case = Ui.CaseLabel("Sorgu odası");
        _code = Ui.Head("", 104, Theme.Ink, TextAlignment.Start);
        _code.CharacterSpacing = 1;
        _code.Margin = new Thickness(0, 22, 0, 0);
        _code.LineBreakMode = LineBreakMode.NoWrap;
        _copied = Ui.CaseLabel("☞ dokun: kopyala", Theme.TextMuted);
        var share = Ui.CaseLabel("paylaş ▸", Theme.Ink);
        Ui.Tappable(share, () => _ = ShareAsync());
        var hints = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        hints.Add(_copied, 0);
        hints.Add(share, 1);

        var openStamp = Ui.StampMark("Açık", Theme.Blue, 22, 8);
        openStamp.HorizontalOptions = LayoutOptions.End;
        openStamp.VerticalOptions = LayoutOptions.Start;
        openStamp.Margin = new Thickness(0, 40, 8, 0);
        var codeStack = Ui.Stack(0, Ui.CaseLabel("Dosya no", Theme.Ink), _code);
        Ui.Tappable(codeStack, () => _ = CopyAsync());

        // QR "photo" clipped to the file: scan with the phone camera to join without typing anything.
        var qrCaption = Ui.Fixed(Ui.CaseLabel("Kamerayla okut", Theme.Ink, TextAlignment.Center), Theme.FontLabel - 2);
        qrCaption.CharacterSpacing = 1;
        _qrTile = new Border
        {
            Content = Ui.Stack(2, _qrImage, qrCaption),
            BackgroundColor = Theme.Paper,
            Stroke = Theme.Ink,
            StrokeThickness = 1.2,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 2 },
            Padding = new Thickness(5, 5, 5, 6),
            Rotation = 2,
            VerticalOptions = LayoutOptions.End,
            IsVisible = false,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.14f, Radius = 6, Offset = new Point(1, 3) },
        };
        Ui.Tappable(_qrTile, ShowBigQr);

        var codeArea = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
        // ink smear on the file's left edge, behind the code (the screen clips the rest)
        codeArea.Add(Ui.Stain("stain_b.png", 104, LayoutOptions.Start, LayoutOptions.End, new Thickness(-80, 0, 0, 6), -64), 0);
        codeArea.Add(codeStack, 0);
        codeArea.Add(_qrTile, 1);
        // "AÇIK" stamp sits just above the QR print: never over the code (KRAL) or the QR's finder corners.
        openStamp.HorizontalOptions = LayoutOptions.Center;
        openStamp.VerticalOptions = LayoutOptions.Start;
        openStamp.Margin = new Thickness(0, -6, 0, 0);
        _qrTile.Margin = new Thickness(0, 30, 0, 0);
        codeArea.Add(openStamp, 1);
        _ = Anim.StampIn(openStamp, 3, sound: false);

        // ---- suspects ----
        _count = Ui.CaseLabel("", Theme.TextMuted, TextAlignment.End);
        _count.VerticalOptions = LayoutOptions.End;
        var suspectsHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        suspectsHead.Add(Ui.Head("Şüpheliler", 34, Theme.Ink, TextAlignment.Start), 0);
        suspectsHead.Add(_count, 1);

        // ---- host settings (a small form on the page) ----
        _middle = new NumberStepper(SeriesLimits.MinMiddleGames, SeriesLimits.MaxMiddleGames, SeriesLimits.DefaultMiddleGames, 52);
        _middle.ValueChanged += v => Change(s => s with { MiddleGameCount = v });
        _totalGames = Ui.Type("", Theme.FontLabel + 1, Theme.TextMuted);
        _addBot = Ui.Ghost("+ Bot ekle (test)", () => _ = _client.AddBot(), 40, Theme.FontCaption);
        _addBot.HorizontalOptions = LayoutOptions.Start;

        var tempo = Segments(_tempoCells,
            [(GameTempo.Fast, "Hızlı"), (GameTempo.Normal, "Normal"), (GameTempo.Relaxed, "Rahat")],
            t => Change(s => s with { Tempo = t }));
        var lockRow = Segments(_lockCells,
            [(false, "Kilitli"), (true, "Geç katılım")],
            open => Change(s => s with { LateJoin = open }));

        // a splash on the sheet's top-right corner (the card clips the rest)
        var hostPaper = new Grid();
        hostPaper.Add(Ui.Stain("stain_c.png", 76, LayoutOptions.End, LayoutOptions.Start, new Thickness(0, -40, -44, 0), 25));
        hostPaper.Add(Ui.Stack(10,
            Ui.CaseLabel("Kurucu · dava ayarı", Theme.Ink),
            Ui.Text("Ara sorgu sayısı", Theme.FontBody + 1, Theme.Ink, true),
            _middle, _totalGames,
            Ui.Rule(),
            SettingHead("Oyun havuzu", "Dokun: çıkar / geri koy. Takma Ad ve final her zaman var."),
            PoolTags(),
            Ui.Rule(),
            SettingHead("Tempo", "Konuşma ve karar süreleri: hızlı ¾, rahat 1,5 kat."),
            tempo,
            Ui.Rule(),
            SettingHead("Sorgu başlayınca oda", "Geç katılımda yeni gelen, sıradaki sorgudan sonuncunun puanıyla girer."),
            lockRow,
            _addBot));
        _hostSheet = Ui.Card(hostPaper, padding: 16);

        // everyone else sees what the host picked
        _guestSummary = Ui.Type("", Theme.FontCaption, Theme.Ink);
        _guestSheet = Ui.Card(Ui.Stack(8, Ui.CaseLabel("Dava ayarı", Theme.Ink), Ui.Rule(Theme.Ink), _guestSummary), padding: 14);
        _guestSheet.Rotation = 0.5;
        _hostSheet.Rotation = -0.6;

        _waiting = Ui.Type("Kurucu sorguyu başlatınca başlıyoruz…", Theme.FontCaption, Theme.TextMuted);

        _start = Ui.Button("Sorguyu başlat", () => _ = _client.StartSeries(), Theme.Accent, Theme.OnAccent, 68, 24);
        var leave = Ui.Ghost("Odadan çık", () => _ = _page.ConfirmLeaveAsync(), 44, Theme.FontCaption);

        var body = Ui.Body(
            _case,
            codeArea,
            hints,
            Ui.Rule(Theme.Ink, 1.5),
            suspectsHead,
            _players,
            _waiting,
            _guestSheet,
            _hostSheet);
        body.Padding = new Thickness(Theme.Pad + 4, 18, Theme.Pad + 4, 28);
        var scroll = Ui.Scroll(body);
#if DEBUG
        // Dev aid for screenshots: TRUST_DEMO_SCROLL=1 scrolls down to the settings sheet.
        if (Environment.GetEnvironmentVariable("TRUST_DEMO_SCROLL") == "1")
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(1.2), () => _ = scroll.ScrollToAsync(0, 100000, false));
#endif
        var bottom = Ui.ActionBar(_start, leave);

        var grid = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(scroll, 0, 0);
        grid.Add(bottom, 0, 1);
        grid.Add(_qrOverlay, 0, 0);
        Grid.SetRowSpan(_qrOverlay, 2);
        Content = grid;
    }

    public void Update(RoomStateDto s)
    {
        _s = s;
        CaseNo.Seed = s.Code;
        var isHost = s.HostId == s.YouId;
        _case.Text = Ui.Upper($"Sorgu odası  ·  dava {CaseNo.Case}");
        _code.Text = s.Code;
        if (_joinFor != s.Code) _ = LoadJoinUrlAsync(s.Code);
        _count.Text = $"{s.Players.Count}/{s.MaxPlayers} KİŞİ";
        _hostSheet.IsVisible = isHost;
        _guestSheet.IsVisible = !isHost;
        _start.IsVisible = isHost;
        _waiting.IsVisible = !isHost;
        ShowSettings(s.Settings);
        Ui.SetEnabled(_start, s.Players.Count >= s.MinPlayers);
        _start.Text = Ui.Upper(s.Players.Count >= s.MinPlayers ? "Sorguyu başlat" : $"En az {s.MinPlayers} şüpheli gerekli");
        Ui.SetEnabled(_addBot, s.Players.Count < s.MaxPlayers);
        RenderPlayers(s, isHost);
    }

    // ---------------- settings ----------------

    /// <summary>Sends the current settings with one change (the server sanitizes and echoes them back).</summary>
    void Change(Func<RoomSettingsDto, RoomSettingsDto> change)
    {
        if (_s == null) return;
        Anim.Tick();
        _ = _client.UpdateSettings(change(_s.Settings));
    }

    static View SettingHead(string title, string note) => Ui.Stack(2,
        Ui.Text(title, Theme.FontBody + 1, Theme.Ink, true),
        Ui.Type(note, Theme.FontLabel, Theme.TextMuted));

    /// <summary>Typed form boxes in a row; the picked one is inked in.</summary>
    static Grid Segments<T>(Dictionary<T, (Border, Label)> cells, (T Key, string Text)[] options, Action<T> pick) where T : notnull
    {
        var row = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < options.Length; i++)
        {
            var (key, text) = options[i];
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var label = Ui.Fixed(Ui.Type(Ui.Upper(text), Theme.FontLabel + 1, Theme.Ink, true, TextAlignment.Center), Theme.FontLabel + 1);
            label.VerticalOptions = LayoutOptions.Center;
            var cell = new Border
            {
                Content = label,
                BackgroundColor = Theme.Paper,
                Stroke = Theme.Ink,
                StrokeThickness = 1.5,
                StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
                HeightRequest = 42,
                Padding = new Thickness(4, 0),
            };
            Ui.Tappable(cell, () => pick(key));
            cells[key] = (cell, label);
            row.Add(cell, i);
        }
        return row;
    }

    static void Mark<T>(Dictionary<T, (Border Cell, Label Text)> cells, T selected) where T : notnull
    {
        foreach (var (key, (cell, text)) in cells)
        {
            var on = EqualityComparer<T>.Default.Equals(key, selected);
            cell.BackgroundColor = on ? Theme.Ink : Theme.Paper;
            text.TextColor = on ? Theme.OnInk : Theme.Ink;
        }
    }

    /// <summary>Every middle game as a typed tag; a game taken out of the pool is struck through.</summary>
    View PoolTags()
    {
        var flex = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var kind in GameLists.Middle)
        {
            var k = kind;
            var text = Ui.Type(GameInfo.Title(k), Theme.FontCaption, Theme.Ink, true);
            var tag = new Border
            {
                Content = text,
                BackgroundColor = Theme.Paper,
                Stroke = Theme.Ink,
                StrokeThickness = 1.2,
                StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
                Padding = new Thickness(9, 6),
                Margin = new Thickness(0, 0, 8, 8),
            };
            Ui.Tappable(tag, () => TogglePool(k));
            _poolTags[k] = (tag, text);
            flex.Children.Add(tag);
        }
        return flex;
    }

    void TogglePool(GameKind kind)
    {
        if (_s == null) return;
        var off = _s.Settings.DisabledGames.ToList();
        if (!off.Remove(kind))
        {
            if (off.Count + 1 >= GameLists.Middle.Count) { _ = Anim.ShakeOnce(_poolTags[kind].Tag, 6, 3); return; } // keep one
            off.Add(kind);
        }
        Change(s => s with { DisabledGames = off });
    }

    static string TempoName(GameTempo t) => t switch
    {
        GameTempo.Fast => "hızlı",
        GameTempo.Relaxed => "rahat",
        _ => "normal",
    };

    void ShowSettings(RoomSettingsDto st)
    {
        var enabled = st.EnabledMiddleGames;
        _middle.SetRange(SeriesLimits.MinMiddleGames, Math.Max(SeriesLimits.MinMiddleGames, enabled.Count));
        _middle.SetValue(st.MiddleGameCount);
        _totalGames.Text = $"Toplam {st.MiddleGameCount + 2} sorgu: Takma Ad + {st.MiddleGameCount} ara sorgu + final";
        foreach (var (kind, (tag, text)) in _poolTags)
        {
            var on = enabled.Contains(kind);
            tag.Opacity = on ? 1 : 0.5;
            tag.Stroke = on ? Theme.Ink : Theme.Stroke;
            text.TextDecorations = on ? TextDecorations.None : TextDecorations.Strikethrough;
            text.TextColor = on ? Theme.Ink : Theme.TextMuted;
        }
        Mark(_tempoCells, st.Tempo);
        Mark(_lockCells, st.LateJoin);

        var off = st.DisabledGames.Count == 0
            ? "Bütün oyunlar havuzda."
            : $"Havuz dışı: {string.Join(", ", st.DisabledGames.Select(g => GameInfo.Title(g)))}.";
        _guestSummary.Text =
            $"{st.MiddleGameCount + 2} sorgu (Takma Ad + {st.MiddleGameCount} ara sorgu + final) · tempo {TempoName(st.Tempo)}\n" +
            off + "\n" +
            (st.LateJoin ? "Geç katılım açık: sonradan gelen sıradaki sorguda girer." : "Sorgu başlayınca oda kilitlenir.");
    }

    void RenderPlayers(RoomStateDto s, bool isHost)
    {
        var sig = string.Join("|", s.Players.Select(p => $"{p.Id}{p.Name}{p.IsHost}{p.IsConnected}{p.IsBot}")) + isHost;
        if (sig == _sig) return;
        _sig = sig;
        _players.Clear();
        _players.RowDefinitions.Clear();
        int fresh = 0, i = 0;
        foreach (var p in s.Players)
        {
            if (i % 3 == 0) _players.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var tile = Suspect(p, s, isHost, i);
            _players.Add(tile, i % 3, i / 3);
            i++;
            if (_knownIds.Add(p.Id)) _ = Anim.SlideIn(tile, fresh++, 40);
        }
    }

    View Suspect(PlayerDto p, RoomStateDto s, bool isHost, int index)
    {
        var caption = p.Id == s.YouId ? "sen" : p.IsBot ? "bot" : !p.IsConnected ? "bağlantı yok" : $"no. {index + 1:00}";
        var photo = Ui.Polaroid(p, 82, Ui.Tilt(index), caption, dim: !p.IsConnected);
        if (p.Id == s.YouId) photo.Stroke = Theme.Blue;
        var holder = new Grid
        {
            Margin = new Thickness(0, index % 3 == 1 ? 18 : 8, 0, index % 3 == 1 ? 0 : 10),
            WidthRequest = 104,
            HorizontalOptions = LayoutOptions.Center,
        };
        holder.Add(photo);

        if (p.IsHost)
        {
            var host = Ui.StampMark("Kurucu", Theme.Ink, 12, -10);
            host.StrokeThickness = 1.5;
            host.Padding = new Thickness(5, 0, 5, 1);
            host.BackgroundColor = Theme.Paper;
            host.HorizontalOptions = LayoutOptions.Start;
            host.VerticalOptions = LayoutOptions.Start;
            host.Margin = new Thickness(-6, 64, 0, 0);
            holder.Add(host);
        }

        if (isHost && p.Id != s.YouId)
        {
            var kick = new Button
            {
                Text = "✕",
                FontSize = 14,
                FontFamily = Theme.FontTypeBold,
                TextColor = Theme.OnInk,
                BackgroundColor = Theme.Ink,
                CornerRadius = 2,
                Padding = 0,
                WidthRequest = 30,
                HeightRequest = 30,
                MinimumWidthRequest = 30,
                MinimumHeightRequest = 30,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(0, -6, -6, 0),
            };
            kick.Clicked += (_, _) => { Sfx.Play(SfxKind.Tap); _ = KickAsync(p); };
            holder.Add(kick);
        }
        return holder;
    }

    async Task KickAsync(PlayerDto p)
    {
        var ok = await _page.DisplayAlertAsync("Şüpheliyi çıkar", $"{p.Name} odadan çıkarılsın mı?", "Çıkar", "Vazgeç");
        if (ok) await _client.KickPlayer(p.Id);
    }

    async Task CopyAsync()
    {
        if (_s == null) return;
        try { await Clipboard.Default.SetTextAsync(_s.Code); } catch { }
        Anim.Tick();
        _copied.Text = "KOPYALANDI";
        _copied.TextColor = Theme.Blue;
        _ = Anim.Pulse(_code, 1.04);
        await Task.Delay(1500);
        _copied.Text = "☞ DOKUN: KOPYALA";
        _copied.TextColor = Theme.TextMuted;
    }

    async Task ShareAsync()
    {
        if (_s == null) return;
        try
        {
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "CASE:CON odası",
                Text = _joinUrl == null
                    ? $"CASE:CON'a katıl! Oda kodu: {_s.Code}"
                    : $"CASE:CON'a katıl! Oda kodu: {_s.Code}\n{_joinUrl}",
            });
        }
        catch { }
    }

    /// <summary>Asks the server for the address other phones can reach and draws the room's QR code.</summary>
    async Task LoadJoinUrlAsync(string code)
    {
        _joinFor = code;
        var url = await _client.GetJoinUrlAsync(code);
        if (_joinFor != code) return;
        _joinUrl = url;
        if (url == null) { _qrTile.IsVisible = false; return; }
        try
        {
            _qrImage.Source = QrCode.Image(url, 8);
            _qrTile.IsVisible = true;
            _ = Anim.Pop(_qrTile, 0.8, 300);
        }
        catch
        {
            _qrTile.IsVisible = false;
        }
    }

    /// <summary>Full-size QR over the lobby so it can be scanned across the table. Tap anywhere to close.</summary>
    void ShowBigQr()
    {
        if (_joinUrl == null || _s == null) return;
        var img = new Image { Source = QrCode.Image(_joinUrl, 14), WidthRequest = 300, HeightRequest = 300, Aspect = Aspect.AspectFit };
        var sheet = Ui.Card(Ui.Stack(10,
            Ui.CaseLabel("Davet · kamerayla okut", Theme.Ink, TextAlignment.Center),
            img,
            Ui.Head($"Dosya {_s.Code}", 40, Theme.Ink),
            Ui.Type("Telefonun kamerasını QR'a tut, açılan sayfada UYGULAMADA AÇ'a dokun. Oda kodu ve sunucu hazır gelir.",
                Theme.FontCaption, Theme.TextMuted, false, TextAlignment.Center),
            Ui.CaseLabel("Kapatmak için dokun", Theme.TextMuted, TextAlignment.Center)), padding: 18);
        sheet.HorizontalOptions = LayoutOptions.Center;
        sheet.VerticalOptions = LayoutOptions.Center;
        sheet.Margin = new Thickness(16);
        sheet.MaximumWidthRequest = 380;

        var backdrop = new BoxView { Color = Theme.Redact, Opacity = 0.6 };
        _qrOverlay.Children.Clear();
        _qrOverlay.Add(backdrop);
        _qrOverlay.Add(sheet);
        var close = new TapGestureRecognizer();
        close.Tapped += (_, _) => { _qrOverlay.IsVisible = false; _qrOverlay.Children.Clear(); };
        _qrOverlay.GestureRecognizers.Clear();
        _qrOverlay.GestureRecognizers.Add(close);
        _qrOverlay.IsVisible = true;
        Sfx.Play(SfxKind.Paper);
        _ = Anim.Pop(sheet, 0.85, 260);
    }

    public void OnGameEvent(GameEventDto e) { }
    public void Tick(DateTimeOffset serverNow) { }
}
