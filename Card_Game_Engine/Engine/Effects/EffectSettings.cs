using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Effects;

/// <summary>What a step changed: a card's value, or (without a card) a value of its owner.</summary>
public readonly record struct Changed(Card? Card, int Cell, int Owner, string Before, string After);

/// <summary>
/// v0.59: the settings that give a step an effect, and playing it. Looks only: an effect that can't be worked out is left
/// out and the host is told; the step does what it does all the same.
/// </summary>
public static class EffectSettings
{
    /// <summary>The settings of a step that changes a value: its effect, one row of its Looks each.</summary>
    public static IEnumerable<ParameterDefinition> OnValue()
    {
        yield return new()
        {
            Id = (int)P.Effect, Key = "effect", Display = "Effect", Picker = ParameterPickers.Effect, Look = true, WhenLeftOut = "No effect",
            Description = "What the change looks like: attack, hit, projectile, area, heal or one made for this game, or a formula giving one. " +
                          "The number changes at the moment of contact. Looks only: the rules don't change.",
        };
        foreach (var setting in Shared(look: true)) yield return setting;
    }

    /// <summary>The settings every effect has, on a step of its own (Show Animation) or as the look of another.</summary>
    public static IEnumerable<ParameterDefinition> Shared(bool look) => new ParameterDefinition[]
    {
        new()
        {
            Id = (int)P.EffectFrom, Key = "attacker", Display = look ? "From" : "From (default is nowhere)", Type = ParameterTypeEnum.Positions, TakesPlayers = true, Look = look, OfEffect = look,
            Description = "The card it comes from (attack, projectile, arrow): a Cards variable such as game.Attacker, moved, a cell or a player.",
        },
        new()
        {
            Id = (int)P.Ends, Key = "ends", Display = "Ends", Picker = ParameterPickers.Ends, Look = true, OfEffect = true, WhenLeftOut = "It hits",
            Description = "How an attack or a projectile ends: hits, blocked or stopped, or a formula giving one. Looks only: " +
                          "a blocked attack still changes the number unless the step adds 0.",
        },
        new()
        {
            Id = (int)P.EffectText, Key = "effectText", Display = "Words", Holds = ParameterHoldsEnum.Message, Look = true, OfEffect = true,
            WhenLeftOut = "How much it changed, where nothing else shows it",
            Description = "What is read at the contact, like Blocked or {amount}. {formula} parts are worked out, {amount} is how much the value changed. none: no words.",
        },
        new()
        {
            Id = (int)P.Color, Key = "color", Picker = ParameterPickers.Color, Display = "Color", Look = true, OfEffect = true, WhenLeftOut = "The effect's own color",
            Description = "The effect's color, like #4aa3ff, or a formula giving one.",
        },
        PlaySoundAction.SoundParameter("Sound", "What is heard at the contact: one of the game's own sounds, one of the app's, none, or a formula giving one.",
            "The effect's own sound") with { OfEffect = true },
        new()
        {
            Id = (int)P.Speed, Key = "speed", Display = "Speed", Type = ParameterTypeEnum.Select, Default = "normal", Look = true, OfEffect = true,
            Description = "How long it takes.",
            Options = new() { new("slow", "Slow", "More than half as long again"), new("normal", "Normal", "As long as usual"), new("fast", "Fast", "A little more than half as long") },
        },
    };

    /// <summary>The step's effect setting as written, null when it has none (the usual step: nothing more is asked).</summary>
    private static string? Written(Action action, P setting) =>
        RetrievalUtils.GetStringParameterValue(action.Parameters, setting)?.Trim() is { Length: > 0 } text ? text : null;

    /// <summary>
    /// Whether a step that changes a value shows an effect somebody sees. Only then does it read the values as they were: a try
    /// (SecretWatch) takes every reading of a value as something the game hangs on.
    /// </summary>
    public static bool Plays(Action action, Room room) => !room.IsPretend && Written(action, P.Effect) != null;

