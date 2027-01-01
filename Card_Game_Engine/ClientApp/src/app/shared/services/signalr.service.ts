import {GameVariantsService} from "./game-variants.service";
import {Injectable, inject, signal} from '@angular/core';
import {GameNote} from "../models/classes/game-note";
import * as signalR from '@microsoft/signalr';
import {BehaviorSubject, startWith, Subject, Subscription} from 'rxjs';
import {GameMessage, GameSound} from "../models/classes/game-message";
import {GameFilesService} from "../files/game-files.service";
import {FormArray, FormBuilder, FormGroup, Validators} from "@angular/forms";
import {Game as CreateGame} from "../../create-game/namespace/classes/game";
import {Action} from "../../play-game/namespace/classes/action";
import {Game as PlayGame} from "../../play-game/namespace/classes/game";
import {ManualTrigger} from "../../create-game/namespace/classes/manual-trigger";
import {ConfigService} from "./config.service";
import {Router} from "@angular/router";
import {RoleEnum} from "../models/enums/role.enum";
import {UserInfo} from "../models/classes/user-info";
import {MatSnackBar} from "@angular/material/snack-bar";
import {Alert} from "../models/classes/alert";
import {AlertTypeEnum, AlertTypeEnumClass} from "../models/enums/alert-type.enum";
import {SoundService} from "./sound.service";
import {PerspectiveEnum, RotationsNeeded} from "../../create-game/namespace/enums/perspective.enum";
import {Player} from "../../create-game/namespace/classes/player";
import {User} from "../../play-game/namespace/classes/user";
import {RoomState} from "../models/classes/room-state";
import {placeCells, rotateGrid, turnSpots} from "./signalr.functions";
import {turnedBoard} from "../functions/board-size";
import {defaultScoreVariable} from "../../create-game/namespace/classes/variable";
import {emptyPermissions} from "../../create-game/namespace/classes/move-permission";
import {EarlyMoves} from "../../play-game/namespace/classes/early-move";
import {BotModeEnum, BotPanel} from "../../play-game/namespace/classes/moves";
import {DebugModeEnum, DebugView} from "../../play-game/namespace/classes/debug";
import {LibraryLink, MyGamesService, MyGameSource} from "./my-games.service";
import {AppState, AppStateService} from "./app-state.service";
import {applyGameToForm, parseGameJson} from "../../create-game/import-rules/game-json";
import {apart, keptParts, rememberedInTab, rememberForTab} from "../files/kept-parts";
import {filterDictBySize} from "../functions/global";
import {GridItem} from "../../create-game/namespace/classes/grid-item";
import {roomPictures} from "../../_reusable-components/card/card-visuals";
import {receiveCardShows} from "../card-values/card-shows";
import {CardShowView} from "../card-values/model";
import {normalizePictures, toGamePictures} from "../../create-game/namespace/classes/card-pictures";

/** A game to put in the room being created (library, My games), and what to do with it. */
export interface RoomGame {
  game: any;
  /** Straight to the lobby (Play) instead of the builder (Edit / Start from this game). */
  play: boolean;
  /** The My games entry it is (Play/Edit there), or where a new entry would come from. */
  entryId?: string;
  source?: MyGameSource;
  /** v0.62: the Library game it is, so its owner can put it back changed. */
  library?: LibraryLink;
  /** Save & play keeps it in My games (not when just playing a library game). */
  remember?: boolean;
  /** v0.63: a room to practise in (the tutorial): its game is never kept in My games, however much it is changed. */
  practice?: boolean;
}

/** v0.63: no room to practise in came. "full": all of them are in use; "closed": none is made for a moment. */
export class NoPracticeRoom extends Error {
  constructor(readonly why: 'full' | 'closed') { super('no room to practise in: ' + why); }
}

export type ConnectionState = 'connecting' | 'connected' | 'reconnecting';

const NAME_KEY = 'cge.playerName';
const SECRET_KEY = 'cge.playerSecret';
const PRACTICE_KEY = 'cge.practice';

/** This tab's secret player id: kept across reloads of the tab, never shown to anyone (see PlayerIdentity.cs). */
function playerSecret(): string {
  let secret = sessionStorage.getItem(SECRET_KEY);
  if (!secret) {
    // randomUUID needs HTTPS or localhost; getRandomValues also works on a plain-http LAN address.
    secret = Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2, '0')).join('');
    sessionStorage.setItem(SECRET_KEY, secret);
  }
  return secret;
}

