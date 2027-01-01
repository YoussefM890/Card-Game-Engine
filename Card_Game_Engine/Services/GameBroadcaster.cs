using Card_Game_Engine.Controllers;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Microsoft.AspNetCore.SignalR;

namespace Card_Game_Engine.Services;

/// <summary>
/// Sends room and game state to the people in a room. Used by the hub and by bots (which act outside any
/// hub call), so both send exactly the same thing.
/// </summary>
public class GameBroadcaster
{
    private readonly IHubContext<GameEngineController> _hub;
    private readonly Library.LibraryStore? _library;

    public GameBroadcaster(IHubContext<GameEngineController> hub, Library.LibraryStore? library = null)
    {
        _hub = hub;
        _library = library;
    }

    public async Task RoomState(Room room)
    {
        var roomState = room.GetRoomState();
        foreach (var user in room.Users)
            await _hub.Clients.User(user.Id).SendAsync("ReceiveRoomState", roomState);
    }

    /// <summary>v0.62: these people were in a room that was closed.</summary>
    public async Task RoomClosed(IEnumerable<string> users, string why)
    {
        foreach (var user in users)
        {
            await _hub.Clients.User(user).SendAsync("ReceiveAlert", new Alert(why, AlertTypeEnum.Warning));
            await _hub.Clients.User(user).SendAsync("ReceiveUserInfo", null);
        }
    }

    public async Task GameObject(Room room)
    {
        Numbered(room, room.Users.Select(u => u.Id));
        // Each user gets the moves since the last broadcast, then they are spent.
        // Who can act is the same for every viewer: worked out once, not once per viewer
        var acting = ActingPlayers(room);
        var objects = room.Users.Select(user => (user.Id, Game: Build(room, user.Id, withMotions: true, acting))).ToList();
        // People watch these moves play out; bots wait until everyone has seen what they were sent (see BotService).
        // v0.60: each player at the speed they chose for themselves, else their time to think would pass while cards still move
        var watchMs = objects.Select(o => MotionTiming.EstimateMs(o.Game.Motions, o.Game.Steps, room.MoveSpeedOf(o.Id)))
            .DefaultIfEmpty(0).Max();
        var now = room.Timers.Time.Wall;
        var start = room.AnimationBusyUntil > now ? room.AnimationBusyUntil : now;
        room.AnimationBusyUntil = start.AddMilliseconds(watchMs);
        // v0.60: the timers go on once these moves are seen
        RoomClocks.Pace(room, acting);
        foreach (var (userId, game) in objects) game.Clocks = Card_Game_Engine.Engine.Timers.ClockView.Of(room, room.GetPlayerIdForUser(userId));
        room.PendingMotions.Clear();
        room.Table.Sent();
        foreach (var (userId, game) in objects)
            await _hub.Clients.User(userId).SendAsync("ReceiveGameObject", game);
        Rehearse(room);
        await Messages(room);
        await Sounds(room);
        await Problems(room);
    }

    /// <summary>
    /// The game's notes for its host (what broke while playing, rules that miss new values: Room.Notes), sent whole
    /// whenever they changed. They wait behind a button on the play screen; nothing pops up over the table.
    /// </summary>
    private async Task Problems(Room room)
    {
        room.PendingProblems.Clear();
        if (!room.NotesChanged) return;
        room.NotesChanged = false;
        var notes = room.Notes.ToList();
        foreach (var owner in room.Users.Where(u => u.IsRoomOwner))
            await _hub.Clients.User(owner.Id).SendAsync("ReceiveGameNotes", notes);
    }

    /// <summary>Sends the messages rules queued (Show Message) to the users they are for, then clears them.</summary>
    private async Task Messages(Room room)
    {
        if (room.PendingMessages.Count == 0) return;
        var messages = room.PendingMessages.ToList();
        room.PendingMessages.Clear();
        foreach (var message in messages)
        {
            foreach (var user in room.Users)
            {
                if (message.PlayerIds != null &&
                    (room.GetPlayerIdForUser(user.Id) is not { } playerId || !message.PlayerIds.Contains(playerId)))
                    continue;
                await _hub.Clients.User(user.Id).SendAsync("ReceiveGameMessage", Card_Game_Engine.Engine.Running.MessageView.Of(message));
            }
        }
    }

