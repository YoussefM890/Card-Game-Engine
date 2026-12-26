using System.Runtime.CompilerServices;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// v0.58: finding a game's variables and a variable's choices by name without going through all of them each time:
/// formulas ask thousands of times a second while bots play pretend games. The lists don't change while a game is
/// played; one that did (another length, another name) is read through as before.
/// </summary>
public static class VariableLookup
{
    private static readonly ConditionalWeakTable<List<VariableDefinition>, Dictionary<string, VariableDefinition>> Variables = new();
    private static readonly ConditionalWeakTable<List<VariableOption>, Choices> ChoicesOf = new();

    /// <summary>The first variable with this name (letters big or small, spaces around it left out).</summary>
    public static VariableDefinition? Find(List<VariableDefinition> variables, string name)
    {
        var byName = Variables.GetValue(variables, list =>
        {
            var names = new Dictionary<string, VariableDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in list) names.TryAdd(v.Name.Trim(), v);
            return names;
        });
        if (byName.TryGetValue(name, out var found) && Named(found) && variables.Contains(found)) return found;
        return variables.FirstOrDefault(Named);

        bool Named(VariableDefinition v) => string.Equals(v.Name.Trim(), name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The choices of an Enum variable, by name and by id.</summary>
    public static Choices Of(VariableDefinition def)
    {
        var known = ChoicesOf.GetValue(def.Options, options => new Choices(options));
        return known.Count == def.Options.Count ? known : new Choices(def.Options);
    }

    public sealed class Choices
    {
        private readonly List<VariableOption> _options;
        private readonly Dictionary<string, int> _byName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _byId = new();
        private readonly string[] _ids;

        public Choices(List<VariableOption> options)
        {
            _options = options;
            _ids = options.Select(o => o.Id.ToString()).ToArray();
            for (var i = 0; i < options.Count; i++)
            {
                _byName.TryAdd(options[i].Name ?? "", i);
                _byId.TryAdd(_ids[i], i);
            }
        }

        public int Count => _ids.Length;

        /// <summary>The id a written choice stands for: its name first, then a stored id (null: neither).</summary>
        public string? IdOf(string text) =>
            _byName.TryGetValue(text, out var i) && string.Equals(_options[i].Name, text, StringComparison.OrdinalIgnoreCase) ? _ids[i]
            : _byId.ContainsKey(text) ? text
            : null;

        /// <summary>A choice's place in the list (-1: not one of them).</summary>
        public int IndexOf(string id) => _byId.GetValueOrDefault(id, -1);
    }
}
