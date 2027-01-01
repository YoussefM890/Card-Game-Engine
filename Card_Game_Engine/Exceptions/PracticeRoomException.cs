namespace Card_Game_Engine.Exceptions;

/// <summary>v0.63: somebody wants to join a room to practise in, which has a place for its owner only.</summary>
public class PracticeRoomException() : Exception("This is a practice table with Sam. Ask your friend to start a normal game.");
