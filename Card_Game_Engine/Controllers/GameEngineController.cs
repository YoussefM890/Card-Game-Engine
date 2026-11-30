using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Card_Game_Engine.Exceptions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.SignalR;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Controllers;

public class GameEngineController : Hub
{
    private readonly RoomsService _roomsService;
    private readonly GameBroadcaster _broadcast;
    private readonly BotService _bots;

    public GameEngineController(RoomsService roomService, GameBroadcaster broadcast, BotService bots)
    {
        _roomsService = roomService;
        _broadcast = broadcast;
        _bots = bots;
    }

    public override async Task OnConnectedAsync()
    {
        var connectionId = Context.ConnectionId;
        Console.WriteLine($"User connected with ConnectionId: {connectionId}");
        await base.OnConnectedAsync();
    }

    public string GetConnectionId()
    {
        return Context.ConnectionId;
    }

    public override async Task OnDisconnectedAsync(Exception exception)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        var participants = this._roomsService.GetOtherUsersInTheSameRoom(Context.ConnectionId);
        _roomsService.RemoveUserIfInRoom(Context.ConnectionId);

        // Broadcast updated room state to remaining users
        if (room != null && participants.Any())
        {
            await BroadcastRoomState(room);
        }

        foreach (var participant in participants)
        {
            await Clients.Client(participant.Id).SendAsync("UserDisconnected", Context.ConnectionId);
        }