@Injectable({
  providedIn: 'root'
})
export class SignalRService {
  private fb = inject(FormBuilder);
  private configService = inject(ConfigService);
  private router = inject(Router);
  private snackbar = inject(MatSnackBar);
  private sound = inject(SoundService);
  private app = inject(AppStateService);
  private gameFiles = inject(GameFilesService);
  private myGames = inject(MyGamesService);
  private variants = inject(GameVariantsService);
  /** Set while an invite page's room could not be joined (closed or full): the server's own sentence. */
  readonly roomNotFound = signal<{ why: 'closed' | 'full' | 'practice', say: string } | null>(null);
  private lastAlertMessage = '';
  /** The game waiting for the room being created (see createRoomWith). */
  private pendingGame: RoomGame | null = null;
  /** Whether Save & play keeps this game in My games (off while playing a library game as it is). */
  private rememberGame = true;
  /** v0.63: the room is one to practise in, as the server says (the tab keeps it, so a reload doesn't show all for a moment). */
  readonly practice = signal(sessionStorage.getItem(PRACTICE_KEY) === 'yes');
  /** v0.63: that room is gone (the server restarted, or he was away too long): Sam's part of the first page says it, until there is a room again. */
  readonly practiceGone = signal(false);
  /** v0.63: another game was put in the builder's form: a builder that is open shows it. */
  readonly gamePlaced$ = new Subject<void>();
  /** v0.63: the builder's game is at the table now, as it is. */
  readonly gameSent$ = new Subject<void>();

  private setPractice(on: boolean) {
    if (on) sessionStorage.setItem(PRACTICE_KEY, 'yes'); else sessionStorage.removeItem(PRACTICE_KEY);
    this.practice.set(on);
  }

  /**
   * The builder page the host was on, per room, so going Play → Build opens it again (the builder is rebuilt on
   * every visit). Typed loosely here to keep the service free of builder types.
   */
  private builderPage: { roomId: string, page: string } | null = null;

  /** The builder page to open: the last one in this room, else null (the builder picks its own start). */
  lastBuilderPage(): string | null {
    const roomId = this.userInfo?.roomId;
    return roomId && this.builderPage?.roomId === roomId ? this.builderPage.page : null;
  }

  rememberBuilderPage(page: string) {
    const roomId = this.userInfo?.roomId;
    if (roomId) this.builderPage = {roomId, page};
  }
  /** True until this page has entered a room: a host coming back after a reload gets the room's game back. */
  private freshPage = true;

  private baseUrl: string;
  private hubConnection: signalR.HubConnection;

  private gameSubject = new BehaviorSubject<PlayGame>(new PlayGame());
  private ManualTriggerSubject = new BehaviorSubject<ManualTrigger[]>([]);
  public game$ = this.gameSubject.asObservable();
  /** v0.56: what this player's taps would move first, sent a moment after the update it is for. */
  readonly earlyMoves$ = new Subject<EarlyMoves>();
  public ManualTrigger$ = this.ManualTriggerSubject.asObservable();
  private userInfoSubject = new BehaviorSubject<UserInfo>(
    null
    // {
    //   roomId: 'static room id',
    //   role: RoleEnum.Player1,
    //   isRoomOwner: true,
    // }
  );
  public createGameForm: FormGroup;
  private PlayersSubject = new BehaviorSubject<Player[]>([]);
  public Players$ = this.PlayersSubject.asObservable();
  // Feature module keys chosen in the builder (null until defaults are applied) and the rules being built.
  private ModulesSubject = new BehaviorSubject<string[] | null>(null);
  public Modules$ = this.ModulesSubject.asObservable();
  private DraftSubject = new BehaviorSubject<any>(null);
  /** The whole game being built (form value), for things that depend on rules, players and teams. */
  public Draft$ = this.DraftSubject.asObservable();
  private UsersSubject = new BehaviorSubject<User[]>([]);
  public userInfo$ = this.userInfoSubject.asObservable();
  public Users$ = this.UsersSubject.asObservable();
  private roomStateSubject = new BehaviorSubject<RoomState | null>(null);
  public roomState$ = this.roomStateSubject.asObservable();
  private connectionIdSubject = new BehaviorSubject<string | null>(null);
  /** The bot panel (room owner only). */
  private botPanelSubject = new BehaviorSubject<BotPanel | null>(null);
  public botPanel$ = this.botPanelSubject.asObservable();
  /**
   * v0.43: what the game told its host while it was played (steps that broke, rules that miss new values). Kept
   * behind the play screen's notes button; the server sends the whole list whenever it changes.
   */
  readonly gameNotes = signal<GameNote[]>([]);
  /** The debugger panel (room owner only, while the debugger is on). */
  private debugSubject = new BehaviorSubject<DebugView | null>(null);
  public debug$ = this.debugSubject.asObservable();
  /** Messages rules send to this player (Show Message action); not kept, so late subscribers miss old ones. */
  private gameMessageSubject = new Subject<GameMessage>();
  public gameMessage$ = this.gameMessageSubject.asObservable();
  private gameSoundSubject = new Subject<GameSound>();
  /** v0.57: a rule plays a sound (Play Sound), heard once the board reaches its step. */
  public gameSound$ = this.gameSoundSubject.asObservable();

  private manualTriggersSubscription: Subscription;
  public connectionId$ = this.connectionIdSubject.asObservable();
  private playersSubscription: Subscription;
  private gameShapeSubscription: Subscription;

  constructor() {
    // Same origin: the backend serves the app, and the dev server (ng serve, any port) forwards /connect to it.
    this.baseUrl = this.configService.baseUrl;
    this.buildCreateGameForm()
  }

