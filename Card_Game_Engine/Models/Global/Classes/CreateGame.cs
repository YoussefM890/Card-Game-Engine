using Card_Game_Engine.Models.Global.Classes;
using CreateNamespace = Card_Game_Engine.Models.CreateGame.Classes;

public class CreateGame
{
    public List<Rule> Rules { get; set; } = new();
    public List<CreateNamespace.Card> StartingDeck { get; set; } = new();
    public int StartingPosition { get; set; } = 0;
    public Dictionary<int, CreateNamespace.GridItem> Grid { get; set; } = new();
    public int Width { get; set; }
    public int Height { get; set; }
    public List<CreateNamespace.ManualTrigger> ManualTriggers { get; set; } = new();
    public List<Player> Players { get; set; } = new();

    /// <summary>Feature module keys the game switches on (see EngineModules). Core is always on.</summary>
    public List<string>? Modules { get; set; }

    /// <summary>Creator-made teams (teams module). Players join one through their TeamId.</summary>
    public List<Team>? Teams { get; set; }

    /// <summary>Game variables (variables module).</summary>
    public List<Card_Game_Engine.Engine.Variables.VariableDefinition>? Variables { get; set; }

    /// <summary>
    /// Tables of the game's own (v0.45): rows that tie things together, read in formulas like the per-player
    /// variables ([Hand:me]) and walked by "for each row". See Engine/Tables.
    /// </summary>
    public List<Card_Game_Engine.Engine.Tables.GameTable>? Tables { get; set; }

    /// <summary>v0.60: the game's timers, that rules start, pause and stop. See Engine/Timers.</summary>
    public List<Card_Game_Engine.Engine.Timers.TimerDefinition>? Timers { get; set; }

    /// <summary>
    /// Functions of the game's own (v0.47): a question written once and asked in any formula, with typed inputs
    /// and a typed answer. See Engine/Expressions/GameFunction.
    /// </summary>
    public List<Card_Game_Engine.Engine.Expressions.GameFunction>? Functions { get; set; }

    /// <summary>The game's changes to the default card variables Rank, Suit and Color; null = the standard deck's.</summary>
    public Card_Game_Engine.Engine.Variables.CardColumnSettings? CardColumns { get; set; }

    /// <summary>Who may move cards by hand, where and when (permissions module).</summary>
    public Card_Game_Engine.Engine.Permissions.MovePermissionSettings? Permissions { get; set; }

    /// <summary>The game's name, shown in the builder and on the table.</summary>
    public string? Name { get; set; }

    /// <summary>What the game is, in two or three sentences (v0.54: read here; before, only the builder kept it).</summary>
    public string? Description { get; set; }

    /// <summary>
    /// v0.54: how to play, the rules as the game has them, for someone who joins and never saw it. Plain text: lines,
    /// "- " for a list, **bold** (shared/functions/rules-text.ts). Never part of the rules themselves.
    /// </summary>
    public string? HowToPlay { get; set; }

    /// <summary>How the game looks by default (cosmetic only; players may pick their own look).</summary>
    public Card_Game_Engine.Engine.Appearance.GameAppearance? Appearance { get; set; }

    /// <summary>How the table is sized on screen (outer ring, fill the table); null = as before v0.39.</summary>
    public Card_Game_Engine.Engine.Appearance.BoardSettings? Board { get; set; }

    /// <summary>The game's own card pictures (a deck card shows one with face "pic:id"). Never part of the rules.</summary>
    public Card_Game_Engine.Engine.Appearance.GamePictures? Pictures { get; set; }

    /// <summary>
    /// v0.57: the game's own files by id: table pictures, sounds, music (see Engine/Files). What they are, never their
    /// bytes. The look and the rules name one by its id. Never part of the rules.
    /// </summary>
    public Dictionary<string, Card_Game_Engine.Engine.Files.GameFile>? Files { get; set; }

    /// <summary>v0.59: the game's own effects by id: Fireball is a projectile with a color, a sound and words (Engine/Effects). Looks only.</summary>
    public Dictionary<string, Card_Game_Engine.Engine.Effects.GameEffect>? Effects { get; set; }

    /// <summary>v0.55: the values drawn on the cards (see Engine/CardShows). Never part of the rules.</summary>
    public List<Card_Game_Engine.Engine.CardShows.CardShow>? CardShows { get; set; }

    /// <summary>Anyone may take back their last move or button press, with everything it set off.</summary>
    public bool AllowUndo { get; set; }

    /// <summary>
    /// v0.58: what counts in this game, for bots that think ahead: a formula worth a number to a player (me), the
    /// higher the better ("me.Score", "0 - cards(me.Hand)"). They play for winning; this tells them how well a game
    /// stands that is too long to think through to its end. Not set: they find out by practising. In the file one line
    /// is a text, followed exactly; several are a list of what matters, and practice finds how much each line counts.
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Engine.Bots.WhatCountsConverter))]
    public List<string>? BotGoal { get; set; }

    /// <summary>v0.58: people who join choose their own seat, also one a bot plays (the host can change it in the lobby).</summary>
    public bool PlayersChooseSeats { get; set; }

    /// <summary>
    /// Checks for Simulate, written by whoever tests the game (Always, Never, Sometimes, At the end, Measure). The
    /// engine ignores them while playing.
    /// </summary>
    public List<Card_Game_Engine.Engine.Simulation.GameTest>? Tests { get; set; }

    /// <summary>
    /// Other ways to play this game (v0.43): each holds only what differs from the game itself (see
    /// Engine/Variants/VariantMerge). A room plays the game with one variant laid over it, or none.
    /// </summary>
    public List<Card_Game_Engine.Engine.Variants.GameVariant>? Variants { get; set; }

    /// <summary>v0.53 (n-mark-warning-safe): the checker's suspicions the person marked as safe, by their words.</summary>
    public List<string>? SafeChecks { get; set; }

    /// <summary>What the choice between variants is called in the lobby ("Players", "Rules"). Default "Variant".</summary>
    public string? VariantsLabel { get; set; }

    /// <summary>What the game itself is called among its variants ("2 players", "Classic"). Default "Standard".</summary>
    public string? BaseName { get; set; }
}