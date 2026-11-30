using Card_Game_Engine.Controllers;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Microsoft.AspNetCore.SignalR;

namespace Card_Game_Engine.Services;

/// <summary>
/// Sends room and game state to the people in a room. Used by the hub and by bots (which act outside any
/// hub call), so both send exactly the same thing.
/// </summary>
public class GameBroadcaster
{
    private readonly IHubContext<GameEngineController> _hub;

    public GameBroadcaster(IHubContext<GameEngineController> hub)
    {
        _hub = hub;
    }

    public async Task RoomState(Room room)
    {
        var roomState = room.GetRoomState();
        foreach (var user in room.Users)
            await _hub.Clients.Client(user.Id).SendAsync("ReceiveRoomState", roomState);
    }

    public async Task GameObject(Room room)
    {
        foreach (var user in room.Users)
            await GameObjectTo(room, user.Id);
        await Messages(room);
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
                await _hub.Clients.Client(user.Id).SendAsync("ReceiveGameMessage",
                    new { title = message.Title, text = message.Text, style = (int)message.Style });
            }
        }
    }

    public Task GameObjectTo(Room room, string userId) =>
        _hub.Clients.Client(userId).SendAsync("ReceiveGameObject", Build(room, userId));

    public Task Alert(string userId, Alert alert) =>
        _hub.Clients.Client(userId).SendAsync("ReceiveAlert", alert);

    /// <summary>The bot panel, sent to the room owner only.</summary>
    public async Task BotPanel(Room room, BotPanelDto panel)
    {
        foreach (var owner in room.Users.Where(u => u.IsRoomOwner))
            await _hub.Clients.Client(owner.Id).SendAsync("ReceiveBotPanel", panel);
    }

    /// <summary>The game state one user may see: their view of the grid, their buttons and their moves.</summary>
    public static GameObject Build(Room room, string userId)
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
            Variables = VisibleVariables(room, playerId),
            Moves = room.Grid.Count > 0 ? MovePermissionEngine.LegalMoves(room, playerId) : new(),
            BotPlayerIds = room.Bots.Select(b => b.PlayerId).ToList(),
            MyBotIntention = playerId is { } p && BotSeat.PlayerIdOf(userId) == null
                ? room.GetBot(p)?.Intention
                : null,
        };
    }

    /// <summary>The variable values a viewer may see, ready to show.</summary>
    private static List<VariableValueDto> VisibleVariables(Room room, int? viewer)
    {
        var result = new List<VariableValueDto>();
        foreach (var def in room.Variables)
        {
            foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
            {
                var ownerPlayers = def.Scope switch
                {
                    VariableScopeEnum.Player => new List<int> { owner },
                    VariableScopeEnum.Team => room.Players.Where(p => p.TeamId == owner).Select(p => p.Id).ToList(),
                    _ => new List<int>(),
                };
                if (!def.Visibility.CanSee(viewer, ownerPlayers, room.GetTeamOf)) continue;

                var value = room.VariableValues.Get(def.Id, owner) ?? "";
                result.Add(new VariableValueDto(def.Id, def.Name, def.Scope, owner,
                    VariableValues.Display(def, value, room.Players)));
            }
        }

        return result;
    }

    private static List<UserPlayerAssignmentDto> UserAssignments(Room room)
    {
        return room.Users.Select(user => new UserPlayerAssignmentDto
        {
            UserId = user.Id,
            UserName = user.Name,
            PlayerId = room.UserPlayerAssociations.FirstOrDefault(a => a.UserId == user.Id)?.PlayerId,
            IsRoomOwner = user.IsRoomOwner
        }).ToList();
    }
}