    /// <summary>v0.57: the sounds rules asked for (Play Sound), to the users they are for, then cleared.</summary>
    private async Task Sounds(Room room)
    {
        if (room.PendingSounds.Count == 0) return;
        var sounds = room.PendingSounds.ToList();
        room.PendingSounds.Clear();
        foreach (var user in room.Users)
        {
            var playerId = room.GetPlayerIdForUser(user.Id);
            var heard = sounds.Where(s => s.PlayerIds == null || playerId is { } id && s.PlayerIds.Contains(id))
                .Select(s => new { sound = s.Sound, step = s.Step }).ToList();
            if (heard.Count > 0) await _hub.Clients.User(user.Id).SendAsync("ReceiveGameSounds", heard);
        }
    }

    /// <summary>
    /// The game's own card pictures, to everyone in the room: once when a game is loaded. They are big, so they
    /// never travel with the table (which goes out after every move).
    /// </summary>
    public async Task Pictures(Room room)
    {
        foreach (var user in room.Users)
            await PicturesTo(room, user.Id);
    }

    /// <summary>The pictures for someone who joined or came back after the game was loaded.</summary>
    public async Task PicturesTo(Room room, string userId)
    {
        await _hub.Clients.User(userId).SendAsync("ReceivePictures", room.Pictures);
        // v0.55: how the values on the cards look, the same way: once, never with a move
        await _hub.Clients.User(userId).SendAsync("ReceiveCardShows", room.CardShows?.Views() ?? new());
        await _hub.Clients.User(userId).SendAsync("ReceiveFiles", FilesOf(room));
    }

    /// <summary>
    /// v0.57: the game's own files, to everyone in the room, when one more is here to fetch. The host's browser reads
    /// from the same message which ones it still has to send.
    /// </summary>
    public async Task Files(Room room)
    {
        var files = FilesOf(room);
        foreach (var user in room.Users)
            await _hub.Clients.User(user.Id).SendAsync("ReceiveFiles", files);
    }

    /// <summary>v0.62: of the files the room hasn't got, those the Library has are fetched there (library).</summary>
    private object? FilesOf(Room room)
    {
        if (room.Files == null) return null;
        var library = _library?.Has(room.Files.Values.Select(f => f.Hash)) ?? new List<string>();
        return new { roomId = room.Id, files = room.Files, ready = room.FileBytes.Ready(room.Files), library };
    }

    /// <summary>The table for one user who joined or came back; a host also gets the game's notes again.</summary>
    public async Task GameObjectTo(Room room, string userId)
    {
        Numbered(room, new[] { userId });
        await _hub.Clients.User(userId).SendAsync("ReceiveGameObject", Build(room, userId));
        Rehearse(room, userId);
        if (room.GetUser(userId)?.IsRoomOwner == true)
            await _hub.Clients.User(userId).SendAsync("ReceiveGameNotes", room.Notes.ToList());
    }

    private static void Numbered(Room room, IEnumerable<string> users)
    {
        room.Updates++;
        foreach (var user in users) room.LastUpdate[user] = room.Updates;
    }