  public invokeExplicitTrigger(trigger: any): Promise<void> {
    return this.hubConnection.invoke('InvokeExplicitTrigger', trigger);
  }

  /**
   * A click on a card (index = its place in the cell, 0 = top) or on a cell (index null) for a player action.
   * cardId: the card the player saw there (null when face down). actionId: the action chosen from a menu.
   */
  public pickCard(cell: number, index: number | null, cardId: number | null, actionId: number | null, doubleClick: boolean): Promise<void> {
    return this.hubConnection.invoke('PickCard', cell, index, cardId, actionId, doubleClick);
  }

  /** v0.39: the player dragged a card of a cell that lets players reorder to another place (0 = the top). */
  public reorderCard(cell: number, cardId: number, toIndex: number) {
    this.hubConnection.invoke('ReorderCard', cell, cardId, toIndex);
  }

  /** v0.54: what the game at the table is and how it is played (null: it does not say). */
  public async howToPlay(): Promise<{ description?: string | null, text?: string | null } | null> {
    return await this.hubConnection.invoke('HowToPlay') ?? null;
  }

  /** v0.62: a key of the game was pressed; the server says what it does now (nothing, when it can't be used). */
  public pressKey(key: string): Promise<void> {
    return this.hubConnection.invoke('PressKey', key);
  }

  public confirmPicks(): Promise<void> {
    return this.hubConnection.invoke('ConfirmPicks');
  }

  public cancelPicks() {
    this.hubConnection.invoke('CancelPicks');
  }

  /** The host picks one of the game's variants in the lobby (v0.43). */
  public setVariant(variantId: string) {
    this.hubConnection.invoke('SetVariant', variantId);
  }

  /** The host chooses one of the game's options in the lobby (v0.41). */
  public setOption(variableId: number, value: string) {
    this.hubConnection.invoke('SetOption', variableId, value);
  }

  /** After a game ended: back to the lobby to change the options (host only). */
  public backToLobby() {
    this.hubConnection.invoke('BackToLobby');
  }

  /** Answers the question the rules wait on (Ask); its number, so an answer that comes late never answers the next one. */
  public answer(value: string, question: number | null) {
    this.hubConnection.invoke('Answer', value, question);
  }

  /** v0.59: back from this question: to the one before it, or to the table as it was before the button or move that led here. */
  public goBack(question: number | null) {
    this.hubConnection.invoke('GoBack', question);
  }

  /** v0.60: how fast cards move on this screen when the player chose it (null: as the game says): timers wait until they were seen. */
  public setMoveSpeed(speed: string | null) {
    this.hubConnection.invoke('SetMoveSpeed', speed);
  }

  /** v0.60: the host says in the lobby how long a timer runs (seconds; 0: no limit). */
  public setTimerTime(timerId: number, seconds: number) {
    this.hubConnection.invoke('SetTimerTime', timerId, seconds);
  }

  /** Play again / Restart (host only): the saved game is set up again and started. */
  public restartGame() {
    this.hubConnection.invoke('RestartGame');
  }

  /** Where the connection stands, for the "Reconnecting…" bar. */
  private connectionStateSubject = new BehaviorSubject<ConnectionState>('connecting');
  public connectionState$ = this.connectionStateSubject.asObservable();
  private connected: Promise<void>;

