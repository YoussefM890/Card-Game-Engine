using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Card_Game_Engine.Exceptions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.SignalR;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Controllers;

public class GameEngineController : Hub
{
    private readonly RoomsService _roomsService;
    private readonly GameBroadcaster _broadcast;
    private readonly BotService _bots;
    private readonly AppCounts? _counts;
    private readonly AppSwitches? _switches;
    private readonly MadeGames? _made;

    public GameEngineController(RoomsService roomService, GameBroadcaster broadcast, BotService bots, AppCounts? counts = null, AppSwitches? switches = null, MadeGames? made = null)
    {
        (_counts, _switches, _made) = (counts, switches, made);
        _roomsService = roomService;
        _broadcast = broadcast;
        _bots = bots;
    }

    /// <summary>The person behind this connection: a stable id that survives reconnects (see PlayerIdentity).</summary>
    private string Me => Context.UserIdentifier ?? Context.ConnectionId;

    /// <summary>
    /// A connection opened. Someone who was already in a room (a reconnect, a reload of the page) gets their
    /// place back: their user info, the room and the game as they left them.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
        if (_switches != null) await Clients.Caller.SendAsync("ReceiveAppState", _switches.Now);
        var room = _roomsService.Connected(Me);
        if (room == null)
        {
            // Not in a room (any more): after a server restart or a seat that wasn't kept, a page that still shows
            // a room has to know it's gone.
            await Clients.Caller.SendAsync("ReceiveNoRoom");
            return;
        }

