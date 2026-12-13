namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// One thing a game told its host while it was played (v0.43, see Room.Notes). <paramref name="Check"/>: a rule
/// that probably doesn't do what was meant (the game went on as written); otherwise something broke and was skipped.
/// </summary>
public sealed record GameNote(string Text, bool Check);