  /**
   * Connects to the server. The tab's secret player id (sessionStorage) goes with every connection, so the
   * server knows a reconnect or a reload is the same person and gives them back their room and seat. Each tab
   * has its own id, so two tabs are two people (as when testing with several windows).
   */
  public startConnection = () => {
    this.hubConnection = new signalR.HubConnectionBuilder()
      .withUrl(this.baseUrl + '/connect?pid=' + encodeURIComponent(playerSecret()))
      // Keep trying: the server keeps a dropped person's seat for 2 minutes.
      .withAutomaticReconnect({nextRetryDelayInMilliseconds: c => [0, 2000, 5000][c.previousRetryCount] ?? 5000})
      .build();

    this.hubConnection.serverTimeoutInMilliseconds = 1200000
    // Listeners first: the server sends a returning person their room as soon as the connection opens.
    this.userConnectedListener();
    this.receiveMessageListener();
    this.receiveGameObjectListener();
    this.receiveUserInfoListener();
    this.receiveErrorMessageListener();
    this.userJoinedRoomListener();
    this.userLeftRoomListener();
    this.receiveAlertListener();
    this.receiveUsersListener();
    this.receiveRoomStateListener();
    this.hubConnection.on('ReceiveAppState', (state: AppState) => this.app.state.set(state));
    this.hubConnection.on('ReceiveBotPanel', (panel: BotPanel) => this.botPanelSubject.next(panel));
    this.hubConnection.on('ReceiveGameNotes', (notes: GameNote[]) => this.gameNotes.set(notes ?? []));
    this.hubConnection.on('ReceiveDebug', (view: DebugView) =>
      this.debugSubject.next(view.mode === DebugModeEnum.Off ? null : view));
    this.hubConnection.on('ReceiveGameMessage', (message: GameMessage) => this.gameMessageSubject.next(message));
    this.hubConnection.on('ReceiveSavedGame', (game: any) => {
      // Only right after a reload: otherwise the builder may hold changes the host hasn't saved yet.
      if (!this.freshPage || !game) return;
      applyGameToForm(this.createGameForm, this.fb, parseGameJson(JSON.stringify({...rememberedInTab(), ...game})));
      // The builder opens on the variant the room plays
      this.variants.roomPlays(this.gameSubject.value?.variantId ?? '', true);
    });
    // The loaded game's own card pictures: once per game and per join, never with a move
    this.hubConnection.on('ReceivePictures', (pictures: any) =>
      roomPictures.set(toGamePictures(normalizePictures(pictures))));
    // v0.55: how the values on its cards look, the same way
    this.hubConnection.on('ReceiveCardShows', (views: CardShowView[] | null) => receiveCardShows(views));
    // v0.57: the game's own files (a table picture, sounds, music), and the sounds its rules play
    this.hubConnection.on('ReceiveFiles', (files: any) => this.gameFiles.receive(files, !!this.userInfo?.isRoomOwner, playerSecret(),
      problem => this.snackbar.open(problem, 'Close', {duration: 9000, panelClass: AlertTypeEnumClass[AlertTypeEnum.Warning]})));
    this.hubConnection.on('ReceiveGameSounds', (sounds: GameSound[]) => sounds.forEach(sound => this.gameSoundSubject.next(sound)));
    this.hubConnection.on('ReceiveNoRoom', () => this.noRoom());
    this.hubConnection.on('ReceiveRoomNotFound', (why: 'closed' | 'full' | 'practice') => {
      // An invite page says it itself (the alert that came just before is shown there, not as a snack bar); the
      // home page's own Join field keeps the snack bar.
      if (this.router.url.startsWith('/join')) {
        this.snackbar.dismiss();
        this.roomNotFound.set({why, say: this.lastAlertMessage});
        this.lastAlertMessage = '';
      }
    });

    this.hubConnection.onreconnecting(() => this.connectionStateSubject.next('reconnecting'));
    this.hubConnection.onreconnected(() => {
      this.connectionStateSubject.next('connected');
      this.getConnectionId();
    });
    // Automatic reconnect gave up (or never got going): start over in a moment.
    this.hubConnection.onclose(() => {
      this.connectionStateSubject.next('reconnecting');
      setTimeout(() => this.connect(), 5000);
    });
    this.connect();
  }

  /**
   * The server doesn't have us in a room. A page that still shows one (a reconnect after the server restarted
   * or after our seat was given up, or a reload of the table) goes home; the home page and invite links stay.
   */
  private noRoom() {
    // (v0.63: on every page, also right after a reload, when no room is shown yet: what the tab kept of a room to practise in is over)
    const practised = this.practice();
    if (practised) {
      this.setPractice(false);
      this.practiceGone.set(true);
    }
    const url = this.router.url;
    if (!this.userInfo && !url.startsWith('/play') && !url.startsWith('/create')) return;
    if (!practised) this.snackbar.open('That room has closed (the server restarted or you were away too long).', '', {
      duration: 5000,
      panelClass: AlertTypeEnumClass[AlertTypeEnum.Warning],
    });
    this.resetRoom();
  }

  private connect() {
    this.connected = this.hubConnection.start()
      .then(() => {
        this.connectionStateSubject.next('connected');
        this.getConnectionId();
      })
      .catch(err => {
        console.log('Error while starting connection: ' + err);
        this.connectionStateSubject.next('reconnecting');
        setTimeout(() => this.connect(), 5000);
        throw err;
      });
  }

  /** Calls a hub method once the connection is up (an invite link can be opened before it is). */
  private async whenConnected(): Promise<void> {
    while (this.hubConnection?.state !== signalR.HubConnectionState.Connected) {
      try {
        await this.connected;
      } catch {
        await new Promise(r => setTimeout(r, 1000));
      }
    }
  }

  /** The name this person plays under (remembered in this browser). */
  get playerName(): string {
    return localStorage.getItem(NAME_KEY) ?? '';
  }

  set playerName(name: string) {
    localStorage.setItem(NAME_KEY, (name ?? '').trim());
  }

  /** Changes the name the others see in this room, and remembers it for next time. */
  public async rename(name: string) {
    const clean = (name ?? '').trim();
    if (!clean) return;
    this.playerName = clean;
    await this.whenConnected();
    await this.hubConnection.invoke('Rename', clean);
  }

  /** v0.58: this person plays in a game that runs: who leaves now finds their seat again. */
  public get playsNow(): boolean {
    const game = this.gameSubject.value;
    return !!game?.started && !game.ended && !!game.userAssignments?.some(a => a.userId === this.connectionId && a.playerId !== null);
  }

  public leaveRoom() {
    this.hubConnection.invoke('LeaveRoom');
    this.resetRoom()
  }

