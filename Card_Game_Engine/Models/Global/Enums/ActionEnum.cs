namespace Card_Game_Engine.Models.Global.Enums;

public enum ActionEnum
{
    MoveCard = 2,
    ShuffleDeck = 3,
    // 4 (AddScore) and 5 (SetScore) are retired: scores are variables now. Do not reuse.
    SetVariable = 6,
    ChangeVariable = 7,
    AdvanceVariable = 8,
    ChangePlayerList = 9,
    ShowMessage = 10,
    Pause = 11,
    EndGame = 12,
    SortCards = 13,
    ChangeVisibility = 14,
    Ask = 15,
    ResetCardVariables = 16,
    SwapCards = 17,
    PlaySound = 20,

    /// <summary>v0.59 (its numbers: 25 to 29).</summary>
    ShowAnimation = 25,

    // v0.60
    StartTimer = 30,
    ChangeTimer = 31,
    CallVote = 32,
}