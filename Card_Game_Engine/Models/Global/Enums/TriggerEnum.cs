namespace Card_Game_Engine.Models.Global.Enums;

public enum TriggerEnum
{
    GameStart = 0,
    CardMoved = 1,
    DeckCardCount = 2,
    // 3 (ScoreSingle), 5 (ScoreGroup) and 6 (ScorePair) are retired: use the Variable trigger. Do not reuse.
    Formula = 4,
    Variable = 7,
    Condition = 8,
    SeatChanges = 9,
}