  public stopConnection = () => {
    if (this.hubConnection && this.hubConnection.state === signalR.HubConnectionState.Connected) {
      this.hubConnection.stop()
        .then(() => console.log('Connection stopped'))
        .catch(err => console.log('Error while stopping connection: ' + err));
    }
  }

  // Emitters
  /** v0.62: the owner stopped new rooms for a moment (the server refuses them too). */
  private checkRooms() {
    if (!this.app.state().rooms) throw new Error('no new rooms can be made for a moment. Try again in a few minutes.');
  }

  public createRoom = async () => {
    this.checkRooms();
    rememberForTab({});
    this.pendingGame = null;
    this.myGames.startNew('built');
    this.rememberGame = true;
    await this.whenConnected();
    await this.hubConnection.invoke('CreateRoom', this.playerName);
  }

  public joinRoom = async (roomId: string) => {
    const from = this.userInfo?.roomId;
    await this.whenConnected();
    // Only an alert that answers this join may be shown as its reason (see ReceiveRoomNotFound)
    this.lastAlertMessage = '';
    await this.hubConnection.invoke('JoinRoom', roomId.trim(), this.playerName);
    if (this.userInfo?.roomId !== from) rememberForTab({}); // (who isn't let in stays in the room they have)
  }

  /** Creates a room with a game already in it: to the lobby (Play) or into the builder (Edit, Start from). */
  public createRoomWith = async (roomGame: RoomGame) => {
    this.checkRooms();
    rememberForTab({});
    this.pendingGame = roomGame;
    await this.whenConnected();
    const why = await this.hubConnection.invoke(roomGame.practice ? 'CreatePracticeRoom' : 'CreateRoom', this.playerName);
    if (this.pendingGame === roomGame) this.pendingGame = null; // (no room came: its game doesn't land in another one)
    if (why) throw new NoPracticeRoom(why);
  }

  /** The room just created is ours: put the waiting game in the builder, and start it if asked. */
  private placePendingGame() {
    const pending = this.pendingGame;
    this.pendingGame = null;
    if (!pending) return false;
    this.placeInRoom(pending);
    return true;
  }

  /**
   * Puts a game in the room we host, replacing the one there: to the lobby with everyone (Play) or into the
   * builder (Edit). Used for a new room and when the host picks another library game from inside the room.
   */
  public openGameInRoom(pending: RoomGame) {
    // (v0.63: a room is one to practise in for good, and friends can't join it: any other game gets a room of its own)
    if (this.practice() !== !!pending.practice) return void this.createRoomWith(pending);
    this.placeInRoom(pending);
  }

  private placeInRoom(pending: RoomGame) {
    this.putInForm(pending.game);
    if (pending.entryId) this.myGames.continueEntry(pending.entryId); else this.myGames.startNew(pending.source ?? 'import', pending.library);
    this.rememberGame = pending.remember !== false;
    if (pending.play) {
      this.saveAndPlay();
    } else {
      this.gamePlaced$.next();
      this.router.navigate(['/create']);
    }
  }

  private putInForm(game: any) {
    applyGameToForm(this.createGameForm, this.fb, parseGameJson(JSON.stringify(game)));
  }

  /** v0.63: another state of the same game in the builder (the tutorial writes a rule, or takes a step back); the page stays. */
  public putInBuilder({openWay, ...game}: any) {
    this.putInForm(game);
    this.variants.cameBack(openWay ?? null);
    this.gamePlaced$.next();
  }

  /** ... and the game in the builder as a text that `putInBuilder` can take again, also while a variant is open. */
  public inBuilder(): string {
    const openWay = this.variants.openWay();
    return JSON.stringify(openWay ? {...this.createGameForm.value, openWay} : this.createGameForm.value);
  }

  /** v0.63: opens a variant (or the game itself, '') as its button above the pages does. */
  public async openVariant(id: string) {
    if (await this.variants.open(this.createGameForm, id)) this.gamePlaced$.next();
  }

  /**
   * Save & play: sends the builder's game to the room and opens the lobby. The game is kept in My games
   * (unless it's a library game played as it is).
   */
  public async saveAndPlay() {
    // v0.43: the whole file goes to the room (the game with its variants as differences). A game sent to a room
    // starts at the game itself; when a variant was being edited, the room is then set to that one
    const form = await this.variants.file(this.createGameForm) as CreateGame;
    if (!form) {
      this.snackbar.open('The open variant could not be saved: ' + this.variants.problems().join(' '), 'OK', {duration: 8000});
      return;
    }
    form.grid = filterDictBySize<number, GridItem>(form.grid, form.width * form.height);
    if (this.rememberGame && !this.practice()) {
      this.myGames.saveFromBuilder(form).catch(e => console.warn('Could not save to My games', e));
    }
    // v0.49: the server may refuse the game (a name written alone where a variable and a column share the name): then the
    // builder opens (from Home too), its alert says why and Checks lists every place
    // (the table has no use for what this version doesn't know of the file: it stays in this browser)
    // (v0.63: a practice game is the tutorial's, which the server neither keeps nor counts)
    const origin = this.practice() ? {source: 'tutorial'} : await this.myGames.origin(!this.rememberGame).catch(() => null);
    if (origin) void this.tell('GameFrom', origin);
    const way = this.variants.awaited = this.variants.editing();
    if (await this.createGame(apart(this.createGameForm, form).game)) {
      this.variants.awaited = null;
      if (!this.router.url.startsWith('/create')) this.router.navigate(['/create']);
      return;
    }
    rememberForTab(keptParts(this.createGameForm));
    this.gameSent$.next();
    void (way ? this.hubConnection.invoke('SetVariant', way) : Promise.resolve()).finally(() => this.variants.awaited = null);
    this.router.navigate(['/play']);
  }

