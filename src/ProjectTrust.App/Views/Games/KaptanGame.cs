using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Kaptan — prop: the ringleader ("elebaşı") badge pinned to the captain's mugshot; the split is a typed
/// ledger sheet; the vote is a pair of rubber stamps; the verdict is stamped.
/// </summary>
public sealed class KaptanGame(GameClient client) : GameViewBase<KaptanView>(client)
{
    sealed class AllocRow
    {
        public required Label Value;
        public Button? Minus, Plus;
        public int Last = -1;
    }

    readonly Dictionary<string, AllocRow> _rows = new();
    PlayerPicker? _picker;
    Button? _accept, _reject;
    Label? _progress, _unallocated;
    Button? _submit;
    readonly Dictionary<string, int> _local = new();

    bool IsCaptain => Cur.CaptainId == Me;

    protected override string PhaseLabel(KaptanView v) => v.Phase switch
    {
        KaptanPhases.CaptainVote => "Kaptan seçimi",
        KaptanPhases.Distribute => "Dağıtım",
        KaptanPhases.Approval => "Onay oylaması",
        KaptanPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    protected override View BuildBody(KaptanView v)
    {
        _rows.Clear();
        _picker = null; _accept = _reject = null; _progress = null; _unallocated = null; _submit = null;
        _progress = Ui.CaseLabel("");

        switch (v.Phase)
        {
            case KaptanPhases.CaptainVote:
                _picker = new PlayerPicker(p => _ = Client.Act(Actions.Vote, target: p.Id));
                return Page(
                    Ui.Narrator("Her çetenin bir elebaşı vardır. Seçin bakalım."),
                    Ui.Stack(6,
                        Ui.CaseLabel("Elebaşı seçimi", Theme.Ink),
                        Ui.Head("Kaptanı seçin", 44, Theme.Ink, TextAlignment.Start)),
                    Ui.Text($"Kaptan {v.Pool} puanlık havuzu dağıtacak. Kime güveniyorsun?", Theme.FontBody, Theme.TextMuted),
                    _picker, _progress);

            case KaptanPhases.Distribute:
            {
                var captain = CaptainBadge(v);
                _unallocated = Ui.Head("", 30, Theme.Ink, TextAlignment.Start);
                var list = AllocationList(v, editable: IsCaptain);
                if (IsCaptain)
                {
                    _submit = Ui.StampButton("Dağıtımı gönder", () =>
                    {
                        _ = Client.Act(Actions.SubmitDistribution);
                    }, Theme.Ink, 72, -1.5);
                    return PageWithAction(_submit, Ui.Narrator("Pay senin elinde. Ama oyları onlar verecek."), captain,
                        Ui.Text("Sözlü vaatler serbest, bağlayıcı değil.", Theme.FontBody, Theme.TextMuted), _unallocated, list);
                }
                return Page(captain, Ui.Text("Kaptan dağıtıyor. Pazarlık et!", Theme.FontBody, Theme.TextMuted), _unallocated, list);
            }

            case KaptanPhases.Approval:
            {
                var captain = CaptainBadge(v);
                var list = AllocationList(v, editable: false);
                if (IsCaptain)
                    return Page(captain, Ui.Head("Oylar bekleniyor…", 34, Theme.Ink, TextAlignment.Start), _progress, list);
                _accept = Ui.StampButton("Kabul", () => Approve(true), Theme.Ink, 80, -3);
                _reject = Ui.StampButton("Reddet", () => Approve(false), Theme.Signal, 80, 2.5);
                var stamps = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 16, Padding = new Thickness(4, 4) };
                stamps.Add(_accept, 0);
                stamps.Add(_reject, 1);
                return Page(captain,
                    Ui.Head("Bu dağılımı onaylıyor musun?", 32, Theme.Ink, TextAlignment.Start),
                    stamps, _progress, list);
            }

            default: // Reveal
            {
                var accepted = v.Accepted == true;
                var verdict = Ui.StampMark(accepted ? "Kabul edildi" : "Reddedildi", accepted ? Theme.Success : Theme.Signal, 40, -6);
                _ = Anim.StampIn(verdict, 1);
                _ = PlayLater(accepted ? SfxKind.Good : SfxKind.Bad, 500);
                var tally = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 12 };
                tally.Add(Tally("Kabul", v.AcceptCount ?? 0, Theme.Ink), 0);
                tally.Add(Tally("Ret", v.RejectCount ?? 0, Theme.Signal), 1);
                _ = Anim.Enter(tally, 4);
                var note = accepted ? "Herkes kaptanın belirlediği puanı alır." : "Kimse puan almaz, kaptan −2.";
                var verdictBox = Ui.Stack(14, verdict, tally,
                    Ui.Type(note, Theme.FontCaption, Theme.Ink, false, TextAlignment.Center));
                verdictBox.Padding = new Thickness(0, 14, 0, 4);
                verdict.Margin = new Thickness(0, 0, 0, 10);
                return Page(verdictBox, Ui.Rule(Theme.Ink), CaptainBadge(v), AllocationList(v, false));
            }
        }
    }

    static View Tally(string label, int count, Color ink)
    {
        var s = Ui.Stack(0, Ui.Head(count.ToString(), 52, ink), Ui.CaseLabel(label, ink, TextAlignment.Center));
        return s;
    }

    static async Task PlayLater(SfxKind kind, int ms)
    {
        await Task.Delay(ms);
        Sfx.Play(kind);
    }

    void Approve(bool yes)
    {
        ShowApproval(yes);
        _ = Client.Act(Actions.Approve, flag: yes);
    }

    void ShowApproval(bool? yes)
    {
        if (_accept == null || _reject == null) return;
        Style(_accept, Theme.Ink, yes == true, yes);
        Style(_reject, Theme.Signal, yes == false, yes);

        static void Style(Button b, Color ink, bool sel, bool? any)
        {
            b.BackgroundColor = sel ? ink : Colors.Transparent;
            b.TextColor = sel ? Theme.OnInk : ink;
            b.Opacity = any != null && !sel ? 0.4 : 1;
        }
    }

    /// <summary>The captain's mugshot with an "ELEBAŞI" badge pinned on it, plus the pool.</summary>
    View CaptainBadge(KaptanView v)
    {
        var cap = P(v.CaptainId);
        var photo = Ui.Polaroid(cap, 78, -3);
        var badgeText = Ui.Type("ELEBAŞI", 11, Theme.OnInk, true, TextAlignment.Center);
        badgeText.CharacterSpacing = 2;
        var badge = new Border
        {
            Content = badgeText,
            BackgroundColor = Theme.Ink,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Padding = new Thickness(8, 3),
            Rotation = 8,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, -6, -16, 0),
        };
        var pinned = new Grid { HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
        pinned.Add(photo);
        pinned.Add(badge);

        var name = Ui.Head((cap?.Name ?? "?") + (cap?.Id == Me ? " (sen)" : ""), 34, Theme.Ink, TextAlignment.Start);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var info = Ui.Stack(4,
            Ui.CaseLabel("Kaptan", Theme.TextMuted),
            name,
            Ui.Rule(),
            Ui.CaseLabel($"Havuz · {v.Pool} puan", Theme.Ink));
        info.VerticalOptions = LayoutOptions.Center;

        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 22, Padding = new Thickness(2, 6, 0, 6) };
        g.Add(pinned, 0);
        g.Add(info, 1);
        return g;
    }

    View AllocationList(KaptanView v, bool editable)
    {
        var list = Ui.Stack(0, Ui.CaseLabel("Pay cetveli", Theme.Ink), new BoxView { HeightRequest = 8 }, Ui.Rule(Theme.Ink));
        _local.Clear();
        var players = Players.ToList();
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            var value = new Label
            {
                FontFamily = Theme.FontHead,
                FontSize = 30,
                TextColor = Theme.Ink,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                MinimumWidthRequest = 44,
            };
            var g = new Grid
            {
                ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto)],
                ColumnSpacing = 8,
                Padding = new Thickness(0, editable ? 6 : 8),
            };
            var name = Ui.PlayerName(p, Theme.FontBody, true, p.Id == Me ? " (sen)" : null);
            name.VerticalOptions = LayoutOptions.Center;
            g.Add(name, 0);
            var row = new AllocRow { Value = value };
            if (editable)
            {
                var id = p.Id;
                row.Minus = Ui.Button("−", () => Change(id, -1), Theme.Paper, Theme.Ink, 48, 30);
                row.Plus = Ui.Button("+", () => Change(id, +1), Theme.Paper, Theme.Ink, 48, 30);
                row.Minus.WidthRequest = row.Plus.WidthRequest = 52;
                row.Minus.Padding = row.Plus.Padding = 0;
                g.Add(row.Minus, 1);
                g.Add(value, 2);
                g.Add(row.Plus, 3);
            }
            else
            {
                g.Add(value, 3);
            }
            _rows[p.Id] = row;
            list.Add(g);
            if (i < players.Count - 1) list.Add(Ui.Rule());
        }
        var sheet = Ui.Stained(Ui.Card(list, padding: 14), Ui.Corner.BottomRight, "stain_c.png", 80, -25);
        sheet.Rotation = 0.4;
        return sheet;
    }

    void Change(string playerId, int delta)
    {
        var cur = _local.TryGetValue(playerId, out var c) ? c : Cur.Allocation.GetValueOrDefault(playerId);
        var unalloc = Cur.Pool - Players.Sum(p => _local.TryGetValue(p.Id, out var x) ? x : Cur.Allocation.GetValueOrDefault(p.Id));
        if (delta > 0 && unalloc <= 0) return;
        var next = Math.Max(0, cur + delta);
        if (next == cur) return;
        Anim.Tick();
        _local[playerId] = next;
        RenderAllocation(Cur, optimistic: true);
        _ = Client.Act(Actions.SetAllocation, target: playerId, number: next);
    }

    protected override void Refresh(KaptanView v)
    {
        if (_picker != null) _picker.SetPlayers(Others, v.YourVoteTargetId); // no voting for yourself
        ShowApproval(v.YourApproval);
        if (_progress != null)
        {
            var voters = v.Phase == KaptanPhases.Approval ? Players.Count - 1 : Players.Count;
            _progress.Text = Ui.Upper($"{v.VotedCount}/{voters} şüpheli oy verdi");
        }
        // server truth replaces optimistic values
        _local.Clear();
        RenderAllocation(v, optimistic: false);
    }

    void RenderAllocation(KaptanView v, bool optimistic)
    {
        int sum = 0;
        foreach (var (id, row) in _rows)
        {
            var val = _local.TryGetValue(id, out var lv) ? lv : v.Allocation.GetValueOrDefault(id);
            sum += val;
            row.Value.Text = val.ToString();
            row.Value.TextColor = val > 0 ? Theme.Ink : Theme.TextFaint;
            if (row.Last >= 0 && row.Last != val) _ = Anim.Pulse(row.Value, 1.25);
            row.Last = val;
        }
        var unalloc = optimistic ? v.Pool - sum : v.Unallocated;
        foreach (var row in _rows.Values)
        {
            if (row.Minus != null) Ui.SetEnabled(row.Minus, int.Parse(row.Value.Text) > 0);
            if (row.Plus != null) Ui.SetEnabled(row.Plus, unalloc > 0);
        }
        if (_unallocated != null)
        {
            _unallocated.Text = Ui.Upper(unalloc == 0 ? "Tüm puanlar dağıtıldı" : $"Dağıtılmamış: {unalloc} puan");
            _unallocated.TextColor = unalloc == 0 ? Theme.Success : Theme.Ink;
        }
        if (_submit != null) Ui.SetEnabled(_submit, unalloc == 0);
    }
}
