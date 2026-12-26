using System.Reflection;
using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine;

/// <summary>A trigger type: its definition and how to check it. Implementations are found automatically.</summary>
public interface ITriggerHandler
{
    TriggerDefinition Definition { get; }

    /// <summary>True when the trigger matches. Event triggers return false (they are fired by name).</summary>
    bool IsSatisfied(Trigger trigger, TriggerContext context);
}

/// <summary>An action type: its definition and how to run it. Implementations are found automatically.</summary>
public interface IActionHandler
{
    ActionDefinition Definition { get; }
    void Execute(Action action, ActionContext context);
}

/// <summary>The engine catalog sent to the builder (GET api/catalog) and summarized for the AI.</summary>
public record EngineCatalog(
    List<ModuleDefinition> Modules,
    List<TriggerDefinition> Triggers,
    List<ActionDefinition> Actions)
{
    /// <summary>v0.58: how well bots can play, from the weakest level to the strongest (the Test page's "Who plays").</summary>
    public List<Models.Global.Classes.BotLevelDto> BotLevels { get; } =
        Bots.BotLevels.All.Select(l => new Models.Global.Classes.BotLevelDto(l.Key, l.Name, l.About)).ToList();
}

/// <summary>
/// The single place that knows every trigger and action. Adding a new one means adding one class that
/// implements <see cref="ITriggerHandler"/> or <see cref="IActionHandler"/>: the rule engine, the builder
/// (through the catalog endpoint) and the AI prompt all pick it up from here.
/// </summary>
public static class EngineRegistry
{
    private static readonly Dictionary<int, ITriggerHandler> TriggerHandlers = Discover<ITriggerHandler>(h => h.Definition.Id);
    private static readonly Dictionary<int, IActionHandler> ActionHandlers = Discover<IActionHandler>(h => h.Definition.Id);

    public static ITriggerHandler? GetTrigger(int id) => TriggerHandlers.GetValueOrDefault(id);
    public static IActionHandler? GetAction(int id) => ActionHandlers.GetValueOrDefault(id);

    public static EngineCatalog Catalog { get; } = new(
        EngineModules.All,
        Ordered(TriggerHandlers.Values.Select(h => h.Definition)),
        Ordered(ActionHandlers.Values.Select(h => h.Definition)));

    /// <summary>Core features first, then each module's, by id within a module (the builder's order).</summary>
    private static List<T> Ordered<T>(IEnumerable<T> definitions) where T : ElementDefinition
    {
        var list = definitions.ToList();
        var unknown = list.FirstOrDefault(d => !EngineModules.Exists(d.Module));
        if (unknown != null)
            throw new InvalidOperationException(
                $"{unknown.Display} (id {unknown.Id}) names module \"{unknown.Module}\", which is not in EngineModules.All.");

        return list.OrderBy(d => d.Module != Modules.Core).ThenBy(d => d.Module).ThenBy(d => d.Id).ToList();
    }

    private static Dictionary<int, T> Discover<T>(Func<T, int> idOf)
    {
        var handlers = new Dictionary<int, T>();
        var types = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(T).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false });

        foreach (var type in types)
        {
            var handler = (T)Activator.CreateInstance(type)!;
            var id = idOf(handler);
            if (!handlers.TryAdd(id, handler))
                throw new InvalidOperationException(
                    $"Two {typeof(T).Name} implementations use id {id}: {handlers[id]!.GetType().Name} and {type.Name}.");
        }

        return handlers;
    }
}