        var user = room.GetUser(Me)!;
        // A host who reloaded the page lost the builder: give them the room's game back first.
        if (user.IsRoomOwner && room.SavedGame != null) await Clients.Caller.SendAsync("ReceiveSavedGame", room.GameFile ?? room.SavedGame);
        await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, user));
        await BroadcastRoomState(room);
        if (room.Players.Any())
        {
            await _broadcast.PicturesTo(room, Me);
            await BroadcastGameObjectToUser(room, Me);
        }

        await BackInTheirSeat(room); // v0.58: a bot played on while the connection was gone

        // The host's own panels, which are otherwise sent only after a change: without them a reloaded page shows
        // no bots (they still play) and no debugger until something happens.
        if (user.IsRoomOwner)
        {
            await _broadcast.BotPanel(room, _bots.Panel(room));
            await _broadcast.Debug(room);
        }
    }

    /// <summary>The caller's user id, as the room knows them (kept name for the client).</summary>
    public string GetConnectionId()
    {
        return Me;
    }

    /// <summary>
    /// A connection closed. The person keeps their place for RoomsService.SeatKeptFor (the others see them
    /// as reconnecting); DroppedPlayersSweep removes them if they don't come back.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var room = _roomsService.Disconnected(Me);
        if (!_roomsService.IsConnected(Me)) _counts?.Gone(Me);
        if (room != null) await BroadcastRoomState(room);
        await base.OnDisconnectedAsync(exception);
    }

    // ---- What is counted (v0.62; numbers for the owner's page, never who, but for Learns) ----

    /// <summary>The page says where it is, once it is connected.</summary>
    public void Here(Arrival arrival)
    {
        if (Address is { } address) _counts?.Here(Me, address, arrival);
    }

    /// <summary>Only to hold back who sends too much; never written down.</summary>
    private string? Address => Context.GetHttpContext() is { } call ? call.RequestServices.GetRequiredService<CallerAddress>().Of(call) : null;

    /// <summary>Another page of the app was opened.</summary>
    public void At(string? page) => _counts?.At(Me, page);

    /// <summary>Where the game comes from that is sent next (<see cref="CreateGame"/>).</summary>
    public void GameFrom(GameOrigin origin)
    {
        if (_roomsService.GetRoomByUserId(Me) is { } room && room.GetUser(Me)?.IsRoomOwner == true) _counts?.ComesFrom(room, origin);
    }

    /// <summary>v0.63: how far they are in a chapter of the tutorial, in their own room (null: they left it).</summary>
    public void Learns(LearnReport? report)
    {
        if (_roomsService.GetRoomByUserId(Me) is { } room && room.GetUser(Me)?.IsRoomOwner == true) _counts?.Learns(room, Address ?? Me, report);
    }

    public Task CreateRoom(string? name) => OpenRoom(name, practice: false);

    /// <summary>v0.63: a room for the tutorial, where nobody else can come in (<see cref="Room.Practice"/>).</summary>
    /// <returns>Null: they are in it. Else why not, for the tutorial's own words: "closed" (no new rooms now) or "full".</returns>
    public Task<string?> CreatePracticeRoom(string? name) => OpenRoom(name, practice: true);

    private async Task<string?> OpenRoom(string? name, bool practice)
    {
        if (_switches is { Now.Rooms: false })
        {
            if (!practice) await Clients.Caller.SendAsync("ReceiveAlert", new Alert(AppSwitches.NoRooms, AlertTypeEnum.Warning));
            return "closed";
        }

        try
        {
            var roomId = _roomsService.CreateRoom(Me, name, practice);
            var room = _roomsService.GetRoomById(roomId)!;

            await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, room.GetUser(Me)!));
            await BroadcastRoomState(room);
            return null;
        }
        catch (MaxRoomsReachedException e)
        {
            if (!practice) await Clients.Caller.SendAsync("ReceiveAlert", new Alert(e.Message, AlertTypeEnum.Error));
            return "full";
        }
    }

    public async Task JoinRoom(string roomId, string? name)
    {
        try
        {
            _roomsService.RoomFor(roomId, Me); // (throws before the room they are in is left)
            var current = _roomsService.GetRoomByUserId(Me);
            if (current != null && current.Id != roomId) _roomsService.RemoveUserIfInRoom(Me);
            _roomsService.JoinRoom(roomId, Me, name);
            var room = _roomsService.GetRoomById(roomId)!;

            await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, room.GetUser(Me)!));
            if (room.Players.Any())
            {
                await _broadcast.PicturesTo(room, Me);
                await BroadcastGameObjectToUser(room, Me);
            }

            await BroadcastRoomState(room);
            await BackInTheirSeat(room); // v0.58
        }
        catch (RoomDoesNotExistException e)
        {
            await NotJoined("closed", e.Message, AlertTypeEnum.Error);
        }
        catch (MaxUsersPerRoomException e)
        {
            await NotJoined("full", e.Message, AlertTypeEnum.Error);
        }
        catch (PracticeRoomException e)
        {
            await NotJoined("practice", e.Message, AlertTypeEnum.Info);
        }
    }

    /// <param name="why">For the page of an invite link: "closed", "full" or "practice".</param>
    private async Task NotJoined(string why, string words, AlertTypeEnum type)
    {
        await Clients.Caller.SendAsync("ReceiveAlert", new Alert(words, type));
        await Clients.Caller.SendAsync("ReceiveRoomNotFound", why);
    }

    /// <summary>The caller changes the name the others see (lobby, seats, Players box, table log).</summary>
    public async Task Rename(string? name)
    {
        var room = _roomsService.Rename(Me, name);
        if (room == null) return;
        await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, room.GetUser(Me)!));
        await BroadcastRoomState(room);
        if (room.Players.Any()) await BroadcastGameObject(room);
    }

    public async Task LeaveRoom()
    {
        var room = _roomsService.GetRoomByUserId(Me);
        var removedUser = _roomsService.RemoveUserIfInRoom(Me);
        if (room == null || removedUser == null) return;

        if (removedUser.IsRoomOwner)
        {
            // Host left: the room closes for everyone
            foreach (var participant in room.Users)
            {
                await Clients.User(participant.Id).SendAsync("ReceiveAlert",
                    new Alert("The host left, so the room closed.", AlertTypeEnum.Warning));
                await Clients.User(participant.Id).SendAsync("ReceiveUserInfo", null);
            }
        }
        else
        {
            await BroadcastRoomState(room);
            // v0.58: with the room held, as the rules may answer that a seat is empty now
            await room.Gate.WaitAsync();
            try
            {
                await PublishGame(room);
            }
            finally
            {
                room.Gate.Release();
            }

            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("You left the room", AlertTypeEnum.Info));
        }
    }

    private static UserInfo UserInfoFor(Room room, User user)
    {
        var playerId = room.GetPlayerIdForUser(user.Id);
        var player = playerId is { } id ? room.GetPlayer(id) : null;
        return new UserInfo(room.Id, player != null ? RoleEnum.Player : RoleEnum.Spectator, user.IsRoomOwner, player)
        {
            Name = user.Name,
            HasGame = room.SavedGame != null,
            Practice = room.Practice
        };
    }

    /// <returns>Null: the game is at the table. Else why it wasn't sent (v0.49: the builder stays, Checks says where).</returns>
    public async Task<string?> CreateGame(CreateGame createGame)
    {
        Console.WriteLine("CreateGame called");
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return null; // as before: the play screen finds no room

        // (v0.62: as it was sent: the room works on it from now on)
        var text = _made != null && _counts?.IsMade(room) == true ? MadeGames.TextOf(createGame) : null;
        var cardValueProblems = new List<string>();
        await room.Gate.WaitAsync();
        try
        {
            cardValueProblems = room.LoadGame(createGame);
            if (_counts?.Loaded(room) is { } from && text != null) _made!.Arrived(from, text, Address ?? Me);
            // v0.57: the files the last game had and this one (with its ways to play) hasn't
            var named = Engine.Files.GameFiles.HashesOf(room.GameFile ?? room.SavedGame);
            named.UnionWith(Engine.Files.GameFiles.HashesOf(room.SavedGame));
            room.FileBytes.KeepOnly(named);

            // Bots keep the seats that still exist in the new setup.
            room.Bots.RemoveAll(b => room.GetPlayer(b.PlayerId) == null);
            BotService.PersonActed(room);

            // Broadcast updated room state AND game object (so players update in real-time)
            await _broadcast.RoomState(room);
            await _broadcast.Pictures(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }

        await Clients.Caller.SendAsync("ReceiveAlert", cardValueProblems.Count == 0
            ? new Alert("Game updated successfully", AlertTypeEnum.Success)
            : new Alert("Game updated, with something to look at: " + string.Join(" ", cardValueProblems),
                AlertTypeEnum.Warning));
        return null;
    }

    /// <summary>
    /// A card moved by hand: the top card of one cell (or the card named, where any card may be taken) onto
    /// another, with the visibility the player chose.
    /// Checked on the server against unused cells and the game's move permissions; nothing else is accepted.
    /// </summary>
    public async Task InvokeExplicitAction(Action action)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;

        var parameters = action.Parameters ?? new();
        var from = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.FromPosition)
                   ?? RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.FromPositions);
        var to = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.ToPosition);
        var visibility = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.Visibility,
            (int)VisibilityOptionEnum.Cell)!.Value;
        var cardId = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.Card);
        if (action.Id != (int)ActionEnum.MoveCard || from == null || to == null)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only moving a card by hand can be sent from the board.", AlertTypeEnum.Error));
            return;
        }

        var place = RetrievalUtils.GetIntParameterValue(parameters, ActionParameterEnum.Place);
        await MoveByHand(room, from.Value, to.Value, visibility, _ => cardId, place);
    }

    /// <summary>
    /// A card the player can't see, taken by hand from a cell where any card may be taken (another player's
    /// fanned hand): named by its place in the cell, 0 being the top card, since its id is not sent to them.
    /// </summary>
    /// <param name="place">Where in the other cell it was dropped (v0.56; null: on top), see MoveByHand.</param>
    public async Task MoveCardAt(int from, int to, int visibility, int position, int? place)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        // 0 stands for no card: the check then answers that the card is not there any more
        await MoveByHand(room, from, to, visibility, r => MovePermissionEngine.CardAt(r, from, position) ?? 0, place);
    }

    /// <summary>One hand move, checked and made; the card is worked out once the room is this call's alone.</summary>
    private async Task MoveByHand(Room room, int from, int to, int visibility, Func<Room, int?> card, int? place = null)
    {
        await room.Gate.WaitAsync();
        try
        {
            if (await RefusedWhilePaused(room)) return;
            var playerId = room.GetPlayerIdForUser(Me);
            var cardId = card(room);
            var problem = MovePermissionEngine.CheckMove(room, playerId, from, to, visibility, cardId);
            if (problem != null)
            {
                await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
                // Their board may be out of date: send it again.
                await _broadcast.GameObjectTo(room, Me);
                return;
            }

            // A chosen place counts only where this player may order the cards; elsewhere the card goes on top as ever
            if (!room.CanReorder(room.Grid[to], playerId)) place = null;
            room.RuleService.ProcessActions(
                new List<Action> { BotService.HandMove(from, to, visibility, cardId, place) }, Me);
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
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;

        await room.Gate.WaitAsync();
        try
        {
            // v0.61: a game starts once: a second press (a double click, or a page that has not heard of the start yet)
            // would run its start again on the table it has just set up. Restart and the lobby set it up anew first.
            if (triggerId == (int)TriggerEnum.GameStart && room.Started) return;
            if (await RefusedWhilePaused(room)) return;
            // Buttons (negative ids) only work for players who see them and while their condition holds.
            if (triggerId < 0)
            {
                var button = room.ManualTriggers.FirstOrDefault(t => t.Id == triggerId);
                var playerId = room.GetPlayerIdForUser(Me);
                if (button == null || playerId == null || !room.IsManualTriggerAvailable(button, playerId.Value))
                {
                    await Clients.Caller.SendAsync("ReceiveAlert",
                        new Alert($"\"{button?.Name ?? "This button"}\" can't be used right now.",
                            AlertTypeEnum.Warning));
                    return;
                }
            }

            await Pressed(room, triggerId);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>The caller pressed a button they may press now. The room's gate is held.</summary>
    private async Task Pressed(Room room, int triggerId)
    {
        // A button that asks for cards starts its picking; a click or double-click action can't be pressed.
        if (room.ManualTriggers.FirstOrDefault(t => t.Id == triggerId) is { Picks.Count: > 0 } asks)
        {
            if (room.GetPlayerIdForUser(Me) is { } picker && PickEngine.StartByButton(room, picker, asks))
                await _broadcast.GameObjectTo(room, Me);
            return;
        }

        room.RuleService.FireTriggerIfFound(triggerId, Me);
        BotService.PersonActed(room);
        if (triggerId == (int)TriggerEnum.GameStart) await _broadcast.RoomState(room);
        await PublishGame(room);
    }

    /// <summary>
    /// v0.62: a key of the game was pressed. The server says what it means in the game as it is now (a tile may just have moved, a
    /// second press may come before the first one's answer); one that can't be used does nothing and says nothing.
    /// </summary>
    public async Task PressKey(string? key)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;

        await room.Gate.WaitAsync();
        try
        {
            if (!room.Started || room.IsPaused || room.GetPlayerIdForUser(Me) is not { } player || KeyPress.Of(room, player, key) is not { } press) return;
            if (press.Action.IsButton && !press.Confirms) await Pressed(room, press.Action.Id);
            else await Picked(room, press.Do(room, player));
        }
        finally
        {
            room.Gate.Release();
        }
    }

    // ---- Player actions: picking cards (v0.38) ----

    /// <summary>
    /// A click on a card (its cell and its place there; the card's id when the player sees it) or on a cell
    /// (index null), for a player action. The server decides what the click means: it starts an action, adds to
    /// the picks, un-picks, or finishes the action, whose rules then run. Picking is answered to the picker only.
    /// </summary>
    public async Task PickCard(int cell, int? index, int? cardId, int? actionId, bool doubleClick)
    {
        await Picking((room, player) => PickEngine.Click(room, player, cell, index, cardId, actionId, doubleClick));
    }

    /// <summary>The player confirms their picks: the action is done if it is ready.</summary>
    public async Task ConfirmPicks()
    {
        await Picking((room, player) => PickEngine.Confirm(room, player));
    }

    /// <summary>The player drops their picks. Nothing happened in the game, so nothing is undone.</summary>
    public async Task CancelPicks()
    {
        await Picking((room, player) =>
        {
            PickEngine.Cancel(room, player);
            return new PickResult(PickOutcomeEnum.Changed);
        });
    }

    /// <summary>
    /// v0.54: what the game in the caller's room is and how it is played; null when it does not say. Asked for when
    /// someone opens it, so the words do not travel with every move.
    /// </summary>
    public Card_Game_Engine.Models.HowToPlayView? HowToPlay() => _roomsService.GetRoomByUserId(Me)?.HowToPlay;

    /// <summary>
    /// v0.39: the player drags a card of a cell that lets players reorder to another place in it (0 = the top).
    /// The order is kept on the server and everyone gets it; no rule runs.
    /// </summary>
    public async Task ReorderCard(int cell, int cardId, int toIndex)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;

        await room.Gate.WaitAsync();
        try
        {
            if (await RefusedWhilePaused(room)) return;
            if (room.GetPlayerIdForUser(Me) is not { } player) return;
            // the gate is held here: publish directly (BroadcastGameObject takes the gate itself)
            if (room.ReorderCard(player, cell, cardId, toIndex)) await PublishGame(room);
            else await _broadcast.GameObjectTo(room, Me); // out of date: the player gets the board again
        }
        finally
        {
            room.Gate.Release();
        }
    }

    private async Task Picking(Func<Room, int, PickResult> step)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;

        await room.Gate.WaitAsync();
        try
        {
            if (await RefusedWhilePaused(room)) return;
            if (room.GetPlayerIdForUser(Me) is not { } player) return;
            await Picked(room, step(room, player));
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>What the caller's tap on the table came to: the rules run when it finished an action. The room's gate is held.</summary>
    private async Task Picked(Room room, PickResult result)
    {
        if (result.Outcome != PickOutcomeEnum.Done)
        {
            // Only the picker's board changes (or it was out of date: it gets the board again)
            await _broadcast.GameObjectTo(room, Me);
            return;
        }

        room.RuleService.FireAction(result.Action!, Me, result.Picks!);
        BotService.PersonActed(room);
        await PublishGame(room);
    }

    /// <summary>
    /// Play again / Restart (host only): the game as it was saved, set up again and started. No rules needed;
    /// the board, deck and every variable go back to their starting state.
    /// </summary>
    public async Task RestartGame()
    {
        await WithOwnerRoom(async room =>
        {
            if (room.SavedGame == null) return "There is no game to restart yet.";
            room.Debugger?.ClearHistory();
            // Two updates: the cards flying back to the starting pile, then Game Start (the deal).
            room.SetUpAgain();
            if (room.PendingMotions.Count > 0) await _broadcast.GameObject(room);
            room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            BotService.PersonActed(room);
            await _broadcast.RoomState(room); // (a new game waits for nobody who left the last one)
            await PublishGame(room);
            return null;
        });
    }

    // ---- Options and questions (v0.41) ----

    /// <summary>The host chooses one of the game's options in the lobby (or after the game ended).</summary>
    public async Task SetOption(int variableId, string? value)
    {
        await WithOwnerRoom(async room =>
        {
            var problem = room.SetOption(variableId, value);
            await PublishGame(room);
            return problem;
        });
    }

    /// <summary>v0.60: how fast cards move on the caller's own screen (null: as each game says), so timers wait until they saw them.</summary>
    public void SetMoveSpeed(string? speed)
    {
        if (_roomsService.GetRoomByUserId(Me)?.GetUser(Me) is { } user)
            user.MoveSpeed = Card_Game_Engine.Engine.Appearance.AppearanceCatalog.AnimationSpeeds.Any(s => s.Id == speed) ? speed : null;
    }

    /// <summary>v0.60: the host sets how long a timer runs (0: no limit), in the lobby or after the game ended.</summary>
    public async Task SetTimerTime(int timerId, double seconds)
    {
        await WithOwnerRoom(async room =>
        {
            var problem = room.SetTimerTime(timerId, seconds);
            await PublishGame(room);
            return problem;
        });
    }

    /// <summary>The host picks one of the game's variants in the lobby (v0.43): the room is set up for it.</summary>
    public async Task SetVariant(string? variantId)
    {
        await WithOwnerRoom(async room =>
        {
            var problem = room.SetVariant(variantId, out var found);
            if (problem != null) return problem;
            room.Debugger?.ClearHistory();
            BotService.PersonActed(room);
            await _broadcast.RoomState(room);
            await _broadcast.Pictures(room);
            await PublishGame(room);
            return found.Count == 0 ? null : "Something to look at: " + string.Join(" ", found);
        });
    }

    /// <summary>Back to the lobby after a game ended (Change options): the game set up again, not started.</summary>
    public async Task BackToLobby()
    {
        await WithOwnerRoom(async room =>
        {
            if (room.SavedGame == null) return "There is no game yet.";
            if (room.Started && !room.Ended) return "The game is still being played.";
            room.Debugger?.ClearHistory();
            room.LoadGame(room.SavedGame);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>A player answers the question the rules wait on (the Ask action).</summary>
    /// <param name="question">v0.60: the number of the question it answers: a late answer never answers the next one.</param>
    public async Task Answer(string? value, int? question)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            var playerId = room.GetPlayerIdForUser(Me);
            problem = playerId == null ? "Only a player can answer." : room.RuleService.Answer(playerId.Value, value, question);
            if (problem == null) BotService.PersonActed(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null)
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    /// <summary>v0.59: a player goes back from the question the rules wait on, when it lets them (its Back button).</summary>
    /// <param name="question">The number of the question it is for.</param>
    public async Task GoBack(int? question)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            problem = room.GetPlayerIdForUser(Me) is { } player ? room.RuleService.GoBack(player, question) : "Only a player can go back.";
            if (problem == null) BotService.PersonActed(room);
            await PublishGame(room);
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null)
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    // ---- Bots (the room owner's test tool) ----

    /// <summary>Puts a bot in an empty player seat.</summary>
    public async Task AddBot(int playerId)
    {
        await WithOwnerRoom(async room =>
        {
            // v0.58: a new bot plays as well as the host last chose in this room
            if (room.LetBotPlay(playerId) is { } problem) return problem;
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>v0.58: a bot in every seat nobody plays.</summary>
    public async Task BotsInFreeSeats()
    {
        await WithOwnerRoom(async room =>
        {
            var free = room.Players.Where(p => room.GetUserIdForPlayer(p.Id) == null && room.GetBot(p.Id) == null).ToList();
            if (free.Count == 0) return "Every seat is taken.";
            foreach (var player in free) room.LetBotPlay(player.Id);
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    // ---- Seats (v0.58) ----

    /// <summary>The host lets people choose their own seat, or not (overrules what the game says).</summary>
    public async Task SetSeatsOpen(bool open)
    {
        await WithOwnerRoom(async room =>
        {
            room.SeatsOpenByHost = open;
            await _broadcast.RoomState(room);
            return null;
        });
    }

    /// <summary>The caller sits down in a free seat, or in one a bot plays: the host always may, others when seats are open.</summary>
    public async Task SitAt(int playerId)
    {
        await AtTheTable(room => room.SitDown(Me, playerId));
    }

    /// <summary>The caller stands up again, before the game starts (during it they leave the room instead).</summary>
    public async Task LeaveSeat()
    {
        await AtTheTable(room =>
        {
            if (room.GetUser(Me)?.IsRoomOwner != true)
            {
                if (!room.SeatsOpen) return "The host seats the players in this room.";
                if (room.Started && !room.Ended) return "The game is being played: to stop, leave the room.";
            }

            room.UnassignPlayerFromUser(Me);
            return null;
        });
    }

    /// <summary>Changes the caller's own seat (null: done, else why not) and tells everyone.</summary>
    private async Task AtTheTable(Func<Room, string?> change)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            problem = change(room);
            if (problem == null)
            {
                await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, room.GetUser(Me)!));
                await BroadcastRoomState(room);
                await PublishGame(room);
            }
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null) await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    /// <summary>
    /// Somebody who left during the game is in the room again: the seat is theirs and everyone is told. True: it was so.
    /// </summary>
    private async Task<bool> BackInTheirSeat(Room room)
    {
        if (room.Seats.For(Me) == null) return false;
        await room.Gate.WaitAsync();
        try
        {
            if (room.ComeBack(Me) == null) return false;
            BotService.PersonActed(room);
            await Clients.Caller.SendAsync("ReceiveUserInfo", UserInfoFor(room, room.GetUser(Me)!));
            await BroadcastRoomState(room);
            await PublishGame(room); // (the others are told: SeatNews)
            return true;
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>v0.58: how well a bot plays (null: every bot, and the ones still to come).</summary>
    public async Task SetBotLevel(int? playerId, string level)
    {
        await WithOwnerRoom(async room =>
        {
            var bots = playerId is { } one ? room.Bots.Where(b => b.PlayerId == one).ToList() : room.Bots;
            if (playerId != null && bots.Count == 0) return "No bot plays this seat.";
            var chosen = Card_Game_Engine.Engine.Bots.BotLevels.Get(level).Key;
            foreach (var bot in bots) bot.Level = chosen;
            if (playerId == null || room.Bots.All(b => b.Level == chosen)) room.BotLevel = chosen;
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>v0.58: how many moves bots make in a row before they wait for the host (null: they never do).</summary>
    public async Task SetBotMoveLimit(int? moves)
    {
        await WithOwnerRoom(async room =>
        {
            room.BotMoveLimit = moves is { } most ? Math.Clamp(most, 10, 1_000_000) : null;
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>v0.58: the bots stopped at the host's number of moves: they may make as many again.</summary>
    public async Task ContinueBots()
    {
        await WithOwnerRoom(async room =>
        {
            BotService.PersonActed(room);
            await PublishGame(room);
            return null;
        });
    }

    public async Task RemoveBot(int playerId)
    {
        await WithOwnerRoom(async room =>
        {
            if (room.Bots.RemoveAll(b => b.PlayerId == playerId) == 0) return "No bot plays this seat.";
            room.Seats.BotGone(playerId);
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

    /// <summary>v0.63: somebody whom the app plays comes into the room (<see cref="AppGuest"/>); the host seats them like any other.</summary>
    public async Task LetGuestIn(string name)
    {
        await WithOwnerRoom(async room =>
        {
            if (room.LetGuestIn(RoomsService.CleanName(name, room.Guests.Count + 1)) is { } problem) return problem;
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    public async Task SendGuestsAway()
    {
        await WithOwnerRoom(async room =>
        {
            foreach (var guest in room.Guests) room.SeatGuest(guest.Id, null);
            room.Guests.Clear();
            await _broadcast.RoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>v0.63: the cards that lie on top of the deck from now on (<see cref="Engine.Running.KnownCards"/>), only at a practice table.</summary>
    public async Task KnowCards(List<List<Engine.Running.KnownCard>>? rounds)
    {
        await WithOwnerRoom(room => Task.FromResult(room.KnownCards.Say(rounds)));
    }

    /// <summary>v0.63: the guest in this seat does one of its player actions.</summary>
    public Task<bool> HaveGuestDo(int playerId, int actionId) => HaveGuest(playerId, room => BotService.DoAction(room, playerId, actionId));

    /// <summary>v0.63: ... or moves a card by hand (<paramref name="card"/>: that one, if it is there).</summary>
    public Task<bool> HaveGuestMove(int playerId, int from, int to, Engine.Running.KnownCard? card) =>
        HaveGuest(playerId, room => BotService.DoMove(room, playerId, from, to, card));

    private async Task<bool> HaveGuest(int playerId, Func<Room, string?> play)
    {
        var did = false;
        await WithOwnerRoom(async room =>
        {
            if (room.GetBot(playerId)?.Guest == null) return "No guest plays this seat.";
            // (the host pressed nothing, so a refusal is the answer and no message on the host's screen)
            if (play(room) is not null) return null;
            did = true;
            await PublishGame(room);
            return null;
        });
        return did;
    }

    /// <summary>
    /// Runs the bot's current intention (checked again first). The room owner may approve any bot; a person
    /// seated with a bot may approve their own seat's bot.
    /// </summary>
    public async Task ApproveBotIntention(int playerId)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        var isOwner = room.GetUser(Me)?.IsRoomOwner == true;
        if (!isOwner && room.GetPlayerIdForUser(Me) != playerId)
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

    private async Task<bool> RefusedWhilePaused(Room room)
    {
        if (!room.IsPaused) return false;
        await Clients.Caller.SendAsync("ReceiveAlert", new Alert(room.IsAsking
            ? "The game waits for an answer first."
            : "The game is paused in the host's debugger.", AlertTypeEnum.Warning));
        return true;
    }

    // ---- Undo and Play as ----

    /// <summary>
    /// Takes back the last move or button press, with everything it set off (game setting "Allow undo"). The player
    /// who made it or the host may.
    /// </summary>
    public async Task Undo()
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room == null) return;
        string? problem;
        await room.Gate.WaitAsync();
        try
        {
            problem = room.Undo(Me);
            if (problem == null)
            {
                BotService.PersonActed(room);
                await PublishGame(room);
            }
        }
        finally
        {
            room.Gate.Release();
        }

        if (problem != null)
            await Clients.Caller.SendAsync("ReceiveAlert", new Alert(problem, AlertTypeEnum.Warning));
    }

    /// <summary>
    /// The host takes a seat in one click (null: watch as a spectator), to see the game as that player. A seat
    /// another person holds can't be taken; a bot seat can (the bot keeps playing it unless paused).
    /// </summary>
    public async Task PlayAs(int? playerId)
    {
        await WithOwnerRoom(async room =>
        {
            if (playerId is { } id)
            {
                if (room.GetPlayer(id) == null) return "There is no such seat.";
                var holder = room.GetUserIdForPlayer(id);
                if (holder != null && holder != Me)
                    return $"{room.GetUser(holder)?.Name ?? "Someone"} is playing {room.GetPlayer(id)!.Role}.";
                room.AssignPlayerToUser(Me, id);
            }
            else
            {
                room.UnassignPlayerFromUser(Me);
            }

            await BroadcastRoomState(room);
            await PublishGame(room);
            return null;
        });
    }

    // ---- Debugger (host only) ----

    /// <summary>Turns the debugger on in a mode (Step, Breakpoints), or off (0): off lets paused rules finish.</summary>
    public async Task DebugSetMode(int mode)
    {
        await WithOwnerRoom(async room =>
        {
            var debugMode = (Card_Game_Engine.Engine.Running.DebugModeEnum)mode;
            if (debugMode == Card_Game_Engine.Engine.Running.DebugModeEnum.Off)
            {
                if (room.Debugger != null)
                {
                    room.Debugger.Mode = Card_Game_Engine.Engine.Running.DebugModeEnum.Off;
                    room.Debugger.RuleBreakpoints.Clear();
                    room.Debugger.WatchedVariables.Clear();
                    room.RuleService.Continue();
                    // One last view so the panel shows "off", then the debugger stops watching.
                    await _broadcast.Debug(room);
                    room.Debugger = null;
                }
            }
            else
            {
                room.Debugger ??= new Card_Game_Engine.Engine.Running.DebugSession();
                room.Debugger.Mode = debugMode;
            }

            await PublishGame(room);
            return null;
        });
    }

    public async Task DebugSetBreakpoints(List<string> rulePaths, List<int> variableIds)
    {
        await WithOwnerRoom(async room =>
        {
            if (room.Debugger == null) return "Turn the debugger on first.";
            room.Debugger.RuleBreakpoints = rulePaths.Where(p => !string.IsNullOrWhiteSpace(p)).ToHashSet();
            room.Debugger.WatchedVariables = variableIds.ToHashSet();
            await _broadcast.Debug(room);
            return null;
        });
    }

    /// <summary>Runs the next waiting action, then stops again.</summary>
    public async Task DebugStep()
    {
        await WithOwnerRoom(async room =>
        {
            if (room.IsAsking) return "The rules wait for an answer: the players answer first.";
            if (!room.RuleService.Step()) return "Nothing is waiting to run.";
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>Runs the rest of this event (stopping again at a breakpoint).</summary>
    public async Task DebugContinue()
    {
        await WithOwnerRoom(async room =>
        {
            if (room.IsAsking) return "The rules wait for an answer: the players answer first.";
            if (!room.RuleService.Continue()) return "Nothing is waiting to run.";
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>Goes back to before the last action (or the last event), as it was then.</summary>
    public async Task DebugStepBack()
    {
        await WithOwnerRoom(async room =>
        {
            if (room.Debugger?.TakeLast() is not { } state) return "There is nothing to step back to.";
            state.Restore(room);
            room.Debugger.PauseReason = "Stepped back";
            room.Log.Pause("Stepped back");
            await PublishGame(room);
            return null;
        });
    }

    /// <summary>Runs a room-owner-only change inside the room's gate; a returned message is shown as a warning.</summary>
    private async Task WithOwnerRoom(Func<Room, Task<string?>> change)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        if (room?.GetUser(Me) is not { IsRoomOwner: true })
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only the room owner can do that.", AlertTypeEnum.Error));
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
        var room = _roomsService.GetRoomByUserId(Me);
        var currentUser = room!.GetUser(Me);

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
        if (targetUser == null && !room.SeatGuest(userId, playerId))
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert($"User not found in room", AlertTypeEnum.Error));
            return;
        }

        // Assign player
        if (targetUser != null) room.AssignPlayerToUser(userId, playerId);

        // Broadcast updated room state AND game object
        await BroadcastRoomState(room);
        await BroadcastGameObject(room);
    }

    public async Task UnassignPlayerFromUser(string userId)
    {
        var room = _roomsService.GetRoomByUserId(Me);
        var currentUser = room!.GetUser(Me);

        // Only room owner can unassign players
        if (currentUser == null || !currentUser.IsRoomOwner)
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert("Only the room owner can unassign players", AlertTypeEnum.Error));
            return;
        }

        // Check if user exists in room
        var targetUser = room.GetUser(userId);
        if (targetUser == null && !room.SeatGuest(userId, null))
        {
            await Clients.Caller.SendAsync("ReceiveAlert",
                new Alert($"User not found in room", AlertTypeEnum.Error));
            return;
        }

        // Unassign player
        if (targetUser != null) room.UnassignPlayerFromUser(userId);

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
