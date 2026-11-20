using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;

namespace ProjectTrust.App.Pages;

/// <summary>
/// Start of the app, two sheets on one page:
///   1. Title sheet: the case file's cover ("CASE:CON"), the interrogator's line and a big "SORGUYA GİR".
///   2. Form sheet: name, create room / join with code, server address.
/// "Sorguya gir" pushes the cover off to the left like a sheet of paper and slides the form in from
/// the right; "Geri" (or the Android back button) reverses it.
/// </summary>
public sealed class HomePage : ContentPage
{
    readonly GameClient _client;
    readonly Entry _name, _code, _server;
    readonly Button _create, _join, _rejoin;
    readonly View _rejoinCard;
    readonly Label _rejoinLabel, _error, _sound;
    readonly ActivityIndicator _busy;
    readonly VerticalStackLayout _serverBody;
    readonly Label _serverToggle;
    readonly VerticalStackLayout _root;
    readonly VerticalStackLayout _titleRoot;
    readonly Border _cover;
    readonly Border _coverStamp;
    readonly Button _enter;
    readonly View _titleSheet, _formSheet;
    bool _isBusy, _onForm, _animating;

    static HomePage()
    {
        // Form-line entries: no platform box/underline, our own ink rule sits under them.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("TrustFormLine", (h, v) =>
        {
            if (v is not Entry e || e.ClassId != "formline") return;
#if ANDROID
            h.PlatformView.Background = null;
            h.PlatformView.SetPadding(0, h.PlatformView.PaddingTop, 0, h.PlatformView.PaddingBottom);
#elif WINDOWS
            var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            foreach (var key in new[]
                     {
                         "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                         "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                     })
                h.PlatformView.Resources[key] = clear;
            h.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            h.PlatformView.Padding = new Microsoft.UI.Xaml.Thickness(0, 4, 0, 4);
#endif
        });
    }

    public HomePage(GameClient client, string? message = null)
    {
        _client = client;

        // --- top strip: file label + sound toggle ---
        _sound = Ui.CaseLabel("", Theme.Ink, TextAlignment.End);
        UpdateSoundLabel();
        Ui.Tappable(_sound, () =>
        {
            if (Prefs.SoundOn) Sfx.Play(SfxKind.Toggle);
            Prefs.SoundOn = !Prefs.SoundOn;
            UpdateSoundLabel();
            if (Prefs.SoundOn) Sfx.Play(SfxKind.Toggle);
        }, tapSound: false);
        var strip = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 12 };
        var stripLabel = Ui.CaseLabel("Dava dosyası · kapak");
        stripLabel.MaxLines = 1;
        stripLabel.LineBreakMode = LineBreakMode.TailTruncation;
        strip.Add(stripLabel, 0);
        strip.Add(_sound, 1);

        var back = Ui.CaseLabel("◂ Geri", Theme.Ink);
        back.Padding = new Thickness(0, 6, 12, 6);
        Ui.Tappable(back, () => _ = ShowTitleAsync());
        var formStrip = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 12 };
        formStrip.Add(back, 0);
        formStrip.Add(Ui.CaseLabel("Sorgu dosyası · form 1", Theme.TextMuted, TextAlignment.End), 1);
        var formTitle = Ui.Head("Kimlik tespiti", 46, Theme.Ink, TextAlignment.Start);

        // --- cover: title card ---
        var logo = Ui.FitWidth(Ui.Head("CASE:CON", 72, Theme.Ink, TextAlignment.Start), 72);
        logo.MaxLines = 1;
        logo.LineBreakMode = LineBreakMode.NoWrap;
        logo.CharacterSpacing = 2;
        logo.LineHeight = 1;
        logo.Margin = new Thickness(0, 6, 0, 0);
        var bars = new HorizontalStackLayout
        {
            Spacing = 8,
            Children = { Ui.Redaction(84, 14), Ui.Redaction(40, 14), Ui.Redaction(110, 14) },
        };
        var tagline = Ui.Type("Masadaki en iyi yalancı kim?", Theme.FontBody - 1, Theme.Ink);
        var coverHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        coverHead.Add(Ui.CaseLabel("Dava dosyası", Theme.Ink), 0);
        var coverInner = Ui.Stack(8,
            coverHead,
            Ui.Rule(Theme.Ink, 1.5),
            logo,
            bars,
            tagline,
            Ui.Rule(),
            Ui.CaseLabel("4–8 şüpheli · tek masa", Theme.TextMuted));
        // a stain soaked into the cover's bottom-right corner (the card clips the rest)
        var coverPaper = new Grid();
        // The padding sits on the inner stack, not on the card: Android clips a card's content at its padding, so
        // stains placed inside the padding box could not reach the card's edge.
        coverInner.Padding = new Thickness(18, 14, 18, 14);
        coverPaper.Add(Ui.Stain("stain_a.png", 120, LayoutOptions.End, LayoutOptions.End, new Thickness(0, 0, -44, -38), 18));
        coverPaper.Add(Ui.Stain("stain_c.png", 70, LayoutOptions.Start, LayoutOptions.End, new Thickness(-30, 0, 0, 44), 140, 0.85));
        coverPaper.Add(coverInner);
        _cover = new Border
        {
            Content = coverPaper,
            Padding = 0,
            BackgroundColor = Theme.Paper,
            Stroke = Theme.Ink,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
            Rotation = -1.2,
            Shadow = Ui.PaperShadow(0.16f, 10, 2, 5),
        };
        _coverStamp = Ui.StampMark("Gizli", Theme.Ink, 26, 12);
        _coverStamp.HorizontalOptions = LayoutOptions.End;
        _coverStamp.VerticalOptions = LayoutOptions.Start;
        _coverStamp.Margin = new Thickness(0, -6, -4, 0);
        var coverArea = new Grid { Padding = new Thickness(2, 6, 2, 10) };
        // a splash on the desk paper, peeking out from under the cover at the screen's left edge
        coverArea.Add(Ui.Stain("stain_c.png", 70, LayoutOptions.Start, LayoutOptions.Start, new Thickness(-52, 150, 0, 0), -30));
        coverArea.Add(Ui.Stain("stain_e.png", 46, LayoutOptions.End, LayoutOptions.End, new Thickness(0, 0, -34, -70), 8));
        coverArea.Add(_cover);
        coverArea.Add(_coverStamp);

        // --- rejoin (an open file) ---
        _rejoinLabel = Ui.Head("", 30, Theme.Ink, TextAlignment.Start);
        _rejoinLabel.Margin = new Thickness(0, 8, 0, 0);
        _rejoin = Ui.Button("Dosyaya geri dön", () => _ = RejoinAsync(), Theme.Seal, Theme.OnInk, 56, 20);
        var forget = Ui.Ghost("unut", () => { Prefs.ClearRoom(); UpdateRejoinCard(); }, 36, Theme.FontCaption);
        forget.HorizontalOptions = LayoutOptions.End;
        var rejoinHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        rejoinHead.Add(Ui.Stack(0, Ui.CaseLabel("Açık dosya", Theme.Seal), _rejoinLabel), 0);
        rejoinHead.Add(forget, 1);
        _rejoinCard = Ui.Card(Ui.Stack(10, rejoinHead, _rejoin), stroke: Theme.Seal, padding: 14);

        // --- form: name ---
        _name = new Entry
        {
            Placeholder = "Adını yaz",
            PlaceholderColor = Theme.TextFaint,
            MaxLength = 16,
            Text = Prefs.PlayerName,
            FontSize = 30,
            FontFamily = Theme.FontBold,
            TextColor = Theme.Ink,
            ReturnType = ReturnType.Done,
            ClassId = "formline",
            BackgroundColor = Colors.Transparent,
        };
        var nameField = FormLine("01 · Şüphelinin adı", _name);

        // --- create ---
        _create = Ui.Button("Oda kur", () => _ = CreateAsync(), Theme.Accent, Theme.OnAccent, 66, 26);
        var createNote = Ui.CaseLabel("Yeni bir sorgu odası aç, kodu masaya söyle", Theme.TextMuted);

        // --- join ---
        _code = new Entry
        {
            Placeholder = "KOD",
            PlaceholderColor = Theme.TextFaint,
            MaxLength = 4,
            FontSize = 46,
            FontFamily = Theme.FontHead,
            TextColor = Theme.Ink,
            CharacterSpacing = 6,
            Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter),
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            ClassId = "formline",
            BackgroundColor = Colors.Transparent,
        };
        _code.TextChanged += (_, e) =>
        {
            var clean = new string((e.NewTextValue ?? "").ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).Take(4).ToArray());
            if (clean != e.NewTextValue) _code.Text = clean;
            UpdateButtons();
        };
        _name.TextChanged += (_, _) => UpdateButtons();
        _join = Ui.Button("Katıl", () => _ = JoinAsync(), Theme.Paper, Theme.Ink, 60, 24);
        _join.BorderWidth = 2;
        _join.WidthRequest = 128;
        _join.VerticalOptions = LayoutOptions.End;
        var codeLine = Ui.Rule(Theme.Ink, 1.5);
        var codeCol = Ui.Stack(0, _code, codeLine);
        var joinRow = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 16 };
        joinRow.Add(codeCol, 0);
        joinRow.Add(_join, 1);
        var joinField = Ui.Stack(2, Ui.CaseLabel("02 · Dosya no (oda kodu)", Theme.Ink), joinRow);

        var orRow = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 10 };
        var l1 = Ui.Rule(); l1.VerticalOptions = LayoutOptions.Center;
        var l2 = Ui.Rule(); l2.VerticalOptions = LayoutOptions.Center;
        orRow.Add(l1, 0);
        orRow.Add(Ui.CaseLabel("ya da", Theme.TextMuted), 1);
        orRow.Add(l2, 2);

        // --- server (collapsible) ---
        _server = new Entry
        {
            Text = Prefs.ServerUrl,
            Placeholder = Prefs.DefaultServer,
            PlaceholderColor = Theme.TextFaint,
            FontSize = 17,
            FontFamily = Theme.FontType,
            TextColor = Theme.Ink,
            Keyboard = Keyboard.Url,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            ClassId = "formline",
            BackgroundColor = Colors.Transparent,
        };
        _server.Unfocused += (_, _) => SaveServer();
        _serverBody = Ui.Stack(8,
            FormLine("Sunucu adresi", _server),
            Ui.Type("Boş bırakırsan canlı sunucu kullanılır. Sunucuyu kendi bilgisayarında çalıştırıyorsan onun yerel IP'sini yaz (ör. http://192.168.1.20:5000; emülatörde http://10.0.2.2:5000).",
                Theme.FontLabel, Theme.TextMuted));
        _serverBody.IsVisible = false;
        _serverToggle = Ui.CaseLabel("▸ Sunucu ayarı", Theme.TextMuted);
        Ui.Tappable(_serverToggle, () =>
        {
            _serverBody.IsVisible = !_serverBody.IsVisible;
            _serverToggle.Text = Ui.Upper(_serverBody.IsVisible ? "▾ Sunucu ayarı" : "▸ Sunucu ayarı");
        });

        _error = Ui.Type("", Theme.FontCaption + 1, Theme.Danger, true);
        _error.IsVisible = false;
        _busy = new ActivityIndicator { IsRunning = false, IsVisible = false, HeightRequest = 32, Color = Theme.Ink };

        var footer = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        footer.Add(_serverToggle, 0);

        // --- title sheet ---
        _enter = Ui.Button("Sorguya gir", () => _ = ShowFormAsync(), Theme.Ink, Theme.OnInk, 76, 32);
        var enterNote = Ui.CaseLabel("Oda kur ya da masadaki odaya katıl", Theme.TextMuted, TextAlignment.Center);
        var enterArea = new Grid();
        enterArea.Add(Ui.Stain("stain_d.png", 150, LayoutOptions.Start, LayoutOptions.Center, new Thickness(-112, 0, 0, 0), 20));
        enterArea.Add(Ui.Stack(8, _enter, enterNote));
        _titleRoot = Ui.Stack(22,
            strip,
            coverArea,
            Ui.Narrator("Oturun. Bu odadan kimse yalan söylemeden çıkmadı.", typeOut: false),
            enterArea,
            _rejoinCard);
        _titleRoot.Padding = new Thickness(22, 20, 22, 40);
        _titleRoot.MaximumWidthRequest = 520;

        // --- form sheet ---
        _root = Ui.Stack(18,
            formStrip,
            FormHead(formTitle),
            nameField,
            Ui.Stack(6, _create, createNote),
            Splashed(orRow),
            joinField,
            _error,
            _busy,
            footer,
            _serverBody);
        _root.Padding = new Thickness(22, 20, 22, 40);
        _root.MaximumWidthRequest = 520;