    /// <summary>Plays the effect of a step that changed values, if it has one.</summary>
    public static void Play(Action action, ActionContext context, VariableDefinition def, string label, IReadOnlyList<Changed> changed)
    {
        var room = context.Room;
        if (changed.Count == 0 || !Plays(action, room)) return;
        var formulas = VariableActionParams.Formulas(context);
        Try(room, label, () =>
        {
            var told = EffectSpots.IsTold(Written(action, P.AtPositions), Written(action, P.Which));
            var look = Look.Of(action, P.Effect, formulas, label);
            if (look == null) return;
            var targets = changed.SelectMany(one =>
            {
                var usual = look.Text == null && Unseen(room, def, one.Card);
                var tells = usual || look.TellsAmount;
                var words = usual ? Amount(def, one, room) : look.Words(one.Card is { } card ? ChosenCards.About(card, one.Cell, formulas, formulas.Me).Drawing() : formulas.ForOwner(def, one.Owner),
                    () => Amount(def, one, room) ?? "0");
                (VariableDefinition, int)? only = tells ? (def, one.Owner) : null;
                return On(one, def, room, told).Select(on => on with { Text = words, TextOf = only });
            }).ToList();
            Add(room, look, action, formulas, label, targets);
        });
    }

    /// <summary>Plays the animation of a step of its own on what it names.</summary>
    public static void Show(Action action, ActionContext context, string label)
    {
        var room = context.Room;
        if (room.IsPretend) return;
        var formulas = VariableActionParams.Formulas(context);
        if (Look.Of(action, P.Animation, formulas, label) is not { } look) return;
        var targets = EffectSpots.Read(Written(action, P.Targets), formulas, formulas.Me, $"{label}: On").Select(on => on with
        {
            Text = look.Words(on.CardId is { } id ? ChosenCards.About(room.Grid[on.Cell!.Value].Cards.First(c => c.Id == id), on.Cell!.Value, formulas, formulas.Me).Drawing() : formulas, () => ""),
        }).ToList();
        if (look.Kind.Id == EffectCatalog.InFront) targets = Faces(action, context, targets, look.Text?.Contains('{') == true);
        // (nothing there right now: a card that already left. The table's own shaking needs no target)
        if (targets.Count == 0 && look.Kind.Id != EffectCatalog.ScreenShake) return;
        Add(room, look, action, formulas, label, targets);
    }

    /// <summary>
    /// The cards that come up in front, with their faces for those who get to see them: a cell means the cards it shows.
    /// Who is shown a card knows it from then on (the bots too).
    /// </summary>
    private static List<EffectOn> Faces(Action action, ActionContext context, List<EffectOn> targets, bool wordsTell)
    {
        var room = context.Room;
        var shown = VariableActionParams.PlayerIds(Written(action, P.VisibleTo), room, context)?.ToHashSet() ?? new();
        var all = shown.Count > 0 && room.Players.All(p => shown.Contains(p.Id));
        var found = new List<EffectOn>();
        foreach (var on in targets.Where(on => on.Cell != null))
        {
            var cell = room.Grid[on.Cell!.Value];
            var cards = on.CardId == null ? cell.Cards.Take(Cells.CellLayouts.ShownCount(cell.Layout)).ToList() : cell.Cards.Where(c => c.Id == on.CardId).ToList();
            foreach (var card in cards.Take(EffectCatalog.MostInFront - found.Count))
            {
                room.CardShows?.Refresh(card, cell);
                found.Add(EffectOn.Of(card, cell.Id, room, on.Told) with { Text = on.Text, TextWithFace = wordsTell, Face = CardTransfer.Of(card), FaceFor = shown, FaceForSpectators = all });
                room.Memory?.Learn(card.Id, shown);
            }
        }

        return found;
    }

    private static void Add(Room room, Look look, Action action, ExpressionContext formulas, string label, List<EffectOn> targets)
    {
        var from = look.Kind.From ? EffectSpots.Read(Written(action, P.EffectFrom), formulas, formulas.Me, $"{label}: From").FirstOrDefault() : null;
        // Nobody attacks (the card is gone, or nobody said who): it is struck where it lies
        var kind = look.Kind.From && from == null ? look.Kind.Id == EffectCatalog.Arrow ? EffectCatalog.Pulse : EffectCatalog.Hit : look.Kind.Id;
        room.PendingMotions.Add(new RecordedMotion
        {
            Kind = CardMotionKindEnum.Effect, Step = room.MotionStep, Part = room.MotionPart,
            Effect = new PlayedEffect(kind, from, targets, kind == look.Kind.Id ? look.Ends : EffectCatalog.Hits, look.Color, look.Sound, look.Slower),
        });
    }

    /// <summary>What an effect does wrong never stops the step.</summary>
    private static void Try(Room room, string label, System.Action play)
    {
        try
        {
            play();
        }
        catch (Exception e) when (e is ArgumentException or ExpressionException)
        {
            room.ReportRuleProblem($"{label}: its effect", e.Message);
        }
    }

