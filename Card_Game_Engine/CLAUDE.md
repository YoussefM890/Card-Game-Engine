# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Card Game Engine (CGE) is a full-stack multiplayer card game creation and playing platform.

- **Backend**: ASP.NET Core 7.0 (C#)
- **Frontend**: Angular 17 with Angular Material
- **Real-time Communication**: SignalR
- **Current Version**: v0.22+

## Build & Run Commands

### Backend (ASP.NET Core)
```bash
cd Card_Game_Engine
dotnet restore          # Restore NuGet packages
dotnet build            # Build solution
dotnet run              # Run dev server on http://localhost:5000
```

### Frontend (Angular)
```bash
cd ClientApp
npm install             # Install dependencies
npm start               # Run dev server on http://localhost:4200 (or: ng serve --hmr)
npm run build           # Production build
npm test                # Run unit tests via Karma (ng test)
```

### Docker
```bash
docker build -t card-game-engine .
docker run -p 80:80 card-game-engine
```

## Architecture

### Frontend-Backend Communication

SignalR hub connection from Angular to `http://localhost:5000/connect`:
- **Client**: `ClientApp/src/app/shared/services/signalr.service.ts`
- **Server**: `Controllers/GameEngineController.cs` (inherits from `Hub`)

Key SignalR methods:
- `CreateRoom()`, `JoinRoom(roomId)`, `LeaveRoom()` - Room management
- `CreateGame(createGame)` - Initialize game with players, grid, rules
- `InvokeExplicitAction(action)` - Execute game action
- `InvokeExplicitTrigger(triggerId)` - Trigger rules/effects
- `AssignPlayerToUser()`, `UnassignPlayerFromUser()` - Player assignment

Broadcast messages received by clients:
- `ReceiveGameObject` - Current game state
- `ReceiveUserInfo` - User's role and room assignment
- `ReceiveRoomState` - Room participants and status
- `ReceiveAlert` - Messages/notifications

### Core Concepts

**Players vs Users**: Players are game positions (Dealer, Player 1, etc.) defined by the creator. Users are connected people who get assigned to players by the room owner.

**Room System**: Max 3 rooms per server, max 5 users per room. Room owner controls game setup and player assignments.

**Card Visibility**: Grid cells have visibility rules (All/None/Specific Players). Cards have visibility types (Visible/Hidden/Cell-based/Specific Player). Each user receives filtered grid based on their assigned player.

**Rules Engine**: Triggers (GameStart, CardMoved, Score changes, Formulas, ManualTriggers) activate Actions (Shuffle, Move, AddScore, SetScore). Supports nested Inner Rules with AND/OR logic.

**Perspective System**: Players view grid from different angles (Top, Bottom, Left, Right) via `PerspectiveEnum`.

### Backend Structure

```
Controllers/
  GameEngineController.cs     # SignalR Hub - main entry point
Services/
  RoomsService.cs             # Room lifecycle (singleton)
  RuleService.cs              # Rule execution engine
  ActionService.cs            # Action processing
  CardContainerService.cs     # Card grid management
  PlayerService.cs            # Player state
  TriggerService.cs           # Trigger evaluation
Models/Global/
  Classes/Room.cs             # Central state - users, players, grid, rules
  Classes/GameObject.cs       # Serializable state sent to clients
  Classes/Player.cs, Card.cs, GridItem.cs, Rule.cs, Action.cs
  Enums/ActionEnum.cs, TriggerEnum.cs, CardVisibilityEnum.cs, PerspectiveEnum.cs
Functions/
  ActionFunctions.cs          # Action execution logic
  TriggerFunctions.cs         # Trigger evaluation logic
Utils/
  FormulaUtils.cs             # Formula expression evaluation
  FilterUtils.cs              # Card filtering
```

### Frontend Structure

```
ClientApp/src/app/
  home/                       # Home page (create/join room)
  create-game/                # Game creation interface
  play-game/                  # Game play interface
  guide/                      # Help/documentation
  shared/
    services/signalr.service.ts   # SignalR connection & RxJS observables
    guards/                   # Route guards (home, create-game, play-game)
    models/                   # TypeScript interfaces mirroring backend
  _reusable-components/
    grid/                     # Grid display
    card/                     # Card component
    rule/, trigger/, action/  # Rule builder components
    parameter/formula-builder-modal/  # Formula expression builder
```

### State Flow

1. User connects → SignalRService establishes connection
2. User creates/joins room → RoomsService manages Room object
3. Room owner configures game → CreateGame sent with Players, Grid, Rules, ManualTriggers, Cards
4. CardContainerService builds grid, RuleService loads rules
5. Room owner assigns Users to Players
6. Game starts → triggers evaluated by TriggerService/TriggerFunctions
7. Actions executed by ActionService → BroadcastGameObject sends state to all users
8. SignalRService receives updates → Angular components update via RxJS observables

## Key Files for Common Tasks

| Task | Files to Modify |
|------|-----------------|
| Add new trigger type | `TriggerEnum.cs`, `TriggerFunctions.cs`, frontend trigger component |
| Add new action type | `ActionEnum.cs`, `ActionFunctions.cs`, frontend action component |
| Modify room constraints | `RoomsService.cs` (maxRooms, maxUsersPerRoom) |
| Change ports/URLs | `appsettings.json`, `shared/services/config.service.ts`, `Program.cs` |
| Modify card visibility | `CardVisibilityEnum.cs`, `Room.GetTransferGrid()`, `GridItem.cs` |
| Add perspective | `PerspectiveEnum.cs`, `signalr.functions.ts` (rotateGrid) |
| Change UI theme | `custom-material-theme.scss`, `styles.scss` |

## Testing Multiplayer

Open multiple browser windows pointing to `http://localhost:4200` to simulate multiple users in the same room.
