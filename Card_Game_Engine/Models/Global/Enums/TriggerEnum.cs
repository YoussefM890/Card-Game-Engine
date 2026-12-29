namespace Card_Game_Engine.Models.Global.Enums;

public enum TriggerEnum
{
    GameStart = 0,
    CardMoved = 1,
    DeckCardCount = 2,
    // 3 (ScoreSingle), 5 (ScoreGroup) and 6 (ScorePair) are retired: use the Variable trigger. 4 (Formula) too: use the
    // Condition trigger. Do not reuse.
    Variable = 7,
    Condition = 8,
    SeatChanges = 9,

    /// <summary>v0.60: a timer's time is over.</summary>
    TimerEnds = 12,

    /// <summary>v0.60: a timer has so much time left.</summary>
    TimeLeft = 13,
}