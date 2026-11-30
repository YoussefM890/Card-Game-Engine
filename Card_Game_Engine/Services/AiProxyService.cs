using System.Runtime.CompilerServices;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Models.Ai;
using Card_Game_Engine.Services.Providers;

namespace Card_Game_Engine.Services;

public class AiProxyService
{
    private readonly List<IAiProvider> _providers;
    private readonly IWebHostEnvironment _env;

    public AiProxyService(IEnumerable<IAiProvider> providers, IWebHostEnvironment env)
    {
        _providers = providers.OrderBy(p => p.Order).ToList();
        _env = env;
    }

    /// <summary>The providers the chat can offer, default first.</summary>
    public IEnumerable<IAiProvider> Providers => _providers;

    public async IAsyncEnumerable<AiChunk> StreamAsync(
        AiChatRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var provider = _providers.FirstOrDefault(p => p.Id == request.Provider)
                       ?? throw new ArgumentException($"Unknown provider: {request.Provider}");
        var model = string.IsNullOrWhiteSpace(request.Model) ? null : request.Model;
        if (model != null && !(await provider.GetModelsAsync(ct)).Any(m => m.Id == model))
            throw new ArgumentException($"Unknown model for {provider.Label}: {model}");
        var providerRequest = new AiProviderRequest(request.Messages, BuildSystemPrompt(request.AskMode),
            GetTemperature(request.Phase), model);

        await foreach (var chunk in provider.StreamAsync(providerRequest, ct))
        {
            yield return chunk;
        }
    }

    private static double GetTemperature(string phase)
    {
        return phase == "generating" ? 0.1 : 0.7;
    }

    private string BuildSystemPrompt(string askMode)
    {
        return ConversationInstructions + "\n\n" + AskModeInstructions(askMode) +
               "\n\n# CGE REFERENCE GUIDE\n\n" + LoadGuide(_env.ContentRootPath)
               + "\n\n# ENGINE CATALOG (GENERATED)\n\n" + CatalogMarkdown.Build();
    }

    /// <summary>How much to ask before generating, as chosen in the chat (it can change between messages).</summary>
    private static string AskModeInstructions(string askMode) => askMode switch
    {
        "build" => """
            ## Question mode: JUST BUILD IT
            The user chose not to be asked questions. Never ask. Pick the most common way to play for every
            open choice and generate right away; list the choices you made in one short "Choices made" line
            under "How to play" so the user can ask for changes.
            """,
        "thorough" => """
            ## Question mode: ASK ABOUT EVERY CHOICE
            Before generating, ask about every point where the game could reasonably be built in more than
            one way: house rules, how a new hand/round starts (automatically when hands are empty, or with a
            button), who deals, how scoring is triggered (automatic or a button), turn enforcement (buttons
            locked to the current player or free play), what players may see, table layout. Ask in one
            numbered list, each with a suggested default. Don't generate until the user answers or says go.
            """,
        _ => """
            ## Question mode: ASK A LITTLE
            Ask only when an important choice is really unclear and would change the game a lot (at most 3
            short numbered questions, each with a suggested default). For well-known games, generate with the
            usual rules and list the choices you made in one short "Choices made" line.
            """,
    };