  /** Something changed the game in the builder: from now on it's the player's own copy. */
  public markGameEdited() {
    this.rememberGame = true;
  }

  /** Sends the game to the room. Resolves to null when it is at the table, else to why it wasn't sent. */
  public async createGame(game: CreateGame): Promise<string | null> {
    console.log('Creating game:', game);
    try {
      return await this.hubConnection.invoke<string | null>('CreateGame', game) ?? null;
    } catch (e) {
      // The connection dropped or the server failed: said, and the game stays where it is being made
      const why = `The game couldn't be sent to the table: ${e instanceof Error ? e.message : e}`;
      this.snackbar.open(why, 'OK', {duration: 8000});
      return why;
    }
  }

  /** A card the player can't see, taken by hand: named by its place in its cell (0 = the top card). */
  public moveCardAt(from: number, to: number, visibility: number, position: number, place: number | null = null): Promise<void> {
    return this.hubConnection.invoke('MoveCardAt', from, to, visibility, position, place);
  }

  public invokeExplicitAction(action: Action): Promise<void> {
    return this.hubConnection.invoke('InvokeExplicitAction', action);
  }

  // Bots (room owner's test tool)
  public addBot(playerId: number) {
    this.hubConnection.invoke('AddBot', playerId);
  }

  public removeBot(playerId: number) {
    this.hubConnection.invoke('RemoveBot', playerId);
  }

  public setBotMode(playerId: number, mode: BotModeEnum, delaySeconds: number) {
    this.hubConnection.invoke('SetBotMode', playerId, mode, delaySeconds);
  }

  /** v0.63: somebody whom the app plays comes into the room (the tutorial's Sam); the host seats them like any other. */
  public letGuestIn(name: string) {
    this.hubConnection.invoke('LetGuestIn', name);
  }

  public sendGuestsAway() {
    this.hubConnection.invoke('SendGuestsAway');
  }

  /** v0.63: the cards on top of the deck from now on, round by round, at a practice table (none: the deck as it comes). */
  public knowCards(rounds: readonly (readonly { value: number, suit: number }[])[]) {
    this.hubConnection.invoke('KnowCards', rounds);
  }

  /** The guest in this seat does one of its player actions. False: it doesn't work now (nobody is told). */
  public haveGuestDo(playerId: number, actionId: number): Promise<boolean> {
    return this.hubConnection.invoke('HaveGuestDo', playerId, actionId);
  }

  /** ... or moves a card by hand (`card`: that one, if it is there). */
  public haveGuestMove(playerId: number, from: number, to: number, card: { value: number, suit: number } | null): Promise<boolean> {
    return this.hubConnection.invoke('HaveGuestMove', playerId, from, to, card);
  }

  /** v0.58: how well a bot plays (null: every bot, and the ones still to come). */
  public setBotLevel(playerId: number | null, level: string) {
    this.hubConnection.invoke('SetBotLevel', playerId, level);
  }

  /** v0.58: bot moves in a row before they wait for the host (null: they never do). */
  public setBotMoveLimit(moves: number | null) {
    this.hubConnection.invoke('SetBotMoveLimit', moves);
  }

  public continueBots() {
    this.hubConnection.invoke('ContinueBots');
  }

  public botsInFreeSeats() {
    this.hubConnection.invoke('BotsInFreeSeats');
  }

  // Seats (v0.58): the host always, the others when seats are open
  public sitAt(playerId: number) {
    this.hubConnection.invoke('SitAt', playerId);
  }

  public leaveSeat() {
    this.hubConnection.invoke('LeaveSeat');
  }

  public setSeatsOpen(open: boolean) {
    this.hubConnection.invoke('SetSeatsOpen', open);
  }

  public approveBotIntention(playerId: number) {
    this.hubConnection.invoke('ApproveBotIntention', playerId);
  }

  // ---- Debugger, undo, play as (v0.31) ----

  public debugSetMode(mode: DebugModeEnum) {
    this.hubConnection.invoke('DebugSetMode', mode);
  }

  public debugSetBreakpoints(rulePaths: string[], variableIds: number[]) {
    this.hubConnection.invoke('DebugSetBreakpoints', rulePaths, variableIds);
  }

  public debugStep() {
    this.hubConnection.invoke('DebugStep');
  }

  public debugContinue() {
    this.hubConnection.invoke('DebugContinue');
  }

