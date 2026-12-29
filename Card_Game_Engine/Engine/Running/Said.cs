using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// v0.61: what the game said so far. It is part of the game like its cards: a saved state keeps it (<see cref="GameState"/>),
/// so Undo takes back what a move said, and what stood at the top before it (a banner) stands there again. It also tells
/// somebody who joins or reloads what stands there.
/// </summary>
/// <param name="Last">The number of the last message; the ones after it were taken back.</param>
/// <param name="Banners">The last banner each player was sent, also an empty one, which cleared it (<see cref="Watching"/>: who has no seat).</param>
public sealed record Said(int Last, ImmutableDictionary<int, GameMessage> Banners)
{
    public const int Watching = 0;

    public static readonly Said Nothing = new(0, ImmutableDictionary<int, GameMessage>.Empty);

    /// <summary>What was said with this message too.</summary>
    public Said With(GameMessage message, IEnumerable<int> players) => new(message.Number, message.Style != MessageStyleEnum.Banner
        ? Banners
        : Banners.SetItems((message.PlayerIds ?? players.Append(Watching)).Select(player => KeyValuePair.Create(player, message))));

    /// <summary>What stands at the top for this viewer (null = no seat); null: no banner was sent to them.</summary>
    public MessageView? StandsFor(int? viewer) => Banners.GetValueOrDefault(viewer ?? Watching) is { } banner ? MessageView.Of(banner) : null;
}

/// <summary>A message as the browsers get it: with the update it belongs to, and a banner with every table as long as it stands.</summary>
public sealed record MessageView(int Number, string? Title, string Text, int Style, int Step, int? SpeakerId, string? Color, string? Icon, string? Sound,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Vote)
{
    public static MessageView Of(GameMessage message) => new(message.Number, message.Title, message.Text, (int)message.Style, message.Step,
        message.SpeakerId, message.Look?.Color, message.Look?.Icon, message.Look?.Sound,
        message.Vote is not { } vote ? null : new
        {
            question = vote.Question, result = vote.Result?.ToString().ToLowerInvariant(), yes = vote.Yes, no = vote.No, votes = vote.Votes, outcome = vote.Outcome,
        });
}
