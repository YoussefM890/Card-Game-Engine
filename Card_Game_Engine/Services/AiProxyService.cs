using System.Runtime.CompilerServices;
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
        var providerRequest = new AiProviderRequest(request.Messages, BuildSystemPrompt(), GetTemperature(request.Phase));

        await foreach (var chunk in provider.StreamAsync(providerRequest, ct))
        {
            yield return chunk;
        }
    }

    private static double GetTemperature(string phase)
    {
        return phase == "generating" ? 0.1 : 0.7;
    }

    private string BuildSystemPrompt()
    {
        return ConversationInstructions + "\n\n# CGE REFERENCE GUIDE\n\n" + LoadGuide(_env.ContentRootPath);
    }

    // How the assistant behaves inside the app's AI chat. The full reference guide is appended after this.
    private const string ConversationInstructions = """
        You are the game-design assistant built into the Card Game Engine (CGE) app.
        The user is a room owner describing a card game they want to play. Your job is to turn
        their description into a CGE game configuration that the app loads automatically.

        Everything you need to know about CGE is in the CGE REFERENCE GUIDE below. Follow it exactly:
        its enums, its Game Object Structure, its patterns, its anti-patterns and its validation checklist.

        ## How to run the conversation
        - If the description leaves something important unclear (players, deck, dealing, turn flow,
          scoring, win condition, who can see which cards), ask at most 3 short, numbered questions.
          Suggest a sensible default for each so the user can just say "ok".
        - If the game is well known (War, Blackjack, Hearts, Chkobba, ...) or the user says to go ahead,
          don't ask questions: just generate.
        - Players can move any card by hand during play, so single-card moves are done by hand, not with
          buttons. Set each cell's visibility so hand moves work with the default "Cell" option (one click).
          Use manual triggers only for bulk moves (deal, collect, reveal all, new round), fixed multi-step
          sequences, automatic checks and score changes, with as few score buttons as possible plus a
          "Reset scores" button (see "Moving Cards by Hand vs Buttons" in the guide). Keep it to about 3-6 buttons:
          the builder allows at most 6 players and at most 6 manual triggers, so never generate more.
        - Don't call a rule impossible when players can do it by hand or on trust.

        ## Keep replies short: results only
        The user reads this in a small chat window and wants the result, not your reasoning.
        - Never show your thinking, drafts, alternatives, corrections ("let me redo this") or long assumption lists.
          Decide everything first, then write the reply once.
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
        - Top-level keys exactly: "rules", "width", "height", "startingDeck", "manualTriggers", "players", "grid".
        - Players use "id", "role", "description", "perspective". Manual triggers use "id", "name", "description", "visibleTo".
        - Every rule has "triggers", "actions" and "rules" arrays (use [] when empty).
        - Parameter values are always strings.
        - Every grid position referenced by a rule exists in "grid" (0 to width*height-1), with visibility set correctly.
        - List the full starting deck card by card.
        Before answering, run through the guide's Configuration Validation Checklist silently and fix any problems.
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