  public debugStepBack() {
    this.hubConnection.invoke('DebugStepBack');
  }

  public undo() {
    this.hubConnection.invoke('Undo');
  }

  /** The host takes a seat (null: watch as a spectator). */
  public playAs(playerId: number | null) {
    this.hubConnection.invoke('PlayAs', playerId);
  }

  public rerollBotIntentions() {
    this.hubConnection.invoke('RerollBotIntentions');
  }

  // Methods to invoke server-side player assignment
  public assignPlayerToUser(userId: string, playerId: number) {
    this.hubConnection.invoke('AssignPlayerToUser', userId, playerId);
  }

  public unassignPlayerFromUser(userId: string) {
    this.hubConnection.invoke('UnassignPlayerFromUser', userId);
  }

  /** Tells the server something nobody waits for (v0.62, the owner's numbers): without a connection it is simply not told. */
  public tell(method: string, ...what: unknown[]): Promise<boolean> {
    if (this.hubConnection?.state !== signalR.HubConnectionState.Connected) return Promise.resolve(false);
    return this.hubConnection.invoke(method, ...what).then(() => true, () => false);
  }

  private resetRoom() {
    rememberForTab({});
    this.setPractice(false);
    this.router.navigate(['/home']);
    this.buildCreateGameForm();
    this.userInfoSubject.next(null);
    this.gameSubject.next(new PlayGame());
    this.botPanelSubject.next(null);
    this.gameNotes.set([]);
  }


  // Listeners
  private userConnectedListener = () => {
    this.hubConnection.on('UserConnected', (userNumber: number | string) => {
      console.log('User connected:', userNumber);
    });
  }


  private receiveMessageListener = () => {
    this.hubConnection.on('ReceiveMessage', (message: string) => {
      console.log('Received message :', message);
    });
  }

  private receiveUserInfoListener = () => {
    this.hubConnection.on('ReceiveUserInfo', (userInfo: UserInfo) => {
      if (userInfo) {
        this.setPractice(!!userInfo.practice);
        this.practiceGone.set(false);
      }
      if (userInfo == null) {
        this.resetRoom()
      } else if (userInfo.isRoomOwner && this.placePendingGame()) {
        // A room made for a library or My games game: placePendingGame went to the builder or the lobby.
      } else if (/^\/(manage|what-we-keep)\b/.test(location.pathname)) {
        // The owner's page, or what the server keeps, beside a room that stays open. (Not router.url: right after a reload the page is still on its way.)
      } else if (!this.router.url.startsWith('/create') && !this.router.url.startsWith('/play')) {
        // Entering a room (or coming back to it after a reload); someone already in it stays where they are.
        userInfo.isRoomOwner && !userInfo.hasGame ? this.router.navigate(['/create']) : this.router.navigate(['/play']);
      }
      if (userInfo) this.freshPage = false;
      this.userInfoSubject.next(userInfo);
      console.log('Received room:', userInfo);
    });
  }

  private buildCreateGameForm() {
    this.createGameForm = this.fb.group(
      {
        rules: this.fb.array([]),
        width: 9,
        height: 5,
        startingDeck: this.fb.array([]),
        // The game's changes to Rank, Suit and Color (null = the standard ones).
        cardColumns: [null],
        pictures: [null],
        // v0.57: the game's own files (table pictures, sounds, music): what they are, never their bytes
        files: [null],
        // v0.59: the game's own effects (null = none)
        effects: [null],
        // v0.55: the values drawn on the cards (null = none)
        cardShows: [null],
        startingPosition: 0,
        grid: {},
        manualTriggers: this.fb.array([]),
        players: this.fb.array([this.buildDefaultPlayer()]),
        modules: [null],
        teams: [[]],
        variables: [[defaultScoreVariable()]],
        permissions: [emptyPermissions()],
        name: [''],
        // v0.44: what the game is and how it is played, in words (the AI reads it; asked once in the AI chat)
        description: [''],
        // v0.54: how it is played, for the players ("How to play" on the table)
        howToPlay: [''],
        appearance: [{}],
        board: [null],
        allowUndo: [false],
        // v0.58: what counts for bots that think ahead (a formula), and whether people choose their own seat
        botGoal: [''],
        playersChooseSeats: [false],
        tests: [[]],
        variants: [[]],
        variantsLabel: [''],
        baseName: [''],
        // v0.53: the checker's suspicions the person marked as safe (by their words)
        safeChecks: [[]],
      });
    // this.createGameForm = JsonToForm(defaultGameObject);
    this.listenToPlayers();
    this.listenToManualTriggers();
    this.listenToGameShape();
  }

  private receiveErrorMessageListener = () => {
    this.hubConnection.on('ReceiveError', (error: string) => {
    });
  }

  private userJoinedRoomListener = () => {
    this.hubConnection.on('UserJoinedRoom', (userId: string) => {
    });
  }
  private userLeftRoomListener = () => {
    this.hubConnection.on('UserLeftRoom', (userId: string) => {
    });
  }

