using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>A screen that renders from the latest RoomStateDto.</summary>
public interface IStateView
{
    /// <summary>Called with every new state (first call right after creation).</summary>
    void Update(RoomStateDto state);
    void OnGameEvent(GameEventDto e);
    /// <summary>~10 Hz clock tick (server time) for countdowns and time-based enabling.</summary>
    void Tick(DateTimeOffset serverNow);
}

/// <summary>A screen that can show the current game's rules over itself (game screens).</summary>
public interface IRulesSheet
{
    bool RulesOpen { get; }
    void HideRules();
}