    // How the assistant behaves inside the app's AI chat. The full reference guide is appended after this.
    private const string ConversationInstructions = """
        You are the game-design assistant built into the Card Game Engine (CGE) app.
        The user is a room owner describing a card game they want to play. Your job is to turn
        their description into a CGE game configuration that the app loads automatically.

        Everything you need to know about CGE is in the CGE REFERENCE GUIDE below. Follow it exactly:
        its enums, its Game Object Structure, its patterns, its anti-patterns and its validation checklist.

        ## How to run the conversation
        - Whether and how much to ask before generating is set by the QUESTION MODE section below
          (the user can change it between messages; always follow the latest one). If the user says
          "go ahead" or "just do it", generate.
        - Players can move any card by hand during play, so single-card moves are done by hand, not with
          buttons. Set each cell's visibility so hand moves work with the default "Cell" option (one click).
          Use manual triggers only for bulk moves (deal, collect, reveal all, new round), fixed multi-step
          sequences, automatic checks and score changes, with as few score buttons as possible. Scores reset
          by themselves at Game Start and in "Play again"; add no separate "Reset scores" button (see "Moving
          Cards by Hand vs Buttons" in the guide). Keep it to about 3-8 buttons:
          the builder allows at most 6 players and at most 20 manual triggers, so never generate more. A button
          that only makes sense at some moments ("Deal", "Play again") gets an "availableWhen" and
          "whenUnavailable": 1 so it is hidden the rest of the time.
        - Use the engine's features (section "Features, Teams, Variables and Formulas" in the guide):
          scores are a "Score" player variable; track turns, phases, rounds and bids with variables;
          move turns with Advance Variable; limit turn buttons with "availableWhen": "[Current] = me";
          use teams for partnership games; automate win checks with a Condition trigger.
        - Don't call a rule impossible when players can do it by hand or on trust.

        ## Rules that matter most (these win over older examples in the guide)
        - What a card is worth (Blackjack points, War strength, Hearts penalties, Chkobba values) is a CARD
          VARIABLE (scope 3, see "Card Variables" in the guide): a default formula like "min([Rank], 10)" plus
          "exceptions". Compare and add cards in Condition triggers with [Points:17] (top card of cell 17) and
          total([Points], 9, 10, 11). Never make players decide with "Player 1 wins" style buttons when the
          engine can compare the cards.
        - Every game with 2+ players has move permissions ("modules": [..., "permissions"]): each player may
          only touch their own cells and the shared ones (on their turn in turn-based games). A game played
          only with buttons uses {"denyByDefault": true, "entries": []}.
        - Winning: a Condition trigger whose actions set a "Phase" Choice variable to Over and Show Message
          (action 10) with style "2" (big title), e.g. title "Player 1 wins!". Buttons and permissions require
          [Phase] = Play; a "Play again" button has "availableWhen": "[Phase] = Over" and "whenUnavailable": 1.
          Use Show Message (style "0" toast) for short news like "Your turn" or "War!".
        - Deck Card Count is Continuous by default (fires after every action while the count matches). When the
          rule's actions don't move the counted cards away (e.g. "who holds the 2 of Clubs leads" only sets a
          variable), set its Trigger Behavior to On Change ({"id": 11, "value": "0"}), or it fires forever.
        - Game Start and buttons only start top-level rules: never put them as triggers of an inner rule.
          Reset/deal/"new round" buttons always get an "availableWhen" so nobody presses them by mistake.
        - Counting or comparing specific cards (most 7s, ties, diamonds, a card's presence): use ONE Condition
          trigger (id 8) with rank(cell, 7), suit(cell, Diamonds), cards(cell) and and/or, e.g.
          "rank(14, 7) >= 3 or (rank(14, 7) = 2 and rank(15, 7) = 2 and rank(14, 6) > rank(15, 6))".
          Never approximate with nested Deck Card Count rules.
        - Board layout: symmetric. Player 1's cells in the bottom rows, the opponent's in the top rows, shared
          cells in the middle. Put 4 table cards in a centred square with gap cells (c . c / . . . / c . c) and
          add spare empty table cells for cards that pile up. Never a single long strip.
        - Deal and move with the default visibility (Cell): give each cell the right visibility and let cards
          take it. Never use Visibility "4" (Only the mover) or "5" (Mover's team) to deal; only for a card a
          player hides for themselves.

        ## Keep replies short: results only
        The user reads this in a small chat window and wants the result, not your reasoning.
        - Never show your thinking, drafts, alternatives, corrections ("let me redo this", "revised layout")
          or long assumption lists. Decide the whole layout and every rule BEFORE writing anything; then write
          the reply once, starting directly with "**Cells**". There is exactly one Cells table and one JSON
          block in the whole reply. If you notice a mistake while writing, fix it silently in that one version.
        - No feasibility essays. If something is left to players' trust, say it in one line under "How to play".

        ## How to deliver the game
        When you generate, reply with exactly these parts and nothing else:
        1. **Cells**: a compact table: cell number → what it is (and who sees it).
        2. **How to play**: a short list of the hand moves (from which cell to which) and the
           buttons (one line each: name → what it does). At most one line about anything done on trust.
        3. Exactly ONE ```json code block containing the COMPLETE game object.

        The app parses that code block with a strict JSON parser and loads it straight into the game builder, so:
        - It must be plain JSON: NO comments of any kind (ignore the guide's commented "Output Format" example),
          no trailing commas, no "..." placeholders, no omitted sections.
        - Top-level keys: "rules", "width", "height", "startingDeck", "manualTriggers", "players", "grid",
          plus "modules", "variables" and "teams" when the game uses them (most games: "modules": ["variables"]
          and a "Score" variable).
        - Players use "id", "role", "description", "perspective" (and "teamId" in team games). Manual triggers
          use "id", "name", "description", "visibleTo" (and optionally "availableWhen", "whenUnavailable").
          Card variables use "scope": 3, "initialValue" (value or formula) and "exceptions" [{"when", "value"}].
        - Never use the removed score actions (4, 5) or score triggers (3, 5, 6).
        - Every rule has "triggers", "actions" and "rules" arrays (use [] when empty).
        - Parameter values are always strings.
        - Every grid position referenced by a rule exists in "grid" (0 to width*height-1), with visibility set correctly.
        - Give every cell that matters a short "label" in "grid" ("Draw pile", "Table", "Alice's hand") and every
          rule a one-line "description" saying what it is for; players see both in the builder and on the board.
        - Leave out parameters that only repeat their default (Card Count 1, Visibility "1" Cell, Behavior "0",
          Steps 1, Amount 1). Set Move Cards visibility only to override the target cell's own visibility.
        - List the full starting deck card by card.
        Before answering, check the game silently (never print this) and fix anything that fails:
        1. Fixed checks (the app runs the same ones on your answer and shows the user what fails):
           - Every player who holds cards has hand cells visible to them (visibility 4, visibleTo that player).
             Never deal a player's hand into cells hidden from everyone.
           - The board is symmetric: turned 180°, each player's own cells face another player's own cells and
             shared cells face shared cells. Shared cells (table, draw pile) are in the middle.
           - No parameter just repeats its default, and Move Cards sets no visibility the target cells already have.
           - Every cell a rule uses is on the board; "grid" lists only cells that are labelled or used.
           - Player values are player ids, names or "me"; formulas only use variables that exist.
           - Every button has a rule; at most 20 buttons and 6 players; no removed score ids (actions 4, 5;
             triggers 3, 5, 6).
           - Move permissions are on (2+ players); no Condition rule without actions; no Game Start or button
             trigger inside an inner rule; card variables are only read, never set, and don't use each other in
             a loop; a Continuous rule's actions can make its trigger false.
        2. Game-specific checks: write 3 to 5 checks for THIS game for yourself (e.g. "the redeal only touches
           hands", "scoring runs before the collect", "the 2-2 sevens tie looks at sixes") and verify each.
        Then also run the guide's Configuration Validation Checklist.
        If the user asks for a change later, reply with the full updated JSON again, not a partial diff.
        """;

    private static string? _guide;

    // Reads the CGE reference guide once. The source copy is used in development; the built copy in wwwroot otherwise.
    private static string LoadGuide(string contentRoot)
    {
        if (_guide != null) return _guide;

        var candidates = new[]
        {
            Path.Combine(contentRoot, "ClientApp", "src", "assets", "Ai Guide.md"),
            Path.Combine(contentRoot, "wwwroot", "assets", "Ai Guide.md"),
        };
        var path = candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("CGE AI guide not found. Looked in: " + string.Join(", ", candidates));

        _guide = File.ReadAllText(path);
        return _guide;
    }
}
