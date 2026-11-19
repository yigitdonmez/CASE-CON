using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Takma Ad (opener) — props: a blank alias "ID card" in a manila folder to write on, then the alias card
/// (held face-down until pressed), the board of aliases on the table, and the matching form.
/// </summary>
public sealed class TakmaAdGame(GameClient client) : GameViewBase<TakmaAdView>(client)
{
    Label? _progress;
    readonly Dictionary<string, string> _guess = new();
    readonly Dictionary<string, PlayerPicker> _pickers = new();
    Button? _submitGuess;

    /// <summary>The phase's main button (send guess), pinned at the bottom by BuildBody.</summary>
    View? _action;

    protected override string PhaseLabel(TakmaAdView v) => v.Phase switch
    {
        TakmaAdPhases.Write => "Takma ad",
        TakmaAdPhases.Discuss => "Sorgu",
        TakmaAdPhases.Guessing => "Eşleştirme",
        _ => v.Phase,
    };

    protected override string BodyKey(TakmaAdView v) =>
        v.Phase == TakmaAdPhases.Guessing ? $"{v.Phase}:{v.YouSubmitted}" : v.Phase;

    static string NarratorLine(string phase) => phase switch
    {
        TakmaAdPhases.Write => "Gerçek isimler bende kalsın. Kendine bir takma ad yaz, kimseye gösterme.",
        TakmaAdPhases.Discuss => "Takma adlar masada. Kim hangisinin arkasına saklanıyor?",
        TakmaAdPhases.Guessing => "Takma adları sahipleriyle eşleştirin. Ben kontrol ederim.",
        _ => "",
    };

    protected override View BuildBody(TakmaAdView v)
    {
        _progress = Ui.CaseLabel("");
        _action = null;
        var guessing = v.Phase == TakmaAdPhases.Guessing;
        var children = new List<View>();
        if (!(guessing && v.YouSubmitted)) children.Add(Ui.Narrator(NarratorLine(v.Phase)));

        switch (v.Phase)
        {
            case TakmaAdPhases.Write:
                children.Add(BuildWriter(v));
                children.Add(_progress);
                break;
            case TakmaAdPhases.Discuss:
                children.Add(AliasCard(v));
                children.Add(Ui.Stack(2,
                    Ui.Head("Konuşun!", 46, Theme.Ink, TextAlignment.Start),
                    Ui.Text("Soru sorun, cevapları dinleyin. Kendi takma adını belli etme.", Theme.FontBody, Theme.TextMuted)));
                children.Add(AliasBoard(v));
                break;
            case TakmaAdPhases.Guessing when !v.YouSubmitted:
                children.Add(AliasCard(v));
                children.Add(BuildGuessing(v));
                children.Add(_progress);
                break;
            default:
                children.Add(AliasCard(v));
                children.Add(Done("Tahminin alındı", "Sonuçlar birazdan…"));
                children.Add(_progress);
                break;
        }
        return _action == null ? Page(children.ToArray()) : PageWithAction(_action, children.ToArray());
    }

    // ---------- Write ----------

    Entry? _entry;
    Label? _saved, _error;
    Button? _save;

