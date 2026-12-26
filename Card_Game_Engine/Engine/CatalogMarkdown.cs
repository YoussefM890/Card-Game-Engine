using System.Text;

namespace Card_Game_Engine.Engine;

/// <summary>
/// Writes the engine catalog as Markdown for the AI system prompt, so the AI always sees exactly the
/// triggers, actions and parameters the builder offers.
/// </summary>
public static class CatalogMarkdown
{
    private static string? _cached;

    public static string Build() => _cached ??= Render(EngineRegistry.Catalog);

    private static string Render(EngineCatalog catalog)
    {
        var sb = new StringBuilder();
        sb.AppendLine("This list is generated from the engine itself and is the authority on ids and parameters.");
        sb.AppendLine("If it disagrees with the guide's enum tables, trust this list.");
        sb.AppendLine("Parameter values are strings; Positions and MultiSelect values are comma-separated ids.");
        sb.AppendLine();

        sb.AppendLine("## Modules");
        sb.AppendLine("Every trigger and action belongs to a module. A game lists the modules it uses in a top-level");
        sb.AppendLine("\"modules\" array of keys, e.g. \"modules\": [\"variables\"]. Core is always on and is not listed.");
        sb.AppendLine("Only list modules the game really needs; the builder hides the others from the creator.");
        foreach (var m in catalog.Modules)
        {
            var state = m.AlwaysOn ? "always on" : m.DefaultEnabled ? "on by default in new games" : "off by default";
            sb.AppendLine($"- {m.Display} (key: {m.Key}, {state}): {m.Description}" +
                          (m.AiNotes != null ? $" {m.AiNotes}" : ""));
        }

        sb.AppendLine();

        var sounds = new SoundList();
        sb.AppendLine("## Triggers");
        foreach (var t in catalog.Triggers)
        {
            var kind = t.Kind == TriggerKindEnum.Event ? "event, fired by name" : "condition, checked after every action";
            WriteElement(sb, t, kind, sounds);
        }

        sb.AppendLine("Manual triggers (the game's buttons) use negative ids and are fired only by players.");
        sb.AppendLine();

        sb.AppendLine("## Actions");
        foreach (var a in catalog.Actions)
            WriteElement(sb, a, null, sounds);

        return sb.ToString();
    }

    /// <summary>The app's sounds, listed at the first step that takes one; the others point there.</summary>
    private sealed class SoundList
    {
        private string? _at;

        public string At(ElementDefinition step)
        {
            if (_at != null) return $"The app's sounds: as listed at {_at}.";
            _at = step.Display;
            return $"The app's sounds: {string.Join(", ", Appearance.SoundCatalog.All.Select(s => s.Id))}.";
        }
    }

    private static void WriteElement(StringBuilder sb, ElementDefinition e, string? note, SoundList sounds)
    {
        sb.Append($"### {e.Display} (id: {e.Id}, key: {e.Key}, module: {e.Module}");
        if (note != null) sb.Append($", {note}");
        sb.AppendLine(")");
        if (e.Description != null) sb.AppendLine(e.Description);

        if (e.Parameters.Count == 0)
        {
            sb.AppendLine("No parameters.");
            sb.AppendLine();
            return;
        }

        foreach (var p in e.Parameters)
        {
            sb.Append($"- {p.Display} (id: {p.Id}, {p.Type}");
            if (p.Default != null) sb.Append($", default {p.Default}");
            sb.Append(')');
            if (p.Description != null) sb.Append($": {p.Description}");
            if (p.OptionSource == OptionSources.Players) sb.Append(" Values: player ids.");
            if (p.OptionSource == OptionSources.PlayersOrMe) sb.Append(" Values: player ids or me.");
            if (p.Options.Count > 0)
                sb.Append(" Options: " + string.Join(", ", p.Options.Select(o => $"{o.Value} = {o.Display}")) + ".");
            if (p.WhenLeftOut != null) sb.Append($" Left out: {p.WhenLeftOut.ToLowerInvariant()}.");
            if (p.Picker == ParameterPickers.Icon) sb.Append($" Icons: {string.Join(", ", CardShows.CardShowNames.Figures.Keys)}.");
            if (p.Picker == ParameterPickers.Sound) sb.Append($" {sounds.At(e)}");
            if (p.Picker is ParameterPickers.Effect or ParameterPickers.Animation)
                sb.Append($" Effects: {string.Join(", ", Effects.EffectCatalog.All.Where(e => e.OnValue || p.Picker == ParameterPickers.Animation).Select(e => $"{e.Id} ({e.Text.ToLowerInvariant()})"))}.");
            if (p.CannotBeUsedWith.Count > 0)
            {
                var names = p.CannotBeUsedWith
                    .Select(id => e.Parameters.FirstOrDefault(x => x.Id == id)?.Display ?? $"id {id}");
                sb.Append(" Not together with: " + string.Join(", ", names) + ".");
            }

            sb.AppendLine();
        }

        sb.AppendLine();
    }
}
