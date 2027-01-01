namespace Card_Game_Engine.Models.Global.Enums;

public enum TriggerParameterEnum
{
    CardCount = 0,
    FromPosition = 1,
    ToPosition = 2,
    Positions = 3,
    By = 4,
    LessThan = 5,
    GreaterThan = 6,
    EqualTo = 7,
    NotEqualTo = 8,
    PositionsRelation = 9,
    ScoreMode = 10,
    TriggerBehavior = 11,
    Filter = 12,
    Condition = 13,
    PlayerA = 14,
    PlayerB = 15,
    Aggregate = 16,
    Player = 17,
    Players = 18,
    Variable = 19,
    Team = 20,
    SeatChange = 48,

    /// <summary>v0.60: which timer's end.</summary>
    Timer = 70,

    /// <summary>v0.60: how much time a timer has left, in seconds or percent (TimeUnit).</summary>
    TimeLeft = 87,
    TimeUnit = 88,
}

public enum ActionParameterEnum
{
    CardCount = 0,
    FromPosition = 1,
    ToPosition = 2,
    ShuffleCount = 3,
    Visibility = 4,
    AtPositions = 5,
    AllCards = 6,
    FromPositions = 7,
    ToPositions = 8,
    Value = 9,
    Players = 10,
    VisibleTo = 11,
    Variable = 12,
    Teams = 13,
    Order = 14,
    Operation = 15,
    Player = 16,
    VisibleToTeams = 17,
    Title = 18,
    Style = 19,
    Seconds = 20,
    Card = 21,
    Leave = 22,
    Which = 23,
    By = 24,
    ThenBy = 25,
    Direction = 26,
    Question = 27,
    Default = 28,
    AnsweredBy = 29,
    Speaker = 30,

    // v0.56: how a step's cards leave, travel and land (Engine/Looks/MoveLooks); looks only
    Leaves = 31,
    Travels = 32,
    Lands = 33,

    /// <summary>Swap Cards: the two sides.</summary>
    First = 34,
    Second = 35,

    /// <summary>Change Visibility: whether the others see that somebody looked.</summary>
    OthersNotice = 36,

    /// <summary>A hand move dropped at a chosen place (0 = the top); set by the hand move itself, like Card.</summary>
    Place = 37,

    // v0.57: a message's and a sound step's own color, icon and sound
    Color = 40,
    Icon = 41,
    Sound = 42,

    // v0.58: who won, on End Game (only one of the three)
    Winners = 45,
    WinningTeams = 46,
    NoWinner = 47,

    // v0.59: effects (Engine/Effects; its numbers: 50 to 69), beside Color and Sound above
    Effect = 50,
    EffectFrom = 51,
    Ends = 52,
    EffectText = 53,
    Speed = 54,
    Animation = 55,
    Targets = 56,

    /// <summary>v0.59: Ask: the cards one is to be chosen from.</summary>
    Cards = 58,

    /// <summary>v0.59: End Game: what fills the screen at the end.</summary>
    Ending = 59,

    /// <summary>v0.59: Ask: the question has a Back button.</summary>
    Back = 60,

    // v0.60: timers and votes
    Timer = 70,
    TimerChange = 71,

    /// <summary>Ask, Call a Vote: the timer that limits the question.</summary>
    TimeLimit = 72,
    Passes = 73,
    CallerSaysYes = 74,
    NoAnswer = 75,
    SayResult = 76,
    ShowVotes = 77,
    Tie = 78,

    /// <summary>Call a Vote: yes or no, own choices, or a player.</summary>
    VoteOn = 79,

    /// <summary>Call a Vote: the choices or players nobody can vote for.</summary>
    LeaveOut = 80,

    /// <summary>v0.61: how a step's cards move, turn, swap, ... (Engine/Looks/MoveLooks): as the game, normal, fast, glow, none. Looks only.</summary>
    CardAnimation = 90,
}