    /// <summary>
    /// v0.56: works out what each tap of a player would move first (<see cref="Card_Game_Engine.Engine.Running.Rehearsal"/>)
    /// and sends it after the table, so nobody ever waits for it. The game is copied now, while the room is still.
    /// </summary>
    private void Rehearse(Room room, string? onlyUser = null)
    {
        if (Card_Game_Engine.Engine.Running.Rehearsal.Of(room, onlyUser) is not { } moment) return;
        var update = room.Updates;
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var (player, user, draft) in moment.Seats)
                {
                    bool Stale() => room.LastUpdate.GetValueOrDefault(user) != update;
                    if (Stale()) continue;
                    var moves = room.Rehearsal.For(moment, player, draft, Stale);
                    if (moves.Count > 0 && !Stale())
                        await _hub.Clients.User(user).SendAsync("ReceiveEarlyMoves", new { update, moves });
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"Room {room.Id}: the early moves can't be worked out: {e.Message}");
            }
        });
    }

    public Task Alert(string userId, Alert alert) =>
        _hub.Clients.User(userId).SendAsync("ReceiveAlert", alert);

    /// <summary>
    /// v0.58: a bot plays on for somebody, or a person sits down during the game: everyone else reads it, in every game
    /// and without a rule for it.
    /// </summary>
    public async Task SeatNews(Room room)
    {
        while (room.Seats.NextNews() is { } news)
            if (room.GetPlayer(news.PlayerId) is { } player)
                foreach (var user in room.Users.Where(u => u.Id != news.UserId))
                    await Alert(user.Id, new Alert(news.Text(player.Role), AlertTypeEnum.Info));
    }

    /// <summary>The debugger panel, sent to the room owner only while the debugger is on.</summary>
    public async Task Debug(Room room)
    {
        if (room.Debugger == null) return;
        var view = Card_Game_Engine.Engine.Running.DebugView.Build(room);
        foreach (var owner in room.Users.Where(u => u.IsRoomOwner))
            await _hub.Clients.User(owner.Id).SendAsync("ReceiveDebug", view);
    }

    /// <summary>The bot panel, sent to the room owner only.</summary>
    public async Task BotPanel(Room room, BotPanelDto panel)
    {
        foreach (var owner in room.Users.Where(u => u.IsRoomOwner))
            await _hub.Clients.User(owner.Id).SendAsync("ReceiveBotPanel", panel.For(room.GetPlayerIdForUser(owner.Id)));
    }

    /// <summary>The game state one user may see: their view of the grid, their buttons and their moves.</summary>
    /// <param name="withMotions">Include the pending card moves (only the broadcast right after them does).</param>
    /// <param name="acting">Who can act now (ActingPlayers); worked out here when the caller has no list yet.</param>
    public static GameObject Build(Room room, string userId, bool withMotions = false, List<int>? acting = null)
    {
        var playerId = room.GetPlayerIdForUser(userId);
        return new GameObject(
            room.GetTransferGrid(userId),
            room.CardContainerService.GetWidth(),
            room.CardContainerService.GetHeight(),
            room.GetManualTriggersByUser(userId),
            room.Players,
            UserAssignments(room))
        {
            Teams = room.Teams,
            Modules = room.Modules.ToList(),
            Variables = room.GetScores(playerId),
            Moves = room.Grid.Count > 0 ? MovePermissionEngine.LegalMovesFor(room, playerId) : new(),
            Picking = room.Grid.Count > 0 ? Card_Game_Engine.Engine.Picks.PickEngine.View(room, playerId) : null,
            Keys = playerId is { } presses ? Card_Game_Engine.Engine.Picks.KeyViews.Of(room, presses) : new(),
            KeySigns = playerId is { } sees && room.Grid.Count > 0 ? Card_Game_Engine.Engine.Picks.KeyViews.Signs(room, sees) : new(),
            Refusals = playerId is { } mine ? Refusals.For(room, mine) : new(),
            Update = room.Updates,
            GameNumber = room.GameNumber,
            ActingPlayerIds = acting ?? ActingPlayers(room),
            BotPlayerIds = room.Bots.Where(b => b.Guest == null).Select(b => b.PlayerId).ToList(),
            MyBotIntention = playerId is { } p && BotSeat.PlayerIdOf(userId) == null
                ? room.GetBot(p)?.Intention
                : null,
            Name = room.GameName,
            Started = room.Started,
            Ended = room.Ended,
            EndTitle = room.EndTitle,
            EndText = room.EndText,
            Won = room.Ended ? Card_Game_Engine.Engine.Running.WhoWonView.Of(room) : null,
            Ending = Card_Game_Engine.Engine.Running.Endings.For(room, playerId),
            Paused = room.IsDebugPaused,
            Options = room.OptionFields(),
            Variants = room.GameFile == null ? new() : Card_Game_Engine.Engine.Variants.VariantGames.Choices(room.GameFile),
            VariantId = room.VariantId ?? "",
            VariantsLabel = room.GameFile?.VariantsLabel,
            HasHowToPlay = room.HowToPlay != null,
            Banner = room.Said.StandsFor(playerId),
            Said = room.Said.Last,
            Question = QuestionFor(room, playerId),
            Timers = Card_Game_Engine.Engine.Timers.TimerView.Of(room),
            Clocks = Card_Game_Engine.Engine.Timers.ClockView.Of(room, playerId),
            GoesOn = room is { Started: true, Ended: false } && room.Timers.All.Any(t => t is { IsShort: true, Runs: true }),
            AllowUndo = room.AllowUndo,
            CanUndo = room.AllowUndo && room.LastUndo is { } undo && !room.IsDebugPaused
                      && (undo.UserId == userId || room.GetUser(userId)?.IsRoomOwner == true)
                ? undo.Text
                : null,
            Appearance = room.Appearance,
            Board = room.Board,
            Motions = withMotions ? room.GetTransferMotions(userId) : new(),
            Steps = withMotions ? room.GetTransferSteps(userId) : new(),
        };
    }

    /// <summary>
    /// v0.42: the players who can do something right now: a legal move, an available button, or a question waiting
    /// for their answer. Empty before the start, after the end and while the debugger has the game paused.
    /// </summary>
    public static List<int> ActingPlayers(Room room)
    {
        if (!room.Started || room.Ended || room.IsDebugPaused || room.Grid.Count == 0) return new();
        var waiting = room.RuleService.Asking?.Waiting ?? new List<int>();
        return room.Players.Where(p =>
                waiting.Contains(p.Id)
                || MovePermissionEngine.LegalMoves(room, p.Id).Count > 0
                || room.GetManualTriggersByPlayer(p.Id).Any(t => t.Available == true))
            .Select(p => p.Id).ToList();
    }

    /// <summary>The question the rules wait on as a viewer sees it: the widget only for an asked player.</summary>
    private static QuestionView? QuestionFor(Room room, int? viewer)
    {
        if (room.RuleService.Asking is not { } question) return null;
        var def = viewer is { } who ? question.Def(room, who) : null;
        var names = question.Waiting.Select(p => room.GetPlayer(p)?.Role ?? $"Player {p}").ToList();
        // v0.59: what is asked next can tell what was answered: not before the player can't take it back any more
        var kept = room.RuleService.KeepsFrom(viewer);
        var waiting = $"Waiting for {string.Join(", ", names)}" + (kept ? "" : $": {question.Text}");
        var field = def != null && viewer is { } me && question.Waiting.Contains(me)
            ? question.Cards != null ? Card_Game_Engine.Engine.Variables.CardChoice.Field(def)
                : Card_Game_Engine.Engine.Variables.Asking.Field(def, question.Defaults.GetValueOrDefault(me, ""), room.Players)
            : null;
        return new QuestionView(kept ? "" : question.Text, field, waiting, kept ? null : Card_Game_Engine.Engine.Variables.CardChoice.View(room, question, viewer),
            question.Number, question.TimerId, question.Vote != null)
        {
            Votes = question.Vote?.Shown(room, over: false),
            VoteOn = question.Vote is { On: not Card_Game_Engine.Engine.Running.VoteOnEnum.YesOrNo and var on } ? on.ToString().ToLowerInvariant() : null,
            Back = room.RuleService.MayGoBack(viewer),
        };
    }

    private static List<UserPlayerAssignmentDto> UserAssignments(Room room)
    {
        return room.Users.Select(user => new UserPlayerAssignmentDto
        {
            UserId = user.Id,
            UserName = user.Name,
            PlayerId = room.UserPlayerAssociations.FirstOrDefault(a => a.UserId == user.Id)?.PlayerId,
            IsRoomOwner = user.IsRoomOwner
        }).Concat(room.Guests.Select(guest => new UserPlayerAssignmentDto
            { UserId = guest.Id, UserName = guest.Name, PlayerId = room.SeatOf(guest)?.Id, ByApp = true })).ToList();
    }
}