        Console.WriteLine($"User disconnected with ConnectionId: {Context.ConnectionId}");
        await base.OnDisconnectedAsync(exception);
    }

    public async Task CreateRoom()
    {
        try
        {
            var roomId = _roomsService.CreateRoom(Context.ConnectionId);
            var room = _roomsService.GetRoomByUserId(Context.ConnectionId);

            await Clients.Caller.SendAsync("ReceiveUserInfo", new UserInfo(roomId, RoleEnum.Spectator, true));

            // Send initial room state
            await BroadcastRoomState(room!);
        }
        catch (MaxRoomsReachedException e)
        {
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(e.Message, AlertTypeEnum.Error));
        }
    }

    public async Task JoinRoom(string roomId)
    {
        try
        {
            _roomsService.JoinRoom(roomId, Context.ConnectionId);
            var room = _roomsService.GetRoomByUserId(Context.ConnectionId);

            // Send user info to the joining user
            await Clients.Caller.SendAsync("ReceiveUserInfo", new UserInfo(roomId));

            // Send game object to the joining user if game exists
            if (room!.Players.Any())
            {
                await BroadcastGameObjectToUser(room, Context.ConnectionId);
            }

            // Broadcast updated room state to all users in the room
            await BroadcastRoomState(room);
        }
        catch (RoomDoesNotExistException e)
        {
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(e.Message, AlertTypeEnum.Error));
        }
        catch (MaxUsersPerRoomException e)
        {
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(e.Message, AlertTypeEnum.Error));
        }
    }

    public async Task LeaveRoom()
    {
        Console.WriteLine("LeaveRoom called");
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        var removedUser = _roomsService.RemoveUserIfInRoom(Context.ConnectionId);

        if (removedUser!.IsRoomOwner)
        {
            // Room owner left - notify all remaining users
            var participants = room!.Users;
            foreach (var participant in participants)
            {
                await Clients.Client(participant.Id).SendAsync("ReceiveAlert",
                    new Alert("Room Owner Left The Room", AlertTypeEnum.Warning));
                await Clients.Client(participant.Id).SendAsync("ReceiveUserInfo", null);
            }
        }
        else
        {
            // Regular user left - broadcast updated room state
            await BroadcastRoomState(room!);
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("You left the room", AlertTypeEnum.Info));
        }
    }

    public async Task CreateGame(CreateGame createGame)
    {
        Console.WriteLine("CreateGame called");
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        if (room == null) return;

        var cardValueProblems = new List<string>();
        await room.Gate.WaitAsync();
        try
        {
            // Initialize grid FIRST before setting starting deck
            room.CardContainerService.ClearAndCreateEmptyGrid(createGame.Width, createGame.Height, createGame.Grid);

            // Now set the starting deck
            room.CardContainerService.SetStartingDeck(createGame.StartingDeck, createGame.StartingPosition);
            room.PendingMotions.Clear();
            room.AnimationBusyUntil = DateTime.MinValue;

            // Set other properties
            room.Players = createGame.Players;
            room.ManualTriggers = createGame.ManualTriggers;
            room.UpdateRules(createGame.Rules);
            room.Modules = EngineModules.Resolve(createGame.Modules, createGame.Rules,
                EngineModules.UsedBySetup(createGame));
            room.Teams = Team.Resolve(room.Modules.Contains(Modules.Teams), createGame.Teams, room.Players);
            room.Variables = room.Modules.Contains(Modules.Variables) ? createGame.Variables ?? new() : new();
            room.Permissions = room.Modules.Contains(Modules.Permissions)
                ? createGame.Permissions ?? new MovePermissionSettings()
                : new MovePermissionSettings();
            room.GameName = string.IsNullOrWhiteSpace(createGame.Name) ? null : createGame.Name.Trim();
            room.Appearance = createGame.Appearance;
            room.ResetVariables();
            (room.CardValues, cardValueProblems) = Card_Game_Engine.Engine.Variables.CardValueTable.Build(room);

            // Bots keep the seats that still exist in the new setup.
            room.Bots.RemoveAll(b => room.GetPlayer(b.PlayerId) == null);
            BotService.PersonActed(room);

            // Broadcast updated room state AND game object (so players update in real-time)
            await _broadcast.RoomState(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }

        await Clients.Caller.SendAsync("ReceiveAlert", cardValueProblems.Count == 0
            ? new Alert("Game updated successfully", AlertTypeEnum.Success)
            : new Alert("Game updated, but some card values use their default: " + string.Join(" ", cardValueProblems),
                AlertTypeEnum.Warning));
    }

    /// <summary>
    /// A card moved by hand: the top card of one cell onto another, with the visibility the player chose.
    /// Checked on the server against unused cells and the game's move permissions; nothing else is accepted.
    /// </summary>
    public async Task InvokeExplicitAction(Action action)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        if (room == null) return;

        var parameters = action.Parameters ?? new();
        var from = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.FromPosition)
                   ?? RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.FromPositions);
        var to = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.ToPosition);
        var visibility = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.Visibility,
            (int)VisibilityOptionEnum.Cell)!.Value;
        if (action.Id != (int)ActionEnum.MoveCard || from == null || to == null)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only moving a card by hand can be sent from the board.", AlertTypeEnum.Error));
            return;
        }

        await room.Gate.WaitAsync();
        try
        {
            var playerId = room.GetPlayerIdForUser(Context.ConnectionId);
            var problem = MovePermissionEngine.CheckMove(room, playerId, from.Value, to.Value, visibility);
            if (problem != null)
            {
                await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
                // Their board may be out of date: send it again.
                await _broadcast.GameObjectTo(room, Context.ConnectionId);
                return;
            }

            room.RuleService.ProcessActions(
                new List<Action> { BotService.HandMove(from.Value, to.Value, visibility) }, Context.ConnectionId);
            BotService.PersonActed(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    public async Task InvokeExplicitTrigger(int triggerId)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        if (room == null) return;

        await room.Gate.WaitAsync();
        try
        {
            // Buttons (negative ids) only work for players who see them and while their condition holds.
            if (triggerId < 0)
            {
                var button = room.ManualTriggers.FirstOrDefault(t => t.Id == triggerId);
                var playerId = room.GetPlayerIdForUser(Context.ConnectionId);
                if (button == null || playerId == null || !room.IsManualTriggerAvailable(button, playerId.Value))
                {
                    await Clients.Caller.SendAsync("ReceiveAlert",
                        new Alert($"\"{button?.Name ?? "This button"}\" can't be used right now.",
                            AlertTypeEnum.Warning));
                    return;
                }
            }

            room.RuleService.FireTriggerIfFound(triggerId, Context.ConnectionId);
            BotService.PersonActed(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    // ---- Bots (the room owner's test tool) ----

    /// <summary>Puts a bot in an empty player seat.</summary>
    public async Task AddBot(int playerId)
    {
        await WithOwnerRoom(async room =>
        {
            if (room.GetPlayer(playerId) == null) return "That player doesn't exist.";
            if (room.GetBot(playerId) != null) return "A bot already plays this seat.";
            room.Bots.Add(new BotSeat(playerId));
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    public async Task RemoveBot(int playerId)
    {
        await WithOwnerRoom(async room =>
        {
            if (room.Bots.RemoveAll(b => b.PlayerId == playerId) == 0) return "No bot plays this seat.";
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>Manual (the owner approves each action), Auto (acts after its delay) or Paused.</summary>
    public async Task SetBotMode(int playerId, BotModeEnum mode, double delaySeconds)
    {
        await WithOwnerRoom(async room =>
        {
            var bot = room.GetBot(playerId);
            if (bot == null) return "No bot plays this seat.";
            bot.Mode = mode;
            bot.DelaySeconds = Math.Clamp(delaySeconds, 0.2, 60);
            if (mode == BotModeEnum.Auto) BotService.PersonActed(room);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>
    /// Runs the bot's current intention (checked again first). The room owner may approve any bot; a person
    /// seated with a bot may approve their own seat's bot.
    /// </summary>
    public async Task ApproveBotIntention(int playerId)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        if (room == null) return;
        var isOwner = room.GetUser(Context.ConnectionId)?.IsRoomOwner == true;
        if (!isOwner && room.GetPlayerIdForUser(Context.ConnectionId) != playerId)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("You can only approve the bot playing your own seat.", AlertTypeEnum.Error));
            return;
        }

        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            var bot = room.GetBot(playerId);
            problem = bot == null ? "No bot plays this seat." : _bots.Act(room, bot);
            BotService.PersonActed(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null)
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    /// <summary>Makes every bot pick a new random intention.</summary>
    public async Task RerollBotIntentions()
    {
        await WithOwnerRoom(async room =>
        {
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>Runs a room-owner-only change inside the room's gate; a returned message is shown as a warning.</summary>
    private async Task WithOwnerRoom(Func<Room, Task<string?>> change)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        if (room?.GetUser(Context.ConnectionId) is not { IsRoomOwner: true })
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only the room owner can manage bots.", AlertTypeEnum.Error));
            return;
        }

        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            problem = await change(room);
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null)
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    /// <summary>Sends everyone their view of the game, then lets the bots react. Call inside the room's gate.</summary>
    private Task PublishGame(Room room) => _bots.Publish(room);

    public async Task AssignPlayerToUser(string userId, int playerId)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        var currentUser = room!.GetUser(Context.ConnectionId);

        // Only room owner can assign players
        if (currentUser == null || !currentUser.IsRoomOwner)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only the room owner can assign players", AlertTypeEnum.Error));
            return;
        }

        // Check if player exists
        var player = room.GetPlayer(playerId);
        if (player == null)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert($"Player with ID {playerId} does not exist", AlertTypeEnum.Error));
            return;
        }

        // Check if user exists in room
        var targetUser = room.GetUser(userId);
        if (targetUser == null)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert($"User not found in room", AlertTypeEnum.Error));
            return;
        }

        // Assign player
        room.AssignPlayerToUser(userId, playerId);

        // Broadcast updated room state AND game object
        await BroadcastRoomState(room);
        await BroadcastGameObject(room);
    }

    public async Task UnassignPlayerFromUser(string userId)
    {
        var room = _roomsService.GetRoomByUserId(Context.ConnectionId);
        var currentUser = room!.GetUser(Context.ConnectionId);

        // Only room owner can unassign players
        if (currentUser == null || !currentUser.IsRoomOwner)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only the room owner can unassign players", AlertTypeEnum.Error));
            return;
        }

        // Check if user exists in room
        var targetUser = room.GetUser(userId);
        if (targetUser == null)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert($"User not found in room", AlertTypeEnum.Error));
            return;
        }

        // Unassign player
        room.UnassignPlayerFromUser(userId);

        // Broadcast updated room state AND game object
        await BroadcastRoomState(room);
        await BroadcastGameObject(room);
    }

    private Task BroadcastRoomState(Room room) => _broadcast.RoomState(room);

    private async Task BroadcastGameObject(Room room)
    {
        await room.Gate.WaitAsync();
        try
        {
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    private Task BroadcastGameObjectToUser(Room room, string userId) => _broadcast.GameObjectTo(room, userId);
}