    /// <summary>A blank ID card in a manila folder: type your alias, save it (can be changed until time is up).</summary>
    View BuildWriter(TakmaAdView v)
    {
        _entry = new Entry
        {
            Placeholder = "Takma adını yaz",
            PlaceholderColor = Theme.TextFaint,
            MaxLength = TakmaAdRules.MaxLength,
            FontSize = 32,
            FontFamily = Theme.FontBold,
            TextColor = Theme.Ink,
            ReturnType = ReturnType.Done,
            ClassId = "formline",
            BackgroundColor = Colors.Transparent,
            Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeWord),
            IsTextPredictionEnabled = false,
            Text = v.YourNickname,
        };
        _entry.TextChanged += (_, _) => UpdateSave();
        _entry.Completed += (_, _) => Save();
        _saved = Ui.CaseLabel("", Theme.Blue);
        _error = Ui.CaseLabel("", Theme.Signal);
        var card = Ui.Stack(4,
            Ui.CaseLabel("Kimlik · takma ad", Theme.TextMuted),
            _entry,
            Ui.Rule(Theme.Ink, 1.5),
            _saved,
            _error);
        _save = Ui.StampButton("Kaydet", Save, Theme.Ink, 68, -1.5);
        _action = _save;
        UpdateWriter(v);
        return Ui.Folder(card, "GİZLİ", "Kendine bir takma ad yaz · sadece sen görüyorsun");
    }

    void Save()
    {
        if (_entry == null || !CanSave()) return;
        Sfx.Play(SfxKind.Stamp);
        Anim.Tick();
        _entry.Unfocus();
        _ = Client.Act(Actions.SubmitNickname, text: _entry.Text);
    }

    static string Clean(string? t) => string.Join(' ', (t ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    bool CanSave()
    {
        var t = Clean(_entry?.Text);
        return t.Length >= TakmaAdRules.MinLength && t != Cur.YourNickname;
    }

    void UpdateSave()
    {
        if (_save == null) return;
        Ui.SetEnabled(_save, CanSave());
        _save.Text = Ui.Upper(string.IsNullOrEmpty(Cur.YourNickname) ? "Kaydet" : "Değiştir");
    }

    void UpdateWriter(TakmaAdView v)
    {
        if (_saved != null)
            _saved.Text = Ui.Upper(string.IsNullOrEmpty(v.YourNickname) ? "Henüz kaydedilmedi" : $"Kayıtlı: {v.YourNickname}");
        if (_error != null)
        {
            _error.Text = Ui.Upper(v.NicknameError switch
            {
                NicknameErrors.Taken => "Bu takma ad alındı, başka bir şey yaz",
                NicknameErrors.RealName => "Masadaki birinin gerçek adı olamaz",
                NicknameErrors.Length => $"{TakmaAdRules.MinLength}-{TakmaAdRules.MaxLength} karakter olmalı",
                _ => "",
            });
            _error.IsVisible = v.NicknameError != null;
        }
        UpdateSave();
    }

    // ---------- Discuss ----------

    /// <summary>All chosen aliases pinned on the table (who is who stays redacted).</summary>
    View AliasBoard(TakmaAdView v)
    {
        var flex = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Start };
        var i = 0;
        foreach (var alias in v.Nicknames)
        {
            var tag = new Border
            {
                Content = Ui.Stack(2,
                    Ui.Head(alias, 24, Theme.Ink, TextAlignment.Start),
                    Ui.Redaction(56, 8)),
                BackgroundColor = Theme.Paper,
                Stroke = Theme.Stroke,
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 2 },
                Padding = new Thickness(10, 8),
                Margin = new Thickness(0, 0, 10, 10),
                Rotation = Ui.Tilt(i),
            };
            _ = Anim.Enter(tag, i++);
            flex.Children.Add(tag);
        }
        return Ui.Stained(Ui.Card(Ui.Stack(10, Ui.CaseLabel($"Masadaki takma adlar · {v.Nicknames.Count}", Theme.Ink), Ui.Rule(Theme.Ink), flex),
            padding: 14), Ui.Corner.BottomRight, "stain_a.png", 96, -12);
    }

    // ---------- shared ----------

    /// <summary>The alias card: a manila folder that only opens while held (a glance would leak who you are).</summary>
    static View AliasCard(TakmaAdView v)
    {
        var name = Ui.Head(v.YourNickname, 56, Theme.Ink);
        var secret = Ui.Stack(4,
            Ui.CaseLabel("Takma adın", Theme.TextMuted, TextAlignment.Center),
            name,
            Ui.Type("Bu adla sorgulanıyorsun.", Theme.FontLabel, Theme.TextMuted, false, TextAlignment.Center));
        secret.VerticalOptions = LayoutOptions.Center;
        return Ui.HoldReveal(secret, "Basılı tut · takma adını oku", "Takma ad");
    }

    static View Done(string title, string sub)
    {
        var stamp = Ui.StampMark(title, Theme.Blue, 26, -4);
        _ = Anim.StampIn(stamp);
        var s = Ui.Stack(10, stamp, Ui.Type(sub, Theme.FontCaption, Theme.TextMuted, false, TextAlignment.Center));
        s.Padding = new Thickness(0, 10);
        return s;
    }

    // ---------- Guessing ----------

    View BuildGuessing(TakmaAdView v)
    {
        _guess.Clear();
        _pickers.Clear();
        var title = Ui.Stack(6,
            Ui.CaseLabel("Eşleştirme formu", Theme.Ink),
            Ui.Head("Hangi takma ad kimin?", 34, Theme.Ink, TextAlignment.Start));
        var form = Ui.Stack(14,
            title,
            Ui.Rule(Theme.Ink));
        int i = 0;
        foreach (var nick in v.Nicknames.Where(n => n != v.YourNickname))
        {
            var n = nick;
            var picker = new PlayerPicker(p => OnGuess(n, p.Id));
            picker.SetPlayers(Others, null);
            _pickers[n] = picker;
            var label = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 10 };
            var no = Ui.Type($"{++i:D2}", Theme.FontLabel, Theme.TextMuted, true);
            no.VerticalOptions = LayoutOptions.Center;
            label.Add(no, 0);
            label.Add(Ui.Head(n, 30, Theme.Ink, TextAlignment.Start), 1);
            form.Add(Ui.Stack(8, label, picker));
            form.Add(Ui.Rule());
        }
        _submitGuess = Ui.StampButton("Tahmini gönder", () =>
        {
            _ = Client.Act(Actions.SubmitGuess, map: new Dictionary<string, string>(_guess));
        }, Theme.Ink, 68, -1.5);
        UpdateSubmit();
        _action = _submitGuess;
        return form;
    }

    void OnGuess(string nickname, string playerId)
    {
        // a player can only be assigned to one nickname
        foreach (var (other, pid) in _guess.ToList())
            if (other != nickname && pid == playerId)
            {
                _guess.Remove(other);
                _pickers[other].Select(null);
            }
        _guess[nickname] = playerId;
        UpdateSubmit();
    }

    void UpdateSubmit()
    {
        if (_submitGuess == null) return;
        var done = _guess.Count == _pickers.Count;
        Ui.SetEnabled(_submitGuess, done);
        _submitGuess.Text = Ui.Upper(done ? "Tahmini gönder" : $"Tahmini gönder {_guess.Count}/{_pickers.Count}");
    }

    protected override void Refresh(TakmaAdView v)
    {
        if (_progress != null)
            _progress.Text = Ui.Upper(v.Phase == TakmaAdPhases.Write
                ? $"{v.SubmittedCount}/{Players.Count} şüpheli yazdı"
                : $"{v.SubmittedCount}/{Players.Count} şüpheli gönderdi");
        if (v.Phase == TakmaAdPhases.Write) UpdateWriter(v);
    }
}
