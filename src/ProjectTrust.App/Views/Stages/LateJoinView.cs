using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Stages;

/// <summary>
/// "Bekleme odası": someone who joined while a game was running (room settings: late join). They sit out the
/// current game and play from the next one; meanwhile they see who is at the table.
/// </summary>
public sealed class LateJoinView : ContentView, IStateView
{
    readonly Label _case = Ui.CaseLabel("");
    readonly Label _game = Ui.Head("", 40, Theme.Ink, TextAlignment.Start);
    readonly Label _players = Ui.Type("", Theme.FontCaption, Theme.TextMuted);

    public LateJoinView()
    {
        var body = Ui.Body(
            _case,
            Ui.Head("Bekleme odası", 46, Theme.Ink, TextAlignment.Start),
            Ui.Rule(Theme.Ink, 1.5),
            Ui.Narrator("Sorgu başlamış. Şimdilik kenarda bekle; sıradaki sorguda masadasın."),
            Ui.Card(Ui.Stack(6, Ui.CaseLabel("Şu an masada", Theme.TextMuted), _game, _players), padding: 16));
        body.Padding = new Thickness(Theme.Pad + 4, 18, Theme.Pad + 4, 28);
        Content = Ui.Scroll(body);
    }

    public void Update(RoomStateDto s)
    {
        _case.Text = Ui.Upper(s.Series is { } si ? $"Sorgu {si.GameNumber}/{si.TotalGames}" : "Sorgu");
        _game.Text = GameInfo.Title(s.Series?.CurrentGame);
        _players.Text = Ui.Upper(string.Join(" · ", s.Players.Where(p => p.Id != s.YouId).Select(p => p.Name)));
    }

    public void OnGameEvent(GameEventDto e) { }

    public void Tick(DateTimeOffset serverNow) { }
}