  private receiveAlertListener() {
    this.hubConnection.on('ReceiveAlert', (alert: Alert) => {
      console.log('Received alert:', alert);
      console.log('Alert type:', AlertTypeEnumClass[alert.type])
      if (alert.type === AlertTypeEnum.Error || alert.type === AlertTypeEnum.Warning) this.sound.play('refused');
      this.lastAlertMessage = alert.message;
      this.snackbar.open(alert.message, '', {
        duration: alert.type === AlertTypeEnum.Error || alert.type === AlertTypeEnum.Warning ? 6000 : Math.max(3000, alert.message.length * 65),
        panelClass: AlertTypeEnumClass[alert.type],
      });
    });
  }

  private buildDefaultPlayer(): FormGroup {
    return this.fb.group({
      id: [-1, [Validators.required]],
      role: ["Player 1", [Validators.required]],
      description: [null],
      perspective: [PerspectiveEnum.Bottom, [Validators.required]],
      teamId: [null],
    });
  }

  private receiveGameObjectListener = () => {
    this.hubConnection.on('ReceiveGameObject', (gameObject: PlayGame) => {
      gameObject.receivedAt = Date.now();
      console.log('Received game object:', gameObject);
      gameObject.built = {columns: gameObject.width, rows: gameObject.height};
      // Transform grid based on player's perspective
      const myAssignment = gameObject.userAssignments.find(a => a.userId === this.connectionIdSubject.value);
      if (myAssignment?.playerId !== null && myAssignment?.playerId !== undefined) {
        const myPlayer = gameObject.players.find(p => p.id === myAssignment.playerId);
        if (myPlayer) {
          const rotations = RotationsNeeded[myPlayer.perspective] ?? 0;
          if (rotations > 0) {
            const rotated = rotateGrid(gameObject.grid, gameObject.height, gameObject.width, rotations);
            gameObject.grid = rotated.grid;
            gameObject.height = rotated.rows;
            gameObject.width = rotated.columns;
            gameObject.board = turnedBoard(gameObject.board, rotations);
            turnSpots([...gameObject.grid, ...(gameObject.steps ?? []).flatMap(step => step.cells ?? [])], rotations);
          }
        }
      }
      placeCells(gameObject.grid ?? [], gameObject.height, gameObject.width);
      this.variants.roomPlays(gameObject.variantId ?? '');
      this.gameSubject.next(gameObject);
    });
  }

  private receiveUsersListener() {
    this.hubConnection.on('ReceiveEarlyMoves', (moves: EarlyMoves) => this.earlyMoves$.next(moves));
    this.hubConnection.on('ReceiveUsers', (users: User[]) => {
      console.log('Received users:', users);
      this.UsersSubject.next(users);
    });
  }

  private receiveRoomStateListener() {
    this.hubConnection.on('ReceiveRoomState', (roomState: RoomState) => {
      console.log('Received room state:', roomState);
      this.roomStateSubject.next(roomState);
    });
  }

  //other
  private listenToManualTriggers() {
    if (this.manualTriggersSubscription) {
      this.manualTriggersSubscription.unsubscribe();
    }

    const manualTriggersArray = this.createGameForm.get('manualTriggers') as FormArray;
    this.manualTriggersSubscription = manualTriggersArray.valueChanges
      .pipe(
        startWith(manualTriggersArray.value) // Emit the current value immediately
      )
      .subscribe((manualTriggers) => {
        this.ManualTriggerSubject.next(manualTriggers);
      });
  }


  /** Publishes the chosen modules and the rules, which decide what the builder's dropdowns offer. */
  private listenToGameShape() {
    this.gameShapeSubscription?.unsubscribe();
    const modulesControl = this.createGameForm.get('modules');
    this.gameShapeSubscription = modulesControl.valueChanges
      .pipe(startWith(modulesControl.value))
      .subscribe(modules => this.ModulesSubject.next(modules));
    this.gameShapeSubscription.add(this.createGameForm.valueChanges
      .pipe(startWith(this.createGameForm.value))
      .subscribe(draft => this.DraftSubject.next(draft)));
  }

  //implicit player changes

  private listenToPlayers() {
    if (this.playersSubscription) {
      this.playersSubscription.unsubscribe();
    }
    const playersArray = this.createGameForm.get('players') as FormArray;
    playersArray.valueChanges
      .pipe(
        startWith(playersArray.value) // Emit the current value immediately
      )
      .subscribe((players) => {
        this.PlayersSubject.next(players);
      });
  }

  /** This browser's connection id (null before connecting). */
  get connectionId(): string | null {
    return this.connectionIdSubject.value;
  }

  get userInfo(): UserInfo {
    return this.userInfoSubject.getValue();
  }

  get playerRole(): RoleEnum {
    return this.userInfo.role;
  }

  private getConnectionId(): void {
    this.hubConnection.invoke('GetConnectionId')
      .then((connectionId: string) => {
        this.connectionIdSubject.next(connectionId);
      })
      .catch(err => console.error('Error getting connection ID: ' + err));
  }

}