    /// <summary>The places one change is seen at: its card; its player; each player of its team; the game's value itself.</summary>
    private static IEnumerable<EffectOn> On(Changed one, VariableDefinition def, Room room, bool told) => def.Scope switch
    {
        VariableScopeEnum.Card => new[] { EffectOn.Of(one.Card!, one.Cell, room, told) },
        VariableScopeEnum.Player => new[] { new EffectOn { Player = one.Owner, Variable = def.Id } },
        VariableScopeEnum.Team => room.Players.Where(p => p.TeamId == one.Owner).Select(p => new EffectOn { Player = p.Id, Variable = def.Id }),
        _ => new[] { new EffectOn { Variable = def.Id } },
    };

    /// <summary>Nothing on the table shows by itself that this value changed: a score, or a card value that isn't drawn on this card.</summary>
    private static bool Unseen(Room room, VariableDefinition def, Card? card) =>
        def.Scope != VariableScopeEnum.Card || card == null || room.CardShows?.On(card).Any(s => s.Variable?.Id == def.Id || Reads(s.Show.Value, def.Name) || s.Show.IsState && Reads(s.Show.When, def.Name)) != true;

    private static bool Reads(string? formula, string name) => // ("this.Health + drummers(this)")
        System.Text.RegularExpressions.Regex.Matches(formula ?? "", @"[\p{L}\p{N}_]+").Any(word => Names.OneName.Same(word.Value, name));

    /// <summary>How much it changed, as players read it: "-3", "+2"; for anything but a number its new value. Null: it didn't.</summary>
    private static string? Amount(VariableDefinition def, Changed one, Room room)
    {
        if (one.Before == one.After) return null;
        if (def.Type != VariableTypeEnum.Number) return VariableValues.Display(def, one.After, room.Players);
        return int.TryParse(one.Before == "" ? "0" : one.Before, out var before) && int.TryParse(one.After, out var after)
            ? (after - before).ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    /// <summary>What a step asks for, with what the maker's own effect brings along where the step says nothing.</summary>
    private sealed record Look(EffectKind Kind, string Ends, string? Color, string? Sound, string? Text, double Slower, string Label)
    {
        public static Look? Of(Action action, P which, ExpressionContext formulas, string label)
        {
            var room = formulas.Room;
            if (ShowMessageAction.Pick(Written(action, which), formulas, label, which == P.Animation ? ParameterPickers.Animation : ParameterPickers.Effect) is not { } name || name == EffectCatalog.None) return null;
            var own = GameEffects.Find(room.Effects, name)?.Effect;
            // (what a formula gave isn't told to the host: it may come from a card they don't see)
            var kind = EffectCatalog.Kind(own?.Looks ?? name) ?? throw new ArgumentException(name == Written(action, which)
                ? $"there is no effect \"{name}\"" : "its formula gives a name that no effect has");
            var ends = ShowMessageAction.Pick(Written(action, P.Ends), formulas, label, ParameterPickers.Ends);
            if (ends != null && EffectCatalog.Endings.All(e => e.Id != ends) && ends != EffectCatalog.None)
                room.ReportRuleProblem($"{label}: Ends", "it is hits, blocked or stopped");
            var color = ShowMessageAction.Pick(Written(action, P.Color) ?? own?.Color, formulas, label, ParameterPickers.Color);
            if (color != null && color != PickedValue.None && !Colors.Is(color))
                room.ReportRuleProblem($"{label}: the effect's color", "it is not a color like #c0392b");
            var sound = PlaySoundAction.Picked(Written(action, P.Sound) ?? own?.Sound, room, formulas, label);
            return new Look(kind, kind.Ends && ends is EffectCatalog.Blocked or EffectCatalog.Stopped ? ends! : EffectCatalog.Hits,
                color != null && Colors.Is(color) ? color : null, sound ?? kind.Sound, Written(action, P.EffectText) ?? own?.Text,
                EffectCatalog.Slower(Written(action, P.Speed) ?? own?.Speed), label);
        }

        /// <summary>The words say how much the value changed: only for those who may read it.</summary>
        public bool TellsAmount => Text != null && AmountWord.IsMatch(Text);

        /// <summary>The words over one target, null for none; {amount} is how much its value changed.</summary>
        public string? Words(ExpressionContext about, Func<string> amount)
        {
            if (Text == null || Text == PickedValue.None) return null;
            var text = AmountWord.Replace(Text, _ => amount());
            return ShowMessageAction.Fill(text, about, Label).Trim() is { Length: > 0 } words ? words : null;
        }
    }

    /// <summary>{amount} in an effect's words.</summary>
    public static readonly System.Text.RegularExpressions.Regex AmountWord = new(@"\{\s*amount\s*\}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}