#if DEMO
        var demo = Ui.CaseLabel("Demo önizleme ▸", Theme.TextMuted, TextAlignment.Center);
        Ui.Tappable(demo, OpenDemo);
        _titleRoot.Add(demo);
        // Dev aid for screenshots: TRUST_HOME_FORM=1 slides to the form shortly after start.
        if (Environment.GetEnvironmentVariable("TRUST_HOME_FORM") == "1")
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(1.5), () => _ = ShowFormAsync());
#endif

        _titleSheet = new ScrollView { Content = _titleRoot };
        _formSheet = new ScrollView { Content = _root, IsVisible = false };
        var sheets = new Grid { Children = { _titleSheet, _formSheet } };
        Content = new Grid
        {
            Children =
            {
                Ui.PaperBackground(),
                // a big smear on the desk itself, in the screen's bottom-left corner (stays put while sheets slide);
                // clipped by its own layer so the overhang never widens the page
                new Grid
                {
                    IsClippedToBounds = true,
                    InputTransparent = true,
                    Children = { Ui.Stain("stain_b.png", 170, LayoutOptions.Start, LayoutOptions.End, new Thickness(-80, 0, 0, -50), -24, 0.8) },
                },
                new ScaleLayout(sheets) { SafeAreaEdges = SafeAreaEdges.All },
            },
        };
        if (message != null)
        {
            // Back from a room with a reason (kicked, disconnected): open straight on the form.
            _onForm = true;
            _titleSheet.IsVisible = false;
            _formSheet.IsVisible = true;
            ShowError(message);
        }
        UpdateRejoinCard();
        UpdateButtons();
    }

    double SheetWidth => Width > 0 ? Width : 430;

    /// <summary>Cover slides off to the left (tilting like a pushed sheet), form slides in from the right.</summary>
    async Task ShowFormAsync()
    {
        if (_onForm || _animating) return;
        _animating = true;
        _onForm = true;
        Sfx.Play(SfxKind.Paper);
        var w = SheetWidth;

        _formSheet.TranslationX = w;
        _formSheet.Rotation = 2;
        _formSheet.IsVisible = true;
        foreach (var c in _root.Children.OfType<VisualElement>()) c.Opacity = 0;

        await Task.WhenAll(
            _titleSheet.TranslateToAsync(-w * 0.9, 0, 380, Anim.InOut),
            _titleSheet.RotateToAsync(-4, 380, Anim.InOut),
            _titleSheet.FadeToAsync(0, 380, Easing.CubicIn),
            _formSheet.TranslateToAsync(0, 0, 420, Anim.Out),
            _formSheet.RotateToAsync(0, 420, Anim.Out),
            StaggerForm());
        _titleSheet.IsVisible = false;
        _animating = false;
        if (string.IsNullOrWhiteSpace(_name.Text)) _name.Focus();
    }

    Task StaggerForm()
    {
        var i = 0;
        var tasks = new List<Task>();
        foreach (var c in _root.Children.OfType<VisualElement>().Where(c => c.IsVisible))
            tasks.Add(Anim.Enter(c, i++ + 2, 14));
        return Task.WhenAll(tasks);
    }

    /// <summary>Reverse: form slides back out to the right, the cover slides back in from the left.</summary>
    async Task ShowTitleAsync()
    {
        if (!_onForm || _animating) return;
        _animating = true;
        _onForm = false;
        _name.Unfocus();
        _code.Unfocus();
        Sfx.Play(SfxKind.Paper);
        var w = SheetWidth;

        _titleSheet.TranslationX = -w * 0.9;
        _titleSheet.Rotation = -4;
        _titleSheet.Opacity = 0;
        _titleSheet.IsVisible = true;
        UpdateRejoinCard();

        await Task.WhenAll(
            _formSheet.TranslateToAsync(w, 0, 360, Anim.InOut),
            _formSheet.RotateToAsync(2, 360, Anim.InOut),
            _titleSheet.TranslateToAsync(0, 0, 400, Anim.Out),
            _titleSheet.RotateToAsync(0, 400, Anim.Out),
            _titleSheet.FadeToAsync(1, 300, Anim.Out));
        _formSheet.IsVisible = false;
        _animating = false;
    }

    protected override bool OnBackButtonPressed()
    {
        if (_onForm) { _ = ShowTitleAsync(); return true; }
        return base.OnBackButtonPressed();
    }

    /// <summary>Form title + ink rule, with an ink smear running off the right edge of the screen.</summary>
    static View FormHead(View title)
    {
        var g = new Grid();
        g.Add(Ui.Stain("stain_b.png", 110, LayoutOptions.End, LayoutOptions.Start, new Thickness(0, 30, -74, -80), 74));
        g.Add(Ui.Stack(4, title, Ui.Rule(Theme.Ink, 1.5)));
        return g;
    }

    /// <summary>The "ya da" divider with a splash on the desk paper at the screen's left edge.</summary>
    static View Splashed(View row)
    {
        var g = new Grid();
        g.Add(Ui.Stain("stain_c.png", 72, LayoutOptions.Start, LayoutOptions.Center, new Thickness(-60, -40, 0, -40), 60, 0.85));
        g.Add(row);
        return g;
    }

    /// <summary>A form field: typed caption, borderless input, ink line underneath.</summary>
    static View FormLine(string caption, View input) =>
        Ui.Stack(0, Ui.CaseLabel(caption, Theme.Ink), input, Ui.Rule(Theme.Ink, 1.5));

    void UpdateSoundLabel() => _sound.Text = Prefs.SoundOn ? "SES · AÇIK" : "SES · KAPALI";

    protected override void OnAppearing()
    {
        base.OnAppearing();
        try { DeviceDisplay.Current.KeepScreenOn = false; } catch { }
        JoinLink.Arrived -= OnInvite;
        JoinLink.Arrived += OnInvite;
        if (JoinLink.Pending != null) { OnInvite(); return; }
        if (_onForm) { _ = StaggerForm(); return; }
        int i = 0;
        foreach (var child in _titleRoot.Children.OfType<VisualElement>().Where(c => c.IsVisible))
        {
            if (child is Grid g && g.Children.Contains(_cover))
            {
                _ = Anim.SlideIn(child, 0, 50);
                _ = Anim.StampIn(_coverStamp, 4, sound: false);
                i++;
                continue;
            }
            _ = Anim.Enter(child, i++ / 2 + 1, 12);
        }
    }

    void UpdateRejoinCard()
    {
        var (code, _, _) = Prefs.Room;
        _rejoinCard.IsVisible = code != null;
        _rejoinLabel.Text = code != null ? $"DOSYA {code}" : "";
    }

    void UpdateButtons()
    {
        var hasName = !string.IsNullOrWhiteSpace(_name.Text);
        Ui.SetEnabled(_create, hasName && !_isBusy);
        Ui.SetEnabled(_join, hasName && (_code.Text?.Length ?? 0) == 4 && !_isBusy);
        Ui.SetEnabled(_rejoin, !_isBusy);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        JoinLink.Arrived -= OnInvite;
    }

    /// <summary>
    /// A scanned QR invite (casecon://join…): fill in the code and the server, open the form and — when the
    /// player's name is already known — join right away. Otherwise ask for the name only.
    /// </summary>
    void OnInvite()
    {
        if (_isBusy) return;
        var invite = JoinLink.Take();
        if (invite == null) return;
        if (invite.Server != null)
        {
            _server.Text = invite.Server;
            SaveServer();
        }
        _code.Text = invite.Code;
        if (_onForm) _ = StaggerForm();
        else _ = ShowFormAsync();
        if (!string.IsNullOrWhiteSpace(_name.Text))
        {
            _ = JoinAsync();
            return;
        }
        ShowError(null);
        _error.Text = $"▸ Dosya {invite.Code} hazır. Adını yaz, KATIL'a dokun.";
        _error.TextColor = Theme.Blue;
        _error.IsVisible = true;
    }

    void ShowError(string? msg)
    {
        _error.TextColor = Theme.Danger;
        _error.Text = string.IsNullOrEmpty(msg) ? "" : "▸ " + msg;
        _error.IsVisible = !string.IsNullOrEmpty(msg);
        if (_error.IsVisible) _ = Anim.ShakeOnce(_error, 8, 4);
    }

    int _busyRun;

    void SetBusy(bool busy)
    {
        _isBusy = busy;
        _busy.IsVisible = _busy.IsRunning = busy;
        var run = ++_busyRun;
        if (busy)
        {
            ShowError(null);
            // A sleeping online server takes about a minute to wake: say so instead of a silent spinner.
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(5), () =>
            {
                if (run != _busyRun || !_isBusy) return;
                _error.Text = "▸ Sunucu uyanıyor, bu bir dakika kadar sürebilir…";
                _error.TextColor = Theme.Blue;
                _error.IsVisible = true;
            });
        }
        else if (_error.TextColor == Theme.Blue) ShowError(null);
        UpdateButtons();
    }

    void SaveServer()
    {
        var s = (_server.Text ?? "").Trim();
        Prefs.ServerUrl = string.IsNullOrEmpty(s) ? Prefs.DefaultServer : s;
    }

    string ServerUrl()
    {
        SaveServer();
        return Prefs.ServerUrl;
    }

    string CleanName() => (_name.Text ?? "").Trim();

    async Task CreateAsync()
    {
        var name = CleanName();
        if (name.Length == 0) { ShowError("Önce adını yaz."); return; }
        await RunJoin(() => _client.CreateRoomAsync(ServerUrl(), name));
    }

    async Task JoinAsync()
    {
        var name = CleanName();
        var code = (_code.Text ?? "").Trim().ToUpperInvariant();
        if (name.Length == 0) { ShowError("Önce adını yaz."); return; }
        if (code.Length != 4) { ShowError("Oda kodu 4 harf olmalı."); return; }
        await RunJoin(() => _client.JoinRoomAsync(ServerUrl(), code, name));
    }

    async Task RejoinAsync()
    {
        var (code, pid, token) = Prefs.Room;
        if (code == null || pid == null || token == null) return;
        await RunJoin(async () =>
        {
            var err = await _client.RejoinAsync(ServerUrl(), code, pid, token);
            if (err != null && !err.StartsWith("Sunucu") && !err.StartsWith("Bağlantı")) Prefs.ClearRoom();
            return err;
        });
        UpdateRejoinCard();
    }

    async Task RunJoin(Func<Task<string?>> action)
    {
        if (_isBusy) return;
        Prefs.PlayerName = CleanName();
        SetBusy(true);
        string? err;
        try { err = await action(); }
        catch (Exception ex) { err = ex.Message; }
        SetBusy(false);
        if (err != null) { ShowError(err); return; }
        App.SetRoot(new RoomPage(_client));
    }

#if DEMO
    void OpenDemo()
    {
        var demo = new Demo.DemoController(_client);
        var page = new RoomPage(_client, demo);
        App.SetRoot(page);
        demo.Start();
    }
#endif
}
