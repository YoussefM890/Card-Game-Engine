import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {picturesFrom} from "../_reusable-components/card/card-visuals";
import {valuesOnTable} from "../shared/card-values/card-shows";
import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, HostListener, OnDestroy, OnInit, ViewChild, DOCUMENT, inject, DestroyRef, Injector, NgZone, afterNextRender, effect, untracked} from '@angular/core';
import {GameMessagesComponent} from "./game-messages/game-messages.component";
import {GridComponent} from "../_reusable-components/grid/grid.component";

import {NgStyle, NgTemplateOutlet} from "@angular/common";
import {CdkDragDrop, moveItemInArray} from "@angular/cdk/drag-drop";
import {MatTooltip} from "@angular/material/tooltip";
import {play_game} from "./play-game.namespace";
import {GridItem} from "./namespace/classes/grid-item";
import {Game} from "./namespace/classes/game";
import {Action} from './namespace/classes/action';
import {ActionEnum} from "../_reusable-components/action/namespace/enums/action.enum";
import {Parameter} from './namespace/classes/parameter';
import {ActionParameterEnum} from "../_reusable-components/parameter/namespace/enums/parameter.enums";
import {TriggerEnum} from "../_reusable-components/trigger/namespace/enums/trigger.enum";
import {ManualTrigger} from "../create-game/namespace/classes/manual-trigger";
import {CssStyle} from "../shared/models/classes/css-style";
import {CssStyleEnum} from "../shared/models/enums/css-style.enum";
import {SignalRService} from "../shared/services/signalr.service";
import {UserInfo} from "../shared/models/classes/user-info";
import {NavComponent} from "../_reusable-components/nav/nav.component";
import {generateGridDimensionsFromHeight} from "../_reusable-components/grid/namespace/functions";
import {boardTracks, BoardTracks, gapsOf, hasSmallGaps, pileCardHeight, standsClose, staysTogether, tableCardHeight, trackContent, tracksBetween, usesFreeSpace} from "../shared/functions/board-size";
import {namesOutside, rowsWithNamesUnder} from "../_reusable-components/grid/cell-names";
import {first, map, mergeMap, Subscription} from "rxjs";
import {TableLookDirective} from "../shared/table-look/table-look.directive";
import {MusicAskComponent} from "./music-ask/music-ask.component";
import {MatDialog} from "@angular/material/dialog";
import {MatSnackBar} from "@angular/material/snack-bar";
import {copyToClipboard} from "../shared/functions/global";
import {
  PlayerAssignmentDialogComponent
} from "../shared/components/player-assignment-dialog/player-assignment-dialog.component";
import {MatIcon} from "@angular/material/icon";
import {PlayerRoleDisplayComponent} from "../shared/components/player-role-display/player-role-display.component";
import {MoveSource, MoveTarget} from "./namespace/classes/moves";
import {BotPanelComponent} from "./bot-panel/bot-panel.component";
import {DebugPanelComponent} from "./debug-panel/debug-panel.component";
import {ResolvedAppearance, ThemeService} from "../shared/services/theme.service";
import {prepareFire} from "../shared/card-moves/fire";
import {cardsOnTable} from "../shared/card-moves/pile";
import {CardMotionPlayer, EarlyCard, nameBacks} from "./namespace/card-motion-player";
import {speedFactor} from "../shared/card-moves/timing";
import {DropTarget, TableDrag} from "./namespace/table-drag";
import {EarlyInput} from "./namespace/early-input";
import {MovingTaps, PressedCard} from "./namespace/moving-taps";
import {GameKeys} from "./namespace/game-keys";
import {KeyCapComponent} from "../shared/components/key-cap/key-cap.component";
import {CardWay, EarlyMoves} from "./namespace/classes/early-move";
import {SoundService} from "../shared/services/sound.service";
import {GamePicturesService} from "../shared/services/game-pictures.service";
import {ALL_STEPS, AnimationClockService} from "./namespace/animation-clock.service";
import {CardMotion, CardMotionKind, CellCards} from "./namespace/classes/game";
import {PickingView} from "./namespace/classes/picking";
import {ActionStartEnum} from "../create-game/namespace/classes/manual-trigger";
import {TablePanelDirective, TablePanelsComponent} from "./table-panels/table-panels.component";
import {HowToPlayComponent} from "./how-to-play/how-to-play.component";
import {HandedOutService} from '../shared/places/handed-out.service';
import {TablePanelsService} from "../shared/services/table-panels.service";
import {VariableScopeEnum, VariableValue} from "../create-game/namespace/classes/variable";
import {AskFieldComponent} from "./ask-field/ask-field.component";
import {ChooseCardComponent} from "./choose-card/choose-card.component";
import {ClockFaceComponent} from "./table-clocks/clock-face.component";
import {TableClocksService} from "./table-clocks/table-clocks.service";
import {plateGrowth} from "../shared/table-value/draw-timer";
import {TableSpotComponent} from "../shared/table-value/table-spot.component";
import {isStill, outdated, takesNoTime} from "./namespace/waiting-updates";
import {timerTimes} from "../shared/table-value/timer-times";
import {MessageTextComponent} from "./game-messages/message-text.component";
import {parseMessageText} from "./game-messages/message-text";
import {SeatPlatesComponent} from "./seat-plates/seat-plates.component";
import {LobbySeatsComponent} from "./lobby-seats/lobby-seats.component";
import {SeatSettingsComponent} from "./seat-settings/seat-settings.component";
import {WaitingForComponent} from "./waiting-for/waiting-for.component";
import {VoteListComponent} from "./vote-list/vote-list.component";
import {seatName} from "./vote-list/votes";
import {EndWinnersComponent} from "./end-winners/end-winners.component";
import {EndingComponent} from "./ending/ending.component";
import {Ending} from "./ending/ending";
import {AskChoice, AskField, QuestionView} from "./namespace/classes/game";

/** The board glides to a new size this long. */
const BOARD_GLIDE_MS = 260;
/** Laying the board out takes this device too long to do it at every frame of a glide. */
const SLOW_DRAW_MS = 24;

/** The next frame drawn (a hidden page draws none: it goes on after a moment). */
function nextFrame(): Promise<void> {
  return new Promise(resolve => {
    const late = setTimeout(resolve, 100);
    requestAnimationFrame(() => {
      clearTimeout(late);
      resolve();
    });
  });
}

/** Room beside the board for a name drawn outside it: over or under a row, and beside a side seat's cells (px). */
const NAME_STRIP = 22;
/** A strip that holds a seat plate (a little taller than a name) */
const PLATE_STRIP = 26;
const NAME_STRIP_SIDE = 26;
const NAME_STRIP_EDGE = 16;

import {InstallService} from '../shared/services/install.service';
import {InstallOfferComponent} from '../shared/components/install-offer/install-offer.component';
/** A tap on the table: on which card or cell, when it went down and up (ms), and where. */
interface BoardTap {
  cell: number;
  /** The card's place in the cell (0 = the top one); null: the cell itself. */
  index: number | null;
  cardId: number | null;
  down: number;
  up: number;
  x: number;
  y: number;
  /** v0.61: its card moved between press and release: the action the tap starts (null: it goes to the picks under way). */
  starts?: number | null;
}

/** What dropping a card does: a hand move, a place in its own cell, or an action it starts (and what is picked for that next). */
interface DragAct {
  hand?: boolean;
  order?: boolean;
  actionId?: number;
  twice?: boolean;
  then?: { cell: number, index: number | null };
}

/**
 * From the end of one tap to the start of the next: more is two taps, not a double one. Measured between the two (not from
 * tap to tap), so it doesn't matter how long the finger rests; phones take 300 ms, computers up to 500.
 */
const DOUBLE_TAP_MS = 450;
/** A second tap this near the first (px) is on the same card, whatever lies there by now. */
const SAME_SPOT = 14;

@Component({
  selector: 'app-play-game',
  imports: [
    TableLookDirective,
    MusicAskComponent,
    GameMessagesComponent,
    InstallOfferComponent,
    SeatPlatesComponent,
    KeyCapComponent,
    LobbySeatsComponent,
    SeatSettingsComponent,
    WaitingForComponent,
    VoteListComponent,
    EndWinnersComponent,
    EndingComponent,
    GridComponent,
    NgStyle,
    NgTemplateOutlet,
    MatTooltip,
    NavComponent,
    MatIcon,
    PlayerRoleDisplayComponent,
    BotPanelComponent,
    DebugPanelComponent,
    TablePanelsComponent,
    TablePanelDirective,
    AskFieldComponent,
    ChooseCardComponent,
    MessageTextComponent,
    ClockFaceComponent,
    TableSpotComponent,
  ],
  templateUrl: './play-game.component.html',
  styleUrls: ['./play-game.component.scss', './play-game-panels.scss', './play-game-asking.scss', './play-game-phone.scss', './play-game-lobby.scss']
})
export class PlayGameComponent implements OnInit, OnDestroy, AfterViewInit {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private document = inject<Document>(DOCUMENT);
  private signalrService = inject(SignalRService);
  private dialog = inject(MatDialog);
  private themeService = inject(ThemeService);
  private cdr = inject(ChangeDetectorRef);
  private injector = inject(Injector);
  private zone = inject(NgZone);
  private clock = inject(AnimationClockService);
  private sound = inject(SoundService);
  private snackbar = inject(MatSnackBar);
  private installer = inject(InstallService);
  /** v0.40: full screen and where the panels sit (the player's own choice). */
  readonly panels = inject(TablePanelsService);
  /** (In the tutorial's room only some of the table is there.) */
  readonly handedOut = inject(HandedOutService);
  /** v0.60: the game's timers. */
  readonly clocks = inject(TableClocksService);

  private userInfoSubscription: Subscription;
  game: Game;
  grid: GridItem[] = [];
  cols: number
  rows: number
  visibilityOptions = play_game.visibilityOptions;
  selectedVisibilityOption = null;
  selectedCellId: number = null;
  itemStyles = null;
  manualTriggers: ManualTrigger[] = [];
  userInfo: UserInfo;
  gridStyles = {};

  /**
   * v0.39: a phone held the other way than the game is best played: a hint to turn it (never blocks play). A
   * phone: a touch screen whose short side is under 600 px (the device's screen: a page wider than the screen
   * zooms out, so the window's own size can't tell). v0.43: where the browser can turn the screen, the hint is a button
   * that does it (table-panels.service, turnScreen).
   */
  get turnPhoneTo(): 'upright' | 'side' | null {
    const best = this.game?.board?.bestHeld;
    if ((best !== 'side' && best !== 'upright') || typeof window === 'undefined') return null;
    const phone = window.matchMedia?.('(pointer: coarse)').matches && Math.min(screen.width, screen.height) < 600;
    if (!phone) return null;
    const upright = window.matchMedia('(orientation: portrait)').matches;
    return (best === 'side') === upright ? best : null;
  }

  /** The game has values shared by everyone (game or team): they get a Variables panel of their own (v0.40). */
  get hasSharedVariables(): boolean {
    return !!this.game?.variables?.some(v => v.scope !== VariableScopeEnum.Player);
  }

  /** v0.42: the game has hands that belong to one player: the table draws a plate for each (seat-plates). */
  get showPlates(): boolean {
    return !!this.game?.started && this.grid.some(cell => cell.ownerId != null);
  }

  /** v0.39: each row's and column's size on this screen (board-size.ts). */
  tracks: BoardTracks | null = null;

  /** Hand moves this user may make now, by the cell the card is taken from. */
  movesBySource = new Map<number, MoveTarget[]>();

  /** Cells where any card may be taken: the cards this user may pick from each (others are dimmed). */
  cardsBySource = new Map<number, Set<number>>();
  /** The same for cards the player can't see (another player's fanned hand): their places in the cell. */
  positionsBySource = new Map<number, Set<number>>();

  /** The card picked up from a cell where any card may be taken (null: the top card of selectedCellId). */
  pickedCardId: number | null = null;
  /** A picked-up card the player can't see: its place in its cell (such a card has no id). */
  pickedIndex: number | null = null;

  get pickedCard(): { cell: number, cardId: number, index?: number } | null {
    if (this.selectedCellId === null) return null;
    if (this.pickedIndex !== null) return {cell: this.selectedCellId, cardId: 0, index: this.pickedIndex};
    // A spread-out cell that only gives its top card (a hand dealt in order): that card is lifted, not the cell.
    const cardId = this.pickedCardId ?? this.grid.find(g => g.id === this.selectedCellId)?.cards?.[0]?.id ?? null;
    return cardId !== null ? {cell: this.selectedCellId, cardId} : null;
  }

  /** Cells greyed out while a card is picked up: the places it can't go with the chosen visibility. */
  blockedCells: Set<number> | null = null;

  /**
   * A hint being shown: a move (two cells) or a button. Cleared after a few seconds, or, for the bot on
   * your own seat (fromBot), when you approve it or the game changes.
   */
  hint: { from?: number, to?: number, buttonId?: number, text: string, fromBot?: boolean } | null = null;
  private hintTimer: any = null;

  /** Player actions (v0.38), per cell: the places of the cards that glow (can start an action, or can be picked). */
  pickGlow: Map<number, Set<number>> | null = null;
  /** Player actions: cells that can be picked as a cell. */
  pickCells: Set<number> | null = null;
  /** Player actions: what is picked so far, per cell: place (-1 = the cell itself) to order. */
  chosen: Map<number, Map<number, number>> | null = null;

  /**
   * A card that could start more than one thing (several click actions, or an action and a hand move): the small
   * menu shown at the card. `move` continues the hand move as a plain click would have.
   */
  pickMenu: { x: number, y: number, actions: { actionId: number, name: string }[], move: (() => void) | null,
    cell: number, index: number, cardId: number | null } | null = null;

  /** Where the last pointer went down on the page: the choice menu opens there. */
  private lastPoint = {x: 0, y: 0};

  /**
   * The last card clicked, to tell a double click (the same card again within DOUBLE_TAP_MS). Timed here, not
   * with the dblclick event, which phones don't send reliably. `doubleAction` is the double-click action that
   * card could start when it was clicked (the answer to the first click may not have come back yet).
   */
  private lastTap: (BoardTap & { doubleAction: number | null, hand?: boolean }) | null = null;
  /** The last tap that did its thing, and the taps and keys made while cards were still moving. */
  private answered: BoardTap | null = null;
  private early = new EarlyInput<BoardTap>();
  /** When the press of the coming click began. */
  private pressedAt: number | null = null;

  /** Room owner: the bot panel is open. */
  showBots = false;

  /** Room owner: the debugger panel is open. */
  showDebug = false;

  /** The look in use (table, card back...). */
  look: ResolvedAppearance;

  /** Recent moves, newest first, for the side panel. */
  feed: { id: number, text: string, plain: string, seat: number | null }[] = [];
  private feedId = 0;

  @ViewChild('tableEl') tableEl: ElementRef<HTMLElement>;
  @ViewChild(GameMessagesComponent) private messages?: GameMessagesComponent;
  @ViewChild('board') private boardView?: GridComponent;

  /**
   * The turn banner's bottom edge, given to the table as --turn-bottom (v0.42): the game's messages are laid
   * under the banner, however many lines it takes, so neither hides the other.
   */
  private bannerObserver: ResizeObserver | null = null;
  /** The message ribbon's bottom edge in px from the table's top, 0 without one: the board starts under it. */
  private ribbonBottom = 0;

  onRibbon(bottom: number) {
    if (bottom === this.ribbonBottom || this.boardHeld) return;
    this.ribbonBottom = bottom;
    this.positionGrid();
  }

  @ViewChild('turnBanner') set turnBanner(banner: ElementRef<HTMLElement> | undefined) {
    this.bannerObserver?.disconnect();
    this.bannerObserver = null;
    if (!banner || typeof ResizeObserver === 'undefined') {
      this.tableEl?.nativeElement.style.removeProperty('--turn-bottom');
      return;
    }
    const el = banner.nativeElement;
    this.bannerObserver = new ResizeObserver(() =>
      this.tableEl?.nativeElement.style.setProperty('--turn-bottom', `${el.offsetTop + el.offsetHeight}px`));
    this.bannerObserver.observe(el);
  }
  private resizeObserver: ResizeObserver | null = null;
  private readonly motionPlayer = new CardMotionPlayer({
    board: () => this.tableEl?.nativeElement ?? null,
    cell: id => this.grid.find(g => g.id === id),
    show: cells => this.showCells(cells),
    score: values => this.showScores(values),
    spotOf: (player, variable) => this.spotOf(player, variable),
    settle: () => this.settleBoard(),
    holdValues: () => valuesOnTable.hold(new Map(this.grid.flatMap(cell => cardsOnTable(cell))
      .filter(card => card.id && card.isFaceUp).map(card => [card.id, card.shows ?? []]))),
    releaseValues: (slower, atOnce) => valuesOnTable.release(slower, atOnce),
    more: () => this.queue.length > 0,
  }, this.sound);
  /** v0.56: what this player's taps would move first (from the server), and why some cards can't be played. */
  private earlyMoves: EarlyMoves | null = null;
  /** v0.56: a card that can't be played was tapped: the maker's reason, shown at it for a moment. */
  refusal: { x: number, y: number, text: string } | null = null;
  private refusalTimer: ReturnType<typeof setTimeout> | null = null;
  /** v0.56: the cards that can be dragged to another cell now, by cell and place. */
  dragCards: Map<number, Set<number>> | null = null;
  private readonly drag = this.zone.runOutsideAngular(() => new TableDrag({
    board: () => this.boardEl,
    targets: (cell, index) => this.animating ? [] : this.dropTargets(cell, index),
    ordersItself: cell => !!this.grid.find(item => item.id === cell)?.canReorder,
    take: (cell, index) => this.pickUp(cell, index),
    placeAt: (cell, x, y) => this.boardView?.makeRoom(cell, x, y, cell === this.dragged?.cell ? this.dragged.cardId : null) ?? 0,
    closeUp: () => this.boardView?.closeUp(),
    drop: (target, place, card) => this.zone.run(() => this.dropCard(target, place, card)),
    dropNowhere: card => this.zone.run(() => {
      this.putDown();
      void card.back();
    }),
    taken: () => this.zone.run(() => this.putDown()),
  }));
  /** v0.61: the taps on cards that go on between press and release. */
  private readonly movingTaps = this.zone.runOutsideAngular(() => new MovingTaps({
    pressed: at => this.pressedCard(at),
    cardAt: at => this.cardUnder(at),
    dragging: () => this.drag.holding,
    tap: (card, spot) => this.zone.run(() => this.take({cell: card.cell, index: card.index, cardId: card.cardId, starts: card.actionId, ...spot})),
  }));
  /** v0.62: the game's own keys, on a computer. */
  private readonly gameKeys = this.zone.runOutsideAngular(() => new GameKeys({
    keys: () => this.game?.keys?.map(key => key.key) ?? [],
    shut: () => !this.game?.started || this.game.ended || !!this.game.paused || !!this.game.question || !!document.querySelector('mat-dialog-container, .mat-mdc-menu-panel'),
    press: key => this.zone.run(() => this.pressKey(key)),
  }));
  /** The card being dragged: where it lay, and which it is (null: this player can't see it). */
  protected dragged: { cell: number, index: number, cardId: number | null } | null = null;
  private readonly pictures = inject(GamePicturesService);
  private lookSub: Subscription;

  /** Updates waiting for the board to finish animating the one before (played in order, never cut short). */
  private queue: Game[] = [];
  /** The page was left. */
  private gone = false;
  /** Cards are moving: the board and buttons wait. */
  animating = false;
  /** Far behind (a reconnect, a hidden tab): the next update is shown at once, without its moves. */
  private skipNextAnimation = false;
  private static readonly MAX_QUEUED = 3;
  /** v0.61: an update was drawn a moment ago: those that came meanwhile still have to get in (drawsAgain). */
  private drawing = false;
  /** v0.61: the next update waits for a card that glides (waitsForGlide); when each one came. */
  private glideTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly cameAt = new WeakMap<Game, number>();

  constructor() {
    // Fill the table or the free space switched on this screen (v0.41, v0.61): the board is sized again
    effect(() => {
      this.panels.fillTable();
      this.panels.freeSpace();
      untracked(() => this.positionGrid());
    });
    // The app's top bar hides or shows on a phone (the game starts, or is left): the table is measured again
    effect(() => {
      this.panels.barHidden();
      untracked(() => setTimeout(() => this.positionGrid()));
    });
    this.look = this.themeService.current;
    this.lookSub = this.themeService.appearance$.subscribe(look => {
      const names = this.look?.cellNames;
      this.look = look;
      if (look.cellNames !== names) this.positionGrid(); // rows keep room for names only where they are drawn
      this.tellSpeed();
    });
  }

  ngAfterViewInit(): void {
    // The board fits the table: re-measure when the table changes size (window, side panels).
    if (typeof ResizeObserver !== 'undefined' && this.tableEl) {
      this.resizeObserver = new ResizeObserver(() => {
        // The app's top bar, or the browser's own on a phone, came or went: cards in the air go with the table
        this.motionPlayer.follow();
        this.positionGrid();
      });
      this.resizeObserver.observe(this.tableEl.nativeElement);
    }
  }

  @HostListener('window:resize', ['$event'])
  onResize(event) {
    this.positionGrid();
  }

  ngOnInit(): void {
    this.clocks.whenAnswerIsDue = () => this.answerInTime();
    picturesFrom.set('room'); // the table shows the room's game, whatever the builder holds
    this.sound.table(true);
    prepareFire();
    // v0.57: a rule's Play Sound is heard when the board reaches its step, like the messages
    this.signalrService.gameSound$.pipe(
      mergeMap(({sound, step}) => this.clock.reachedStep$.pipe(first(reached => reached >= (step ?? 0)), map(() => sound))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(sound => this.sound.playNamed(sound));
    this.listenToGameObject();
    this.listenToUserInfo();
    this.signalrService.earlyMoves$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(moves => {
      this.earlyMoves = moves;
      this.dragCards = this.cardsToDrag();
    });
    this.signalrService.roomState$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(room => {
      this.people = (room?.participants ?? []).map(p => ({
        id: p.userId, name: p.userName, seat: p.assignedPlayer?.role ?? null, host: p.isRoomOwner
      }));
    });
  }

  ngOnDestroy(): void {
    // What waits is not shown any more, and what plays ends here (else its end would start the table's clocks again)
    this.gone = true;
    this.queue = [];
    this.cancelHintTimer();
    this.clocks.show(null);
    this.clocks.whenAnswerIsDue = null;
    this.drag.destroy();
    this.movingTaps.destroy();
    this.gameKeys.destroy();
    this.motionPlayer.finish();
    this.sound.table(false);
    this.resizeObserver?.disconnect();
    this.dockChanges.disconnect();
    this.bannerObserver?.disconnect();
    this.panels.gameOn.set(false);
    this.panels.letGoOfScreen();
    this.lookSub?.unsubscribe();
    // Outside a game the game's own look no longer applies.
    this.themeService.setGameAppearance(null);
    this.sound.game(null);
    if (this.userInfoSubscription) {
      this.userInfoSubscription.unsubscribe();
    }
  }

  listenToUserInfo() {
    this.userInfoSubscription = this.signalrService.userInfo$.subscribe(userInfo => {
      if (!userInfo) return;
      this.userInfo = userInfo;
      this.tellSpeed();
    });
  }

  /** The room and speed told last. */
  private toldSpeed = '';

  /** v0.60: the server waits with the timers until everybody saw the cards move: it knows how fast they do on this screen. */
  private tellSpeed() {
    if (!this.userInfo?.roomId) return;
    const speed = this.themeService.playerChoice.animationSpeed ?? null;
    const told = `${this.userInfo.roomId} ${speed}`;
    if (told === this.toldSpeed) return;
    this.toldSpeed = told;
    this.signalrService.setMoveSpeed(speed);
  }

  /** The player closed the win card to look at the final table (it comes back with the next game's end). */
  winCardHidden = false;

  /** v0.59: what fills this player's screen now that the game ended (nothing for who came later). */
  ending: Ending | null = null;

  closeWinCard() {
    this.winCardHidden = true;
    this.ending = null;
  }

  /** Play again (win card) or Restart (host panel, asks first while a game is still running). */
  restartGame(ask: boolean) {
    if (ask && !this.game?.ended && !confirm('Restart the game? The board and every score go back to the start.')) return;
    // Close the win card now; it comes back when the next game ends.
    this.winCardHidden = true;
    this.signalrService.restartGame();
  }

  /** The seat this user plays (null: watching). */
  get mySeat(): number | null {
    return this.game?.userAssignments?.find(a => a.userId === this.signalrService.connectionId)?.playerId ?? null;
  }

  /** Seats the host can take in one click: theirs, free ones and those of bots or of a guest the app plays (not another person's). */
  get playAsSeats(): { id: number, role: string, bot: boolean }[] {
    const me = this.signalrService.connectionId;
    const takenByOthers = new Set((this.game?.userAssignments ?? [])
      .filter(a => a.userId !== me && a.playerId !== null && !a.byApp).map(a => a.playerId));
    const bots = new Set(this.game?.botPlayerIds ?? []);
    return (this.game?.players ?? []).filter(p => !takenByOthers.has(p.id))
      .map(p => ({id: p.id, role: p.role, bot: bots.has(p.id)}));
  }

  playAs(value: string) {
    this.signalrService.playAs(value === '' ? null : Number(value));
  }

  undo() {
    this.signalrService.undo();
  }

  /** The host picks one of the game's variants in the lobby (v0.43). */
  setVariant(variantId: string) {
    if (variantId !== (this.game?.variantId ?? '')) this.signalrService.setVariant(variantId);
  }

  /** The host chooses an option in the lobby (v0.41). */
  setOption(variableId: number, value: string) {
    this.signalrService.setOption(variableId, value);
  }

  /** Whether End Game's text takes several lines (it then reads left-aligned, as a big title's). */
  multiLine = (text: string): boolean => parseMessageText(text).length > 1;

  /** After the game ended: back to the lobby to change the options (host). */
  changeOptions() {
    this.winCardHidden = true;
    this.signalrService.backToLobby();
  }

  /** The question being answered, with what this player has picked so far (v0.41, Ask). */
  answerField: AskField | null = null;
  private answerFrom = '';

  /** Keeps the player's pick while the same question stays open; a new question starts from its default. */
  private applyQuestion(question: QuestionView | null) {
    const key = question?.field ? `${question.number} ${JSON.stringify(question.field)}${question.text}` : '';
    if (key === this.answerFrom) return;
    this.answerFrom = key;
    this.answerField = question?.field ? {...question.field} : null;
    // A choice with one thing to pick is already answered: only its button is shown
    const only = this.answerField?.kind === 'choice' && this.answerField.choices.length === 1 ? this.answerField.choices[0] : null;
    this.onlyAnswer = only?.label ?? null;
    if (only && this.answerField) this.answerField.value = only.value;
  }

  /** The asked value has a single choice ("Continue" under a round's scores): its name, shown on the button. */
  onlyAnswer: string | null = null;

  pickAnswer(value: string) {
    if (this.answerField) this.answerField = {...this.answerField, value};
  }

  /** v0.59: this player chooses a card: they come up big, and the turn bar says nothing meanwhile. */
  get choosesACard(): boolean {
    return !!this.game?.question?.cards && !!this.game.question.field;
  }

  /** The card asked for, by its number among those shown. */
  chooseCard(nth: string) {
    this.signalrService.answer(nth, this.game?.question?.number ?? null);
  }

  /** v0.59: the player changed their mind (a question with a Back button). */
  goBack() {
    this.signalrService.goBack(this.game?.question?.number ?? null);
  }

  sendAnswer() {
    if (!this.answerField) return;
    this.signalrService.answer(this.answerField.value, this.game?.question?.number ?? null);
  }

  /**
   * v0.60: this player's time for the question is up, and they didn't press OK: what they picked counts, not the default.
   * (A number being typed is picked once its box is left.)
   */
  private answerInTime() {
    const typing = this.document.activeElement as HTMLElement | null;
    if (typing?.closest('.question-card')) typing.blur();
    const field = this.answerField;
    if (field && field.value !== this.game?.question?.field?.value) this.sendAnswer();
  }

  /** A player to vote for, as the table calls them. */
  votedName(seat: string): string {
    return seatName(this.game, Number(seat), this.mySeat, 'Myself');
  }

  /** Who voted for a choice so far, where each vote is shown at once: said on its button. */
  votersOf(question: QuestionView, choice: AskChoice): string {
    return (question.votes ?? []).filter(vote => question.voteOn === 'player' ? String(vote.chosen) === choice.value : vote.choice === choice.label)
      .map(vote => seatName(this.game, vote.player, this.mySeat)).join(', ');
  }

  /** A vote is answered with one press. */
  vote(value: string) {
    this.pickAnswer(value);
    this.sendAnswer();
  }

  /** v0.60: the timers whose time the host sets in the lobby. */
  timerTimes: ReturnType<typeof timerTimes> = [];

  setTimerTime(timerId: number, seconds: string) {
    this.signalrService.setTimerTime(timerId, Number(seconds));
  }

  /** The start is on its way to the server: until it answers the lobby's buttons are dead, so nobody starts twice (v0.61). */
  starting = false;

  startGame() {
    console.log('Starting game');
    this.starting = true;
    this.signalrService.invokeExplicitTrigger(TriggerEnum.GameStart).finally(() => this.starting = false);
  }

  /** Who is in the room, for the lobby (names, and the seat each one plays). */
  people: { id: string, name: string, seat: string | null, host: boolean }[] = [];

  /** Seats nobody plays and no bot plays (the lobby asks before starting with them). */
  get emptySeats(): number {
    const held = new Set<number>(this.game?.botPlayerIds ?? []);
    for (const a of this.game?.userAssignments ?? []) if (a.playerId !== null) held.add(a.playerId);
    return (this.game?.players ?? []).filter(p => !held.has(p.id)).length;
  }

  /** Nobody and no bot has a seat: the lobby offers a game against bots in one press. */
  get nobodySeated(): boolean {
    const seats = this.game?.players?.length ?? 0;
    return seats > 0 && this.emptySeats === seats;
  }

  /** Puts a bot on every seat nobody plays. */
  fillWithBots() {
    this.signalrService.botsInFreeSeats();
  }

  /** The host takes the first seat, bots take the others, and the game starts. */
  playAgainstBots() {
    const seats = this.game?.players ?? [];
    if (seats.length === 0) return;
    this.signalrService.playAs(seats[0].id);
    if (seats.length > 1) this.signalrService.botsInFreeSeats();
    // The server handles one call after the other, so the seats are set when the game starts.
    this.startGame();
  }

  /** Copies the room's invite link (a phone offers its share sheet first). */
  /** What the game is and how it is played, for whoever asks (v0.54). */
  async openHowToPlay() {
    const words = await this.signalrService.howToPlay().catch(() => null);
    if (!words) return;
    const way = this.game?.variantId ? this.game.variants?.find(v => v.id === this.game!.variantId) ?? null : null;
    this.dialog.open(HowToPlayComponent, {
      data: {name: this.game?.name ?? '', ...words, way}, width: '620px', maxWidth: '96vw', maxHeight: '90dvh', autoFocus: 'dialog',
    });
  }

  async inviteFriends() {
    const url = `${location.origin}/join/${this.userInfo?.roomId}`;
    const phone = window.matchMedia?.('(pointer: coarse)').matches;
    if (phone && typeof navigator.share === 'function') {
      try {
        await navigator.share({title: this.game?.name || 'Card game', url});
        return;
      } catch (e) {
        if ((e as Error)?.name === 'AbortError') return;
      }
    }
    copyToClipboard(url);
    this.snackbar.open('Invite link copied. Send it to your friends.', '', {duration: 2500});
  }

  /** The seat this user holds, by name (for the guest's lobby). */
  get mySeatName(): string | null {
    return this.game?.players?.find(p => p.id === this.mySeat)?.role ?? null;
  }

  /**
   * Sizes the board to fit the table, leaving room for banner and dock: each row and column as the game's board
   * settings say (board-size.ts; without them every square is card-shaped, 3 wide by 4 high, as before v0.39).
   */
  positionGrid() {
    const table = this.tableEl?.nativeElement;
    const dock = table?.querySelector<HTMLElement>('.dock');
    const dockAtSide = this.fitDock();
    // Cards are in the air: a board that moves now would leave them flying to where their places were. The same for a
    // card in the hand: another square would slide under the finger (putDown lets the board go)
    if (this.boardHeld || this.dragged) {
      this.sizeWaits = true;
      return;
    }
    this.sizeWaits = false;
    if (!table || !this.cols || !this.rows) {
      this.gridStyles = generateGridDimensionsFromHeight(this.cols, this.rows, 0.8, 1.25, 0.8, 0);
      return;
    }
    // Where the board is now: setting the room around it (below) already moves it
    const from = this.boardEl?.getBoundingClientRect();
    // Rows keep room for a cell name under them only where one may be drawn (v0.39)
    const names = this.look?.cellNames ?? 'always';
    const close = standsClose(gapsOf(this.game?.board).height);
    const gapUnder = rowsWithNamesUnder(this.grid, this.rows, this.cols, names, close, this.showPlates);
    // A button row that wraps (many buttons) takes more height. Buttons standing at the side take none.
    if (dock) {
      this.resizeObserver?.observe(dock);
      this.dockChanges.observe(dock, {childList: true, subtree: true, characterData: true});
    }
    const extraDock = dockAtSide ? 0 : Math.max(0, (dock?.offsetHeight ?? 0) - 42);
    // The board-wrap's padding keeps room for the banner and a one-line button row (or, on a phone held on its side,
    // for the banner and buttons at the sides), and for what this board draws outside itself (v0.42: a name over the
    // top row, under the bottom row or beside a side seat, and a second row of buttons): the styles add those to
    // their own padding, and the padding is measured, so the styles decide it alone.
    const wrap = table.querySelector('.board-wrap') as HTMLElement | null;
    const roomBefore = wrap?.style.cssText;
    if (wrap) {
      // Seat plates take the strips of the hands' names (and keep them whatever the choice of names is)
      const strip = this.showPlates ? PLATE_STRIP + Math.ceil(plateGrowth(this.game?.timers)) : NAME_STRIP;
      const outside = namesOutside(this.grid, this.rows, this.cols, names, this.showPlates);
      const room = (on: boolean, size: number) => on ? `${size}px` : '0px';
      wrap.style.setProperty('--strip-top', room(outside.top, strip));
      if (this.ribbonBottom > 0) {
        // A message ribbon is up: the board (and a name or plate over its top row) starts under it
        const top = outside.top ? strip : 0;
        const free = parseFloat(getComputedStyle(wrap).paddingTop) - top;
        const more = Math.max(0, this.ribbonBottom + 10 - free);
        if (more > 0) wrap.style.setProperty('--strip-top', `${top + more}px`);
      }
      wrap.style.setProperty('--strip-bottom', room(outside.bottom, strip));
      // Both sides the same, so the board stands in the table's middle: a side seat's name on one side, or a name
      // hanging out of an edge cell, keeps its room on both
      const side = outside.left || outside.right ? NAME_STRIP_SIDE : outside.edge ? NAME_STRIP_EDGE : 0;
      wrap.style.setProperty('--strip-left', `${side}px`);
      wrap.style.setProperty('--strip-right', `${side}px`);
      wrap.style.setProperty('--dock-extra', `${extraDock}px`);
    }
    const pad = wrap ? getComputedStyle(wrap) : null;
    const px = (v: string | undefined, fallback: number) => (v ? parseFloat(v) : NaN) || fallback;
    const padX = px(pad?.paddingLeft, 60) + px(pad?.paddingRight, 60);
    const padY = px(pad?.paddingTop, 112) + px(pad?.paddingBottom, 96);
    const availableWidth = Math.max(120, table.clientWidth - padX);
    const availableHeight = Math.max(120, table.clientHeight - padY);
    // The game's settings, with Fill the table and the free space as this player has them now (they start at the game's own)
    const board = {...(this.game?.board ?? {}), fill: this.panels.fillTable(), freeSpace: this.panels.freeSpace()};
    // With Fill the table, rows and columns get room from what they hold, and every cell but the bigger-cards ones
    // (your own hand, by default) shows the same card size (board-size.ts)
    const content = board.fill ? trackContent(this.grid, this.rows, this.cols) : null;
    // Smaller gaps than usual leave space free: what lies at no place of cards that touch uses it (v0.61)
    const free = board.fill && usesFreeSpace(board) ? {
      together: staysTogether(this.grid, this.rows, this.cols),
      gapUnder: close ? rowsWithNamesUnder(this.grid, this.rows, this.cols, names, false, this.showPlates) : gapUnder,
    } : null;
    const tracks = boardTracks(this.cols, this.rows, board, gapUnder, availableWidth, availableHeight, content, free);
    if (board.fill) {
      tracks.cardHeight = tableCardHeight(tracks, this.grid);
      tracks.pileHeight = pileCardHeight(tracks, tracks.cardHeight);
    }
    // The same size may still stand somewhere else (a phone upright: as wide as it can be, lower under a message)
    const roomIsSame = wrap?.style.cssText === roomBefore;
    if (roomIsSame && JSON.stringify(tracks) === JSON.stringify(this.tracksAim)) return;
    // On a table that keeps its own size (a message or a second row of buttons wants room) the board glides there; a
    // window being dragged, or a board that shows for the first time, is simply drawn.
    const size = `${table.clientWidth}x${table.clientHeight}`;
    const glides = !!from && !!this.tracks && size === this.tableSize && !!this.game?.started && !this.look.reduceMotion;
    // (without a board on screen, in the lobby, the room around it is only a guess: nothing to glide from)
    this.tableSize = from ? size : '';
    if (JSON.stringify(tracks) !== JSON.stringify(this.tracksAim)) this.tracksAim = tracks;
    if (this.settling && this.tracks) return; // settle draws it, on the way there
    if (!glides) {
      this.glide++; // a glide going on is over: the table itself has another size
      this.landBoard();
      this.drawTracks(this.tracksAim!);
      return;
    }
    this.boardWas ??= from!;
    afterNextRender(() => {
      if (!this.boardHeld) this.settle();
    }, {injector: this.injector});
  }

  /**
   * On a phone on its side the buttons are a column at the right, under the corner buttons. v0.63: more of them than it holds are
   * "crowded": two stand side by side where their names are short, and the column scrolls. True: the buttons stand at the side.
   */
  private fitDock(): boolean {
    const table = this.tableEl?.nativeElement, dock = table?.querySelector<HTMLElement>('.dock');
    if (!dock) return false;
    const scrolled = dock.classList.contains('crowded') ? dock.scrollTop : 0;
    dock.classList.remove('crowded'); // (measured as one column, which grows up from the table's bottom)
    if (getComputedStyle(dock).flexDirection !== 'column') return false;
    const corner = table!.closest('app-table-panels')?.querySelector('.corner')?.getBoundingClientRect();
    const top = corner ? Math.ceil(corner.bottom - table!.getBoundingClientRect().top) + 5 : 0; // (5: a finger hits them from there)
    if (dock.offsetTop >= top) return true;
    dock.style.setProperty('--dock-top', `${top}px`);
    dock.classList.add('crowded');
    dock.scrollTop = this.drafting ? 0 : scrolled; // (Confirm and Cancel stand first)
    return true;
  }

  /** v0.63: a button came or went, or has another name: their column is fitted before it is drawn. */
  private readonly dockChanges = this.zone.runOutsideAngular(() => new MutationObserver(() => this.fitDock()));

  get boardEl(): HTMLElement | null {
    return this.tableEl?.nativeElement.querySelector('.board-wrap app-grid') ?? null;
  }

  /** An update is playing: the board keeps its size but between two steps (settleBoard). */
  private boardHeld = false;
  /** Something asked for another size meanwhile. */
  private sizeWaits = false;
  /** The board is being settled: whoever does that lets it glide. */
  private settling = false;
  /** Where the board was when the last step ended, before what that step set off (a message) could move it. */
  private boardWas: DOMRect | null = null;
  private gliding: Promise<void> = Promise.resolve();
  /** The glide going on (a newer one takes over), and the size it goes to. */
  private glide = 0;
  private tracksAim: BoardTracks | null = null;
  private tableSize = '';

  /** Between two steps of an update nothing is in the air: the board takes the place and size it needs now. */
  private async settleBoard(): Promise<void> {
    await this.gliding;
    // Mostly there is nothing to settle, and then nothing is worked out: this runs before every step
    const was = this.boardWas, now = was && this.boardEl?.getBoundingClientRect();
    const stands = !was || !now || (Math.abs(was.left - now.left) < 1 && Math.abs(was.top - now.top) < 1);
    if (this.boardHeld && stands && !this.sizeWaits && (this.messages?.ribbonNow() ?? 0) <= this.ribbonBottom) return;
    this.settle(() => {
      this.cdr.detectChanges();
      // It only makes room while the update plays (a message came up). It takes it back at the end, so it never
      // goes to and fro.
      this.ribbonBottom = Math.max(this.ribbonBottom, this.messages?.ribbonNow() ?? 0);
      this.positionGrid();
    });
    this.boardHeld = true;
    await this.gliding;
  }

  /** Makes a change that may move or resize the board, and lets the board glide there from where it was last seen. */
  private settle(change: () => void = () => undefined) {
    const from = this.boardWas ?? this.boardEl?.getBoundingClientRect();
    this.boardWas = null;
    this.boardHeld = false;
    this.settling = true;
    change();
    this.cdr.detectChanges();
    this.settling = false;
    this.gliding = this.zone.runOutsideAngular(() => this.glideBoard(from));
  }

  /**
   * The board goes from where and how big it was drawn to what positionGrid found for it, laid out anew at every
   * frame: a stretched picture of it would not match its hands, whose cards lie differently in another space. A device
   * too slow for that takes the size at once and only the way there glides.
   */
  private async glideBoard(from: DOMRect | undefined): Promise<void> {
    const el = this.boardEl, size = this.tracks, aim = this.tracksAim;
    if (!el || !aim) return;
    const glide = ++this.glide;
    const draw = (tracks: BoardTracks) => {
      if (tracks === this.tracks) return;
      this.drawTracks(tracks);
      this.cdr.detectChanges();
      this.boardView?.measureCells();
      this.cdr.detectChanges();
    };
    const to = () => (el.style.translate = '', el.getBoundingClientRect());
    el.classList.add('gliding');
    const still = !from?.width || !size || document.visibilityState === 'hidden' || this.look.reduceMotion;
    const start = performance.now();
    let sized = size === aim;
    for (let part = still ? 1 : 0; glide === this.glide; part = Math.min(1, (performance.now() - start) / BOARD_GLIDE_MS)) {
      const eased = 1 - (1 - part) ** 3;
      const began = performance.now();
      if (part > 0) draw(part === 1 || sized ? aim : tracksBetween(size!, aim, eased));
      if (part === 1) break;
      sized ||= performance.now() - began > SLOW_DRAW_MS;
      // Its middle goes straight from the old place to the new one
      const now = to(), left = 1 - eased;
      const x = from!.left + from!.width / 2 - now.left - now.width / 2, y = from!.top + from!.height / 2 - now.top - now.height / 2;
      if (size === aim && Math.abs(x) < 1 && Math.abs(y) < 1) break; // it stands where it stood
      el.style.translate = `${x * left}px ${y * left}px`;
      await nextFrame();
    }
    if (glide === this.glide) this.landBoard();
  }

  private landBoard() {
    const el = this.boardEl;
    if (!el) return;
    el.style.translate = '';
    el.classList.remove('gliding');
  }

  private drawTracks(tracks: BoardTracks) {
    this.tracks = tracks;
    this.gridStyles = {width: `${tracks.width}px`, height: `${tracks.height}px`};
  }

  /** Cells this player may pick a card up from now. */
  movableCells = new Set<number>();

  /** "yours": this player can act; "waiting": seated but nothing to do; "watching": no seat. */
  get turnState(): 'yours' | 'waiting' | 'watching' {
    const seated = this.game?.userAssignments?.some(a => a.userId === this.signalrService.connectionId && a.playerId !== null);
    if (!seated) return 'watching';
    const canAct = this.movesBySource.size > 0 || this.manualTriggers.some(t => t.available !== false) ||
      !!this.picking?.starts?.length || this.drafting;
    return canAct ? 'yours' : 'waiting';
  }

  get turnTitle(): string {
    if (this.game?.paused) return 'Paused by the host’s debugger';
    if (this.game?.ended) return 'Game over';
    if (this.game?.question) return this.game.question.field ? 'Your answer' : 'Waiting for an answer';
    if (this.animating) return 'Cards on the move…';
    if (this.drafting) return this.picking!.actionName ?? 'Pick cards';
    switch (this.turnState) {
      case 'yours':
        return 'Your move';
      case 'waiting':
        return 'Waiting for the others';
      default:
        return 'Watching';
    }
  }

  get turnDetail(): string {
    if (this.game?.paused) return this.userInfo?.isRoomOwner ? 'Step or continue in the Debugger panel' : '';
    if (this.game?.question) // The question itself is on the question card; saying it twice only covers the board
    return this.game.question.field ? '' : this.game.question.waiting;
    if (this.animating) return '';
    if (this.drafting) return this.picking!.prompt ?? 'Pick the cards, or Cancel';
    if (this.turnState !== 'yours') return '';
    if (this.selectedCellId !== null) return 'Now pick where it goes';
    const sources = [...this.movesBySource.keys()];
    if (sources.length > 0) {
      const names = [...new Set(sources.map(id => this.cellName(id)))];
      return names.length <= 2 ? `Pick a card from ${names.join(' or ')}` : 'Pick up a glowing card';
    }
    const buttons = this.dockTriggers.filter(t => t.available !== false).map(t => `“${t.name}”`);
    // Cards that start a player action glow (when its maker lets them): say so before the buttons
    const glowing = this.picking?.starts?.filter(start => start.glow) ?? [];
    const cards = glowing.some(start => start.cards.length) ? 'Pick a glowing card' : glowing.length ? 'Pick a glowing place' : '';
    if (buttons.length) return `${cards ? cards + ', or press' : 'Press'} ${buttons.slice(0, 2).join(' or ')}`;
    return cards;
  }

  /** What this player can pick now (v0.38; null: the game has no action with picks). */
  get picking(): PickingView | null {
    return this.game?.picking ?? null;
  }

  /** A player action is being picked for: every click on the board goes to it. */
  get drafting(): boolean {
    return this.picking?.actionId !== null && this.picking?.actionId !== undefined;
  }

  /** The buttons drawn in the dock: actions started by clicking or double clicking a card have none. */
  get dockTriggers(): ManualTrigger[] {
    return (this.manualTriggers ?? []).filter(t =>
      t.startsWith !== ActionStartEnum.Click && t.startsWith !== ActionStartEnum.DoubleClick);
  }

  /** Chooses how the picked-up card is placed (and keeps that choice on for next time). */
  pickVisibility(option: play_game.VisibilityOption) {
    option.disabled = false;
    this.selectedVisibilityOption = option;
    this.updateItemStyles();
  }

  /**
   * Click a card to pick it up (only cells you may take from), click it again to change its visibility,
   * then click a cell that isn't greyed out to put it there. Clicking another card you may take picks
   * that one up instead.
   */
  private handMoveCell(item: GridItem) {
    this.clearHint();
    if (this.selectedCellId === item.id) {
      this.cycleVisibilityOption();
    } else if (this.selectedCellId !== null && this.layOn(item.id)) {
      this.moveCard(this.selectedCellId, item.id, this.layOn(item.id)!);
    } else if (this.movesBySource.has(item.id) && !this.cardsBySource.has(item.id)) {
      // (In a cell where any card may be taken, the player clicks the card itself: onCardClick.)
      this.selectedCellId = item.id;
      this.pickedCardId = null;
      this.pickedIndex = null;
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  /**
   * A card clicked in a spread-out cell. With a card in hand and this cell a place it may go, it's a drop (any
   * card of the target cell will do); else, in a cell where any card may be taken, it picks that card up (clicking
   * it again changes its visibility, like a pile); else it counts as a click on the cell.
   */
  private handMoveCard(cell: GridItem, cardId: number) {
    const dropping = this.selectedCellId !== null && this.selectedCellId !== cell.id && !!this.layOn(cell.id);
    if (dropping || !this.cardsBySource.get(cell.id)?.has(cardId)) {
      this.handMoveCell(cell);
      return;
    }
    this.clearHint();
    if (this.selectedCellId === cell.id && this.pickedCardId === cardId) {
      this.cycleVisibilityOption();
    } else {
      this.selectedCellId = cell.id;
      this.pickedCardId = cardId;
      this.pickedIndex = null;
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  /**
   * A click on a cell: an empty cell or the room around a spread-out cell's cards is a click on the cell itself
   * (index null), a pile's card is its card at place 0.
   */
  onCellClick(item: GridItem) {
    if (item.topCard && !item.cards) this.tapped(item, 0, item.topCard.id || null);
    else this.tapped(item, null, null);
  }

  /** A card clicked in a spread-out cell: by its place (0 = the top card); face-down cards have id 0. */
  /** v0.39: a card of a cell that lets players reorder was dragged to another place (the server keeps the order). */
  reorderCard(cell: number, cardId: number, toIndex: number) {
    this.signalrService.reorderCard(cell, cardId, toIndex);
  }

  /**
   * A card the player can't see, clicked in a cell where any card may be taken (another player's fanned hand):
   * that very card is picked up, by its place, as handMoveCard does for a card they see.
   */
  private handMoveUnseen(cell: GridItem, index: number) {
    const dropping = this.selectedCellId !== null && this.selectedCellId !== cell.id && !!this.layOn(cell.id);
    if (dropping) {
      this.handMoveCell(cell);
      return;
    }
    this.clearHint();
    if (this.selectedCellId === cell.id && this.pickedIndex === index) {
      this.cycleVisibilityOption();
    } else {
      this.selectedCellId = cell.id;
      this.pickedCardId = null;
      this.pickedIndex = index;
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  onCardClick(cell: GridItem, cardId: number, index: number) {
    this.tapped(cell, index, cardId || null);
  }

  /** A click on the board, now or, while an update still plays, right after it when it came just before the end. */
  private tapped(item: GridItem, index: number | null, cardId: number | null) {
    const up = performance.now(), tap: BoardTap = {cell: item.id, index, cardId, down: this.pressedAt ?? up, up, ...this.lastPoint};
    this.pressedAt = null;
    this.take(tap);
  }

  private take(tap: BoardTap) {
    if (!this.animating) {
      this.tapCard(tap);
      return;
    }
    // The second tap of a double tap whose first one set these cards moving has nothing more to say
    const before = this.answered;
    if (!this.early.hasTap && before?.cell === tap.cell && tap.down - before.up <= DOUBLE_TAP_MS) return;
    this.early.add({at: tap.up, tap});
  }

  /** v0.62: a key of the game. The server alone says what it does, in the game as it is when the press arrives. */
  private pressKey(key: string) {
    if (this.animating) {
      this.early.add({at: performance.now(), key});
      return;
    }
    this.pickMenu = null;
    this.clearHint();
    const now = this.game?.keys?.find(k => k.key === key)?.now, send = () => this.signalrService.pressKey(key);
    if (!now) return void send();
    // What it is here, it sounds like and moves like: a press on the button, a tap on the card
    if (now.cell == null) this.sound.play('button');
    this.leaveEarly(this.earlyCards(now.cell ?? null, now.index ?? null, now.confirms ? null : now.actionId, now.twice), send);
  }

  /** How big a key is written on its cell (px): readable, and never most of the cell. */
  keySize(room: { w: number, h: number }): number {
    return Math.max(9, Math.min(15, room.w * 0.28, room.h * 0.26));
  }

  /** The keys that confirm what is picked: they stand on the confirm button. */
  get confirmKeys(): string[] {
    return (this.game?.keys ?? []).filter(key => key.now?.confirms).map(key => key.key);
  }

  /** The cards have stopped: what was done just before counts now, a tap on the same card, wherever it lies by now. */
  private catchUp() {
    for (const thing of this.early.take(performance.now())) {
      if ('key' in thing) {
        this.pressKey(thing.key);
        continue;
      }
      const tap = thing.tap, item = this.grid.find(cell => cell.id === tap.cell);
      if (item?.cards && tap.cardId && tap.starts === undefined) tap.index = item.cards.findIndex(card => card.id === tap.cardId);
      if (item && tap.index !== -1) this.tapCard(tap);
    }
  }

  private tapCard(tap: BoardTap) {
    this.answered = tap;
    // The second tap of a double tap is on the first one's card, also when that has risen from under the finger
    const last = this.lastTap;
    const again = !!last && tap.down - last.up <= DOUBLE_TAP_MS && Math.hypot(tap.x - last.x, tap.y - last.y) <= SAME_SPOT &&
      this.cardIdAt(last.cell, last.index!) === last.cardId;
    if (tap.starts !== undefined && !(again && last!.cardId === tap.cardId)) {
      this.pickMenu = this.lastTap = null;
      this.clearHint();
      void this.signalrService.pickCard(tap.cell, tap.index, tap.cardId, tap.starts, false);
      return;
    }
    if (again) tap = {...tap, cell: last!.cell, index: last!.index, cardId: last!.cardId};
    const cell = this.grid.find(item => item.id === tap.cell);
    if (cell) this.boardClick(cell, tap.index, tap.cardId, tap);
  }

  /** The card at a place on the screen, as its click would name it. */
  private cardUnder(at: Element | null): { cell: number, index: number, cardId: number | null } | null {
    const el = at?.closest<HTMLElement>('[data-cell-id]');
    const cell = el && this.boardEl?.contains(el) ? this.grid.find(item => item.id === Number(el.dataset['cellId'])) : undefined;
    const placed = at?.closest<HTMLElement>('.placed');
    const index = !cell ? null : cell.cards ? placed ? Number(placed.dataset['index']) : null : cell.topCard ? 0 : null;
    return cell && index !== null ? {cell: cell.id, index, cardId: this.cardIdAt(cell.id, index)} : null;
  }

  /**
   * The same for a card the player sees, when one tap on it is one pick of that card. boardClick has the other things a click
   * can be: a hand move, a menu, a square that is meant and not its card. (A hand the player may put in order: a card that
   * went along with the pointer was dragged there.)
   */
  private pressedCard(at: Element | null): PressedCard | null {
    const card = this.cardUnder(at), cell = this.grid.find(item => item.id === card?.cell), picking = this.picking;
    if (!card?.cardId || !cell || !picking || cell.canReorder || !this.game?.started || this.game.ended) return null;
    const {index, cardId} = card, isIt = (one: { cell: number, index: number }) => one.cell === cell.id && one.index === index;
    if (this.drafting)
      return picking.canPickCells.includes(cell.id) && !picking.canPick.some(isIt) ? null : {cell: cell.id, index, cardId, actionId: null};
    const starts = picking.starts.filter(start => start.startsWith === ActionStartEnum.Click && start.cards.some(isIt));
    if (starts.length !== 1 || this.selectedCellId !== null || this.handMovable(cell, index, cardId)) return null;
    return {cell: cell.id, index, cardId, actionId: starts[0].actionId};
  }

  /**
   * Every click on the board comes here (v0.38). While an action is being picked for, it goes to the server as a
   * pick: the server alone says what fits (a card that doesn't answers with a hint in the prompt), so nothing is
   * held back here. Otherwise a card that starts a click action starts it, or offers a choice when it could start
   * several things; everything else is the hand move as before. A second click on the same card soon after is a
   * double click; the first one has already done its own thing.
   */
  private boardClick(cell: GridItem, index: number | null, cardId: number | null, tap: BoardTap) {
    this.pickMenu = null;
    if (index !== null && this.isDoubleClick(cell.id, index, tap)) return;
    if (this.drafting) {
      this.pick(cell.id, index, cardId, null, false);
      return;
    }
    // The hand move as before: a known card of a spread-out cell is the card, anything else the cell.
    const unseen = cardId === null && index !== null && !!cell.cards && !!this.positionsBySource.get(cell.id)?.has(index);
    const handMove = () => unseen ? this.handMoveUnseen(cell, index!)
      : cardId !== null && cell.cards ? this.handMoveCard(cell, cardId) : this.handMoveCell(cell);
    // A card already in hand going to this cell: the drop comes first.
    const dropping = this.selectedCellId !== null && this.selectedCellId !== cell.id && !!this.layOn(cell.id);
    const actions = dropping ? [] : this.startsFor(cell.id, index, ActionStartEnum.Click);
    if (actions.length === 0) {
      // v0.61: a last card that lies anywhere is taken by itself: the room beside it is only a place to put cards
      if (index === null && !dropping && this.selectedCellId !== cell.id && cell.lastCard === 'anywhere' && cell.count) return;
      // v0.56: a card that can't be played says so
      if (index !== null && !dropping && this.selectedCellId === null && this.isRefused(cell, index, cardId)) this.refuse(cell.id, index);
      if (index !== null && !dropping && this.lastTap) this.lastTap.hand = this.handMovable(cell, index, cardId);
      handMove();
      return;
    }
    const movable = index !== null && this.handMovable(cell, index, cardId);
    if (actions.length === 1 && !movable) {
      this.clearHint();
      this.pick(cell.id, index, cardId, actions[0].actionId, false);
      return;
    }
    const menuWidth = 220;
    const menuHeight = 44 * (actions.length + (movable ? 1 : 0)) + 12;
    this.pickMenu = {
      x: Math.max(8, Math.min(this.lastPoint.x, window.innerWidth - menuWidth - 8)),
      y: Math.max(8, Math.min(this.lastPoint.y, window.innerHeight - menuHeight - 8)),
      actions, move: movable ? handMove : null, cell: cell.id, index, cardId,
    };
  }

  /** The choice menu: start this action with the card. */
  chooseAction(actionId: number) {
    const menu = this.pickMenu;
    this.pickMenu = null;
    if (!menu || this.animating) return;
    this.clearHint();
    this.pick(menu.cell, menu.index, menu.cardId, actionId, false);
  }

  /** The choice menu: move the card by hand, as a plain click would have. */
  chooseMove() {
    const move = this.pickMenu?.move;
    this.pickMenu = null;
    if (move && !this.animating) move();
  }

  /**
   * The actions of this kind (click / double click) the server says this card can start now; where none takes the card, or
   * no card was clicked (index null), those that start with the cell (v0.61).
   */
  private startsFor(cell: number, index: number | null, kind: ActionStartEnum): { actionId: number, name: string }[] {
    const starts = (this.picking?.starts ?? []).filter(start => start.startsWith === kind);
    const byCard = starts.filter(start => start.cards.some(c => c.cell === cell && c.index === index));
    return (byCard.length ? byCard : starts.filter(start => start.cells?.includes(cell)))
      .map(start => ({actionId: start.actionId, name: start.name}));
  }

  /** Whether the hand move would pick this card up (as the click handlers below decide). */
  private handMovable(cell: GridItem, index: number, cardId: number | null): boolean {
    if (!this.movesBySource.has(cell.id)) return false;
    const single = this.cardsBySource.get(cell.id);
    // A cell where any card may be taken: this very card; else the cell's top card is taken, whichever is clicked.
    return single ? (cardId !== null && single.has(cardId)) || !!this.positionsBySource.get(cell.id)?.has(index) : true;
  }

  /**
   * The second click of a double click on this card starts its double-click action (if it has one) and drops the
   * card the first click may have picked up by hand. The action: one the card could start before any picking (as
   * it was at the first click, or now), or, with this card the one picked, one the picking bar offers. No such action:
   * the card may be thrown (throwCard).
   */
  private isDoubleClick(cell: number, index: number, tap: BoardTap): boolean {
    const last = this.lastTap;
    const second = !!last && last.cell === cell && last.index === index && tap.down - last.up <= DOUBLE_TAP_MS;
    if (!second) {
      const doubleAction = this.drafting ? null : this.startsFor(cell, index, ActionStartEnum.DoubleClick)[0]?.actionId ?? null;
      this.lastTap = {...tap, doubleAction};
      return false;
    }
    this.lastTap = null;
    const picked = this.picking?.picked ?? [];
    const onlyThis = picked.length === 1 && picked[0].cell === cell && picked[0].index === index;
    const actionId = (!this.drafting ? this.startsFor(cell, index, ActionStartEnum.DoubleClick)[0]?.actionId : null)
      ?? (onlyThis ? this.picking?.quick?.[0]?.actionId : null)
      ?? last!.doubleAction;
    if (actionId === null || actionId === undefined) return !!last!.hand && !this.drafting && this.throwCard(cell, index, last!.cardId);
    this.selectedCellId = null;
    this.pickedCardId = null;
      this.pickedIndex = null;
    this.selectedVisibilityOption = null;
    this.clearHint();
    this.updateItemStyles();
    this.pick(cell, index, this.cardIdAt(cell, index), actionId, true);
    return true;
  }

  /**
   * v0.61: a double click throws a card that has one place to go and one way to lie there (its first click only picked it
   * up, or put it down). With several places it is in the hand after it, so the table shows them. With a way to lie to
   * choose, the second click is a click like any other: clicks go through the ways.
   */
  private throwCard(cell: number, index: number, cardId: number | null): boolean {
    // (an update between the two clicks may have put another card there, or ended the turn)
    const item = this.grid.find(one => one.id === cell);
    if (!item || this.cardIdAt(cell, index) !== cardId || !this.handMovable(item, index, cardId)) return false;
    const places = this.movesBySource.get(cell)!, ways = places.map(place => this.waysToLie(place));
    if (ways.some(way => way.length !== 1)) return false;
    this.clearHint();
    this.select(cell, index, cardId);
    if (places.length === 1) this.moveCard(cell, places[0].to, ways[0][0]);
    else this.selectFirstActiveOption();
    return true;
  }

  /** The id of the card at this place of a cell, when the player can see it (null: face down or not there). */
  private cardIdAt(cell: number, index: number): number | null {
    const item = this.grid.find(g => g.id === cell);
    const card = item?.cards ? item.cards[index] : index === 0 ? item?.topCard : null;
    return card?.id || null;
  }

  /** Picking bar: another action the one picked card could start (a double-click action), as a button. */
  quickAction(actionId: number) {
    const picked = this.picking?.picked?.[0];
    if (!picked || this.animating) return;
    this.pick(picked.cell, picked.index, this.cardIdAt(picked.cell, picked.index), actionId, true);
  }

  confirmPicks() {
    if (this.animating) return;
    this.sound.play('button');
    this.leaveEarly(this.earlyCards(null, null, null, false), () => this.signalrService.confirmPicks());
  }

  cancelPicks() {
    this.pickMenu = null;
    if (this.drafting) this.signalrService.cancelPicks();
  }

  /** Esc closes the choice menu, or cancels the picking. */
  @HostListener('document:keydown.escape')
  onEscape() {
    if (this.pickMenu) {
      this.pickMenu = null;
      return;
    }
    if (this.drafting && !this.animating) this.cancelPicks();
  }

  /** Remembers where the pointer went down (the choice menu opens there) and closes the menu on a press elsewhere. */
  @HostListener('document:pointerdown', ['$event'])
  onPointerDown(event: PointerEvent) {
    this.lastPoint = {x: event.clientX, y: event.clientY};
    this.pressedAt = event.timeStamp;
    if (this.pickMenu && !(event.target as HTMLElement)?.closest?.('.pick-menu')) this.pickMenu = null;
  }

  /** A click on the table itself, outside every cell and control, cancels the picking. */
  onTableClick(event: MouseEvent) {
    if (!this.drafting || this.animating) return;
    const target = event.target as HTMLElement;
    if (target.closest('.grid-item, .dock, .turn-banner, .win-backdrop, .pick-menu, app-game-messages, button, select')) return;
    this.cancelPicks();
  }

  toggleOption(option: play_game.VisibilityOption) {
    option.disabled = !option.disabled;
    if (option === this.selectedVisibilityOption && !this.usableOptions().includes(option)) {
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  /** The ways a card may lie on a place it can go to ("Team" is no way in a game without teams, unless it is the only one). */
  private waysToLie(target: { visibilities: number[] | null }): play_game.VisibilityOption[] {
    const allowed = this.visibilityOptions.filter(option =>
      target.visibilities === null || target.visibilities.includes(Number(option.value)));
    const real = allowed.filter(option => this.hasTeams || option.value !== play_game.VisibilityEnum.Team);
    // (in the tutorial a card lies as its cell has it, until Sam brings the other ways)
    const asTheCell = this.handedOut.has('table.place-as') ? null : real.find(option => option.value === play_game.VisibilityEnum.Cell);
    return asTheCell ? [asTheCell] : real.length ? real : allowed;
  }

  /**
   * How the picked-up card is laid on this cell: as the player chose, or the cell's only way when it has one, so
   * nobody has to choose what is already decided (v0.54). Null: it can't go there (as chosen).
   */
  private layOn(to: number): play_game.VisibilityOption | null {
    const target = this.selectedCellId === null || this.selectedVisibilityOption === null ? undefined
      : this.movesBySource.get(this.selectedCellId)?.find(t => t.to === to);
    if (!target) return null;
    const ways = this.waysToLie(target);
    return ways.length === 1 ? ways[0] : ways.find(option => option === this.selectedVisibilityOption) ?? null;
  }

  /** What "Place as" offers for the picked-up card: the ways of every place that has more than one. */
  get placeChoices(): play_game.VisibilityOption[] {
    if (this.selectedCellId === null) return [];
    const open = (this.movesBySource.get(this.selectedCellId) ?? []).map(t => this.waysToLie(t)).filter(ways => ways.length > 1);
    return this.visibilityOptions.filter(option => open.some(ways => ways.includes(option)));
  }

  /**
   * The choices to cycle through: the layers the player switched on that the game allows. If none of
   * those is allowed, every allowed one (so a card can always be moved where the game lets it). With nothing to
   * choose anywhere: one way of a place it can go to, which only colours the picked-up card.
   */
  private usableOptions(): play_game.VisibilityOption[] {
    if (this.selectedCellId === null) return [];
    const choices = this.placeChoices;
    if (choices.length === 0) {
      return (this.movesBySource.get(this.selectedCellId) ?? []).slice(0, 1).flatMap(t => this.waysToLie(t)).slice(0, 1);
    }
    const chosen = choices.filter(option => !option.disabled);
    return chosen.length ? chosen : choices;
  }

  /** Shows one random legal move or available button for a few seconds. */
  showHint() {
    const moves = [...this.movesBySource.entries()];
    const buttons = this.dockTriggers.filter(t => t.available !== false);
    const choices = moves.length + buttons.length;
    if (choices === 0) {
      this.setHint({text: 'Nothing to do right now.'});
      return;
    }
    const pick = Math.floor(Math.random() * choices);
    if (pick >= moves.length) {
      const button = buttons[pick - moves.length];
      this.setHint({buttonId: button.id, text: `Press "${button.name}"`});
      return;
    }
    const [from, targets] = moves[pick];
    const target = targets[Math.floor(Math.random() * targets.length)];
    this.setHint({from, to: target.to, text: `Move from ${this.cellName(from)} to ${this.cellName(target.to)}`});
  }

  private setHint(hint: { from?: number, to?: number, buttonId?: number, text: string, fromBot?: boolean }) {
    this.cancelHintTimer();
    this.hint = hint;
    this.updateItemStyles();
    if (!hint.fromBot) this.hintTimer = setTimeout(() => this.clearHint(), 4000);
  }

  /** A bot plays my own seat (I may still play myself). */
  get myBotSeat(): number | null {
    const me = this.game?.userAssignments?.find(a => a.userId === this.signalrService.connectionId)?.playerId;
    return me !== null && me !== undefined && this.game?.botPlayerIds?.includes(me) ? me : null;
  }

  /** Shows what the bot on my seat would do, on the board, until I approve it or the game changes. */
  showBotMove() {
    const intention = this.game?.myBotIntention;
    if (!intention) {
      this.setHint({text: 'Your bot has nothing to do right now.'});
      return;
    }
    this.setHint(intention.kind === 1
      ? {buttonId: intention.buttonId, text: 'Bot: ' + intention.text, fromBot: true}
      : {from: intention.from, to: intention.to, text: 'Bot: ' + intention.text, fromBot: true});
  }

  approveBotMove() {
    const seat = this.myBotSeat;
    if (seat !== null) this.signalrService.approveBotIntention(seat);
    this.clearHint();
  }

  private clearHint() {
    this.cancelHintTimer();
    if (this.hint) {
      this.hint = null;
      this.updateItemStyles();
    }
  }

  private cancelHintTimer() {
    if (this.hintTimer) clearTimeout(this.hintTimer);
    this.hintTimer = null;
  }

  private cellName(id: number): string {
    const label = this.grid.find(g => g.id === id)?.label;
    return label ? label : `cell ${id}`;
  }

  /** A game button: a dimmed one still takes the tap and says why it does nothing (a phone has no tooltip). */
  pressTrigger(trigger: ManualTrigger) {
    if (trigger.available === false) {
      this.setHint({text: `${trigger.name} is not available right now.${trigger.description ? ' ' + trigger.description : ''}`});
      return;
    }
    this.invokeTrigger(trigger.id);
  }

  invokeTrigger(triggerId: number) {
    if (this.animating) return;
    this.sound.play('button');
    this.leaveEarly(this.earlyCards(null, null, triggerId, false), () => this.signalrService.invokeExplicitTrigger(triggerId));
  }

  drop(event: CdkDragDrop<string[]>) {
    moveItemInArray(this.visibilityOptions, event.previousIndex, event.currentIndex);
  }

  private cycleVisibilityOption() {
    const activeOptions = this.usableOptions();
    const currentIndex = activeOptions.findIndex(opt => opt === this.selectedVisibilityOption);

    if (currentIndex === activeOptions.length - 1) {
      this.selectedVisibilityOption = null;
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.pickedIndex = null;
    } else {
      this.selectedVisibilityOption = activeOptions[currentIndex + 1];
    }
    this.updateItemStyles();
  }

  private selectFirstActiveOption() {
    this.selectedVisibilityOption = this.usableOptions()[0] ?? null;
    if (this.selectedVisibilityOption === null) {
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.pickedIndex = null;
    }
    this.updateItemStyles();
  }

  /** The "Team" layer only makes sense when the game has real (non-solo) teams. */
  get hasTeams(): boolean {
    return !!this.game?.teams?.some(t => !t.solo);
  }

  listenToGameObject() {
    this.signalrService.game$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((gameObject: Game) => {
      this.queue.push(gameObject);
      this.cameAt.set(gameObject, performance.now());
      if (this.queue.length > PlayGameComponent.MAX_QUEUED) {
        // Too far behind to replay everything: land what's moving and jump to the latest state.
        this.queue = [this.queue[this.queue.length - 1]];
        this.skipNextAnimation = true;
        this.motionPlayer.finish();
      }
      if (this.animating || this.waitsForGlide()) return;
      // (one that takes time starts at once, and what comes with any waits for its steps)
      if (this.drawing && takesNoTime(gameObject)) this.holdSteps(this.queue[0]);
      else this.playNext();
    });
  }

  /** The messages and sounds that come with an update wait until it is shown. */
  private holdSteps(update: Game) {
    const numbers = [...update.motions ?? [], ...update.steps ?? []].map(one => one.step);
    if (numbers.length) this.clock.set(Math.min(...numbers) - 1);
  }

  /**
   * v0.61: a timer's next step is here while the cards it lets go on still glide: its table is drawn right before they arrive
   * (Glides.wait), so they go on without a stop. Until then the player's taps count as ever.
   */
  private waitsForGlide(): boolean {
    const next = this.queue[0], ms = next ? this.motionPlayer.glides.wait(next.motions ?? [], isStill(next)) : 0;
    if (!ms) return false;
    this.holdSteps(next);
    this.glideTimer ??= this.zone.runOutsideAngular(() => setTimeout(() => {
      this.glideTimer = null;
      if (this.queue.length && !this.animating && !this.gone) this.zone.run(() => this.playNext());
    }, ms));
    return true;
  }

  /**
   * v0.61: a game that goes on by itself can send tables faster than a slow phone draws them. While one is drawn the next ones
   * wait outside; drawn one by one the phone would fall seconds behind. So all of them get in first, and then only the newest is
   * drawn (outdated).
   */
  private drawsAgain() {
    if (this.drawing) return;
    this.drawing = true;
    this.zone.runOutsideAngular(() => setTimeout(() => {
      this.drawing = false;
      if (this.queue.length && !this.animating && !this.gone && !this.waitsForGlide()) this.zone.run(() => this.playNext());
    }));
  }

  /** An update has landed: a moment worth a picture for the game's card in My games? */
  private landed(update: Game) {
    this.pictures.settled(this.tableEl?.nativeElement ?? null, !!update.started, !!update.ended,
      (update.grid ?? []).filter(cell => cell.topCard).length, !!update.goesOn);
  }

  /**
   * Shows the next queued update. With card moves to play, the board goes through the update step by step (it shows
   * what was true at each one, card-motion-player; its scores too, v0.59), and only then do buttons and legal moves update.
   * Meanwhile the player's clicks wait. One in which nothing takes time is drawn once (v0.61).
   */
  private async playNext() {
    const before = this.queue.splice(0, outdated(this.queue)); // (v0.61: not drawn by themselves, but counted; what glides goes all the way)
    before.forEach(update => this.landed(update));
    const gameObject = this.queue.shift();
    if (!gameObject) {
      this.animating = false;
      this.tellMoving();
      this.clock.set(ALL_STEPS);
      return;
    }
    this.themeService.setGameAppearance(gameObject.appearance ?? null);
    this.sound.game(gameObject.appearance);
    // A new game (Play again, Restart by anyone) closes the last game's win card before its cards move.
    if (!gameObject.ended) this.winCardHidden = true;
    const motions = gameObject.motions ?? [];
    // A game that hasn't started (the lobby after Save & play or a game loaded from the Library) starts a fresh
    // log: the last game's moves name cells this game may not have.
    if (!gameObject.started) this.feed = [];
    this.logMotions([...before, gameObject].flatMap(update => update.motions ?? []));
    const steps = gameObject.steps ?? [];
    // The steps are played on the table they started from: one this screen has not shown yet just appears
    const sameTable = !!this.game && this.grid.length === gameObject.grid.length &&
      this.cols === gameObject.width && this.rows === gameObject.height;
    const flies = sameTable && !this.skipNextAnimation && this.flies;
    this.skipNextAnimation = false;

    if (flies && !(takesNoTime(gameObject) && (isStill(gameObject) || !!this.game!.started === !!gameObject.started))) {
      this.animating = true;
      this.clocks.hold(gameObject);
      this.tellMoving();
      this.clearHint();
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.pickedIndex = null;
      this.selectedVisibilityOption = null;
      this.blockedCells = null;
      this.pickMenu = null;
      this.lastTap = null;
      // The picked cards and glows belong to the state before: the cards are moving now.
      this.pickGlow = null;
      this.pickCells = null;
      // Cards the player already picked for an action stay lifted while others move (the server keeps the
      // pick); dropping them here and lifting them again after the moves made them flicker.
      this.chosen = this.chosenOf(gameObject.picking ?? null);
      // v0.60: a question that has its answer leaves before the cards move, not after: they would fly behind its card
      if (this.game?.question && this.game.question.number !== gameObject.question?.number) {
        this.game = {...this.game, question: null};
        this.applyQuestion(null);
      }
      // v0.50: the first Start. The lobby is on screen, not the table, so the deal had no board to fly over and the
      // cards just appeared dealt (Restart animated, as the table was already there). The table is shown first, with
      // the cards as the lobby had them (the deck), and the deal plays over it.
      const tableIsNew = !!gameObject.started && !this.game!.started;
      if (tableIsNew) this.game = {...this.game!, started: true};
      const numbers = [...motions, ...steps].map(m => m.step);
      this.clock.set(Math.min(...numbers) - 1);
      this.openCells(gameObject, this.clock.reachedStep);
      this.cdr.detectChanges();
      if (tableIsNew) {
        // The board was not on screen yet: it gets its size, and its cells theirs, before cards fly over it
        this.positionGrid();
        this.cdr.detectChanges();
        this.boardView?.measureCells();
      }
      // Outside Angular: every card that lands would have it look through the whole app. What changes is drawn by
      // showCells, and the messages a step shows go into Angular by themselves (the clock).
      await this.zone.runOutsideAngular(() => this.motionPlayer.play(motions, steps, this.look,
        speedFactor(this.look.animationSpeed), step => {
          this.boardWas = this.boardEl?.getBoundingClientRect() ?? null;
          this.clock.set(step);
          if (this.openCells(gameObject, step)) this.zone.run(() => this.cdr.detectChanges());
        }));
      if (this.gone) return;
      this.settle(() => {
        this.clock.set(Math.max(...numbers));
        this.cdr.detectChanges();
        this.ribbonBottom = this.messages?.ribbonNow() ?? 0;
        this.applyState(gameObject);
      });
    } else {
      const updates = [...before, gameObject].map(update => update.motions ?? []), moved = updates.some(one => one.length);
      const setOff = flies && moved ? this.motionPlayer.still(updates, speedFactor(this.look.animationSpeed), performance.now() - (this.cameAt.get(gameObject) ?? 0)) : null;
      if (moved) this.letGo(updates.flat());
      this.applyState(gameObject);
      this.cdr.detectChanges();
      if (setOff) this.zone.runOutsideAngular(setOff);
    }
    // (Counted per update, not only when nothing is queued: with fast bots the next move always arrives before the board rests.)
    this.cdr.detectChanges();
    this.landed(gameObject);
    this.drawsAgain();
    const waits = this.queue.length > 0 && this.waitsForGlide();
    if (this.queue.length === 0 || waits) {
      this.animating = false;
      this.tellMoving();
      if (!waits) this.clock.set(ALL_STEPS);
      this.zone.run(() => this.catchUp());
      // (an update without moves plays nothing: a card that left on a tap still has to go home)
      void this.motionPlayer.home().then(() => this.tellMoving());
    } else {
      await this.playNext();
    }
  }

  /** A card picked up in a cell whose cards just moved, or a choice of what to do with one there, is put away. */
  private letGo(motions: CardMotion[]) {
    const moved = new Set(motions.flatMap(m => [m.from, m.to]));
    if (this.pickMenu && moved.has(this.pickMenu.cell)) this.pickMenu = null;
    if (this.selectedCellId === null || !moved.has(this.selectedCellId)) return;
    this.selectedCellId = null;
    this.pickedCardId = null;
    this.pickedIndex = null;
    this.selectedVisibilityOption = null;
  }

  /** Whether cards are on their way: an update plays, or one left on a tap. */
  private tellMoving() {
    this.clock.moving.set(this.animating || this.motionPlayer.away);
  }

  /** v0.59: a cell that comes into use is there right before its first card arrives (without one, with the update's end; one that goes, only then). */
  private openCells(to: Game, step: number): boolean {
    // (the next step there is: a step this player isn't told of leaves a gap in the numbers)
    const next = Math.min(...[...to.motions ?? [], ...to.steps ?? []].map(one => one.step).filter(number => number > step));
    const opens = (cell: GridItem) => cell.hidden && !to.grid.find(item => item.id === cell.id)?.hidden &&
      to.motions?.some(motion => motion.to === cell.id && motion.step <= next);
    if (!this.grid.some(opens)) return false;
    this.grid = this.grid.map(cell => opens(cell) ? {...cell, hidden: false} : cell);
    return true;
  }

  /** Draws these cells with these cards at once: one step of an update (card-motion-player). */
  private showCells(cells: CellCards[]) {
    const now = new Map(cells.map(cell => [cell.id, cell]));
    this.grid = this.grid.map(item => {
      const cell = now.get(item.id);
      return cell ? {...item, topCard: cell.topCard ?? undefined, cards: cell.cards, under: cell.under, count: cell.count} : item;
    });
    this.motionPlayer.glides.keep(this.grid);
    // Inside Angular (the moves play outside it): a card drawn here is clicked later
    this.zone.run(() => this.cdr.detectChanges());
  }

  /**
   * v0.59: where an effect on a player or on a value of the game plays: the value itself where it is on the screen (the
   * plate, the scoreboard), else the player's plate or line.
   */
  private spotOf(player: number | null, variable: number | null): HTMLElement | null {
    const root = this.boardEl?.closest('app-play-game') ?? document.body;
    const seen = (selector: string) => Array.from(root.querySelectorAll<HTMLElement>(selector)).find(el => {
      const r = el.getBoundingClientRect();
      return r.width > 0 && r.right > 0 && r.bottom > 0 && r.left < innerWidth && r.top < innerHeight;
    }) ?? null;
    if (player === null) return seen(`.variable-line[data-variable-id="${variable}"]`);
    const plate = `.plate[data-player-id="${player}"]`, line = `.player-card[data-player-id="${player}"]`, value = `[data-variable-id="${variable}"]`;
    return seen(`${plate}:has(${value})`) ?? seen(`${line} ${value}`) ?? seen(plate) ?? seen(line);
  }

  /** v0.59: these values read like this now: the plates, the scoreboard and the panels all show them from the game. */
  private showScores(values: VariableValue[]) {
    if (!this.game) return;
    const now = new Map(values.map(v => [`${v.variableId}:${v.ownerId}`, v]));
    const variables = (this.game.variables ?? []).map(v => now.get(`${v.variableId}:${v.ownerId}`) ?? v);
    this.game = {...this.game, variables};
    this.zone.run(() => this.cdr.detectChanges());
  }

  /** Shows a game state: board, buttons, legal moves, players and scores. */
  private applyState(gameObject: Game) {
    const couldAct = this.turnState === 'yours';
    const sawItRunning = !!this.game && !this.game.ended;
    this.game = gameObject;
    this.clocks.show(gameObject);
    this.timerTimes = timerTimes(gameObject.timers);
    this.panels.playing.set(gameObject.name ?? '');
    this.panels.gameFills.set(gameObject.board?.fill !== false);
    this.panels.gameFreeSpace.set(gameObject.board?.freeSpace !== false);
    this.panels.smallGaps.set(hasSmallGaps(gameObject.board));
    this.panels.gameOn.set(!!gameObject.started);
    if (!gameObject.ended) {
      this.winCardHidden = false;
      this.ending = null;
    }
    // The same table as its last step showed: its face-down cards keep their elements
    const last = new Map(this.grid.map(cell => [cell.id, cell]));
    for (const cell of gameObject.grid) if (cell.cards) nameBacks(last.get(cell.id)?.cards, cell.cards);
    this.grid = [...gameObject.grid];
    this.motionPlayer.glides.keep(this.grid);
    this.manualTriggers = gameObject.manualTriggers;
    this.movesBySource = new Map((gameObject.moves ?? []).map((m: MoveSource) => [m.from, m.targets]));
    this.movableCells = new Set(this.movesBySource.keys());
    this.cardsBySource = new Map((gameObject.moves ?? []).filter((m: MoveSource) => m.cardIds)
      .map((m: MoveSource) => [m.from, new Set(m.cardIds!)]));
    this.positionsBySource = new Map((gameObject.moves ?? []).filter((m: MoveSource) => m.positions?.length)
      .map((m: MoveSource) => [m.from, new Set(m.positions!)]));
    this.applyPicking(gameObject.picking ?? null);
    const refused = gameObject.picking?.refused;
    if (refused) this.refuse(refused.cell, refused.index, gameObject.picking!.prompt);
    this.dragCards = this.cardsToDrag();
    this.applyQuestion(gameObject.question ?? null);
    // Heard: the game ending (for those who saw it running), and this player's move coming up
    if (gameObject.ended) {
      if (sawItRunning) {
        this.sound.play('game.end');
        this.ending = gameObject.ending ?? null;
        // Only someone who was there when it ended is offered the app (now and then, see InstallService)
        this.installer.gameEnded();
      }
    } else if (gameObject.started && !couldAct) {
      const now: string = this.turnState;
      if (now === 'yours') this.sound.play('turn');
    }
    // A shown bot move is out of date once the game changes.
    if (this.hint?.fromBot) this.hint = null;
    // The picked-up card may not be movable any more (someone else moved, or the turn changed).
    const pickedGone = (this.pickedCardId !== null && !this.cardsBySource.get(this.selectedCellId!)?.has(this.pickedCardId)) ||
      (this.pickedIndex !== null && !this.positionsBySource.get(this.selectedCellId!)?.has(this.pickedIndex));
    if (this.selectedCellId !== null && (!this.movesBySource.has(this.selectedCellId) || pickedGone)) {
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.pickedIndex = null;
      this.selectedVisibilityOption = null;
    } else if (this.selectedCellId !== null && !this.usableOptions().includes(this.selectedVisibilityOption)) {
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
    if (this.cols != gameObject.width || this.rows != gameObject.height) {
      this.cols = gameObject.width;
      this.rows = gameObject.height;
    }
    // Board settings and cell names may differ from the last game (unchanged sizes are kept as they are)
    this.positionGrid();
    // v0.60: a board that is drawn only now (the game starts): the room for its names is kept around it once it stands
    if (gameObject.started && !this.boardEl) setTimeout(() => this.positionGrid());
  }

  /**
   * Draws what the server says about picking (v0.38): the cards that glow (those that can start an action, when
   * that action lets them glow, or those that can be picked now), the cells that can be picked, and the picks so
   * far. While an action is being picked for, the hand move is off: a card in hand is put down.
   */
  private applyPicking(picking: PickingView | null) {
    const glow = new Map<number, Set<number>>();
    const add = (cell: number, index: number) => {
      if (!glow.has(cell)) glow.set(cell, new Set());
      glow.get(cell)!.add(index);
    };
    if (picking && picking.actionId !== null && picking.actionId !== undefined) {
      (picking.canPick ?? []).forEach(c => add(c.cell, c.index));
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.pickedIndex = null;
      this.selectedVisibilityOption = null;
    } else {
      (picking?.starts ?? []).filter(start => start.glow).forEach(start => start.cards.forEach(c => add(c.cell, c.index)));
    }
    if (this.pickMenu && (!picking || this.drafting)) this.pickMenu = null;
    this.pickGlow = glow.size ? glow : null;
    const cells = this.drafting ? picking?.canPickCells ?? [] : (picking?.starts ?? []).filter(start => start.glow).flatMap(start => start.cells ?? []);
    this.pickCells = cells.length ? new Set(cells) : null;
    this.chosen = this.chosenOf(picking);
  }

  /** The cards picked so far for an action, per cell: place to order (null: none). */
  private chosenOf(picking: PickingView | null): Map<number, Map<number, number>> | null {
    const chosen = new Map<number, Map<number, number>>();
    if (picking && picking.actionId !== null && picking.actionId !== undefined) {
      for (const p of picking.picked ?? []) {
        if (!chosen.has(p.cell)) chosen.set(p.cell, new Map());
        chosen.get(p.cell)!.set(p.index, p.order);
      }
    }
    return chosen.size ? chosen : null;
  }

  /** Adds the moves to the table log ("Draw pile → Alice's hand · 2 cards"). */
  private logMotions(motions: CardMotion[]) {
    const lines: { text: string, plain: string }[] = [];
    // Consecutive identical moves (a deal) collapse into one line.
    for (const motion of motions) {
      if (motion.kind === CardMotionKind.Pause || motion.kind === CardMotionKind.Effect) continue;
      const words = (card: (motion: CardMotion) => string | undefined) => motion.kind === CardMotionKind.Shuffle
        ? `Shuffled ${this.cellName(motion.from)}`
        : motion.kind === CardMotionKind.Flip
        ? `Turned over ${card(motion) ?? 'a card'} in ${this.cellName(motion.from)}`
        : motion.kind === CardMotionKind.Peek
        ? `Somebody looked at a card in ${this.cellName(motion.from)}`
        : `${this.cellName(motion.from)} → ${this.cellName(motion.to!)}` +
        (motion.count > 1 ? ` · ${motion.count} cards` : card(motion) ? ` · ${card(motion)}` : '');
      const line = {text: words(m => m.card?.name), plain: words(() => undefined)};
      if (lines[lines.length - 1]?.text !== line.text) lines.push(line);
    }
    if (lines.length > 6) {
      const more = `… ${lines.length - 5} more moves`;
      lines.splice(3, lines.length - 5, {text: more, plain: more});
    }
    const seat = this.mySeat;
    const entries = lines.map(line => ({id: ++this.feedId, ...line, seat}));
    this.feed = [...entries.reverse(), ...this.feed].slice(0, 30);
  }

  private updateItemStyles() {
    this.itemStyles = {};
    this.blockedCells = null;
    if (this.selectedCellId !== null && this.selectedVisibilityOption !== null) {
      // A card picked from a spread-out cell glows on its own (in the visibility colour), not the whole cell; a pile
      // glows as a whole.
      this.itemStyles[this.selectedCellId] = this.pickedCard !== null
        ? [new CssStyle(CssStyleEnum.PickGlow, this.selectedVisibilityOption.background)]
        : [new CssStyle(CssStyleEnum.BoxShadow, `0 0 10px 5px ${this.selectedVisibilityOption.background}`)];
      this.blockedCells = new Set(this.grid
        .map(g => g.id)
        .filter(id => id !== this.selectedCellId && !this.layOn(id)));
    }
    if (this.hint?.from !== undefined && this.hint?.to !== undefined) {
      const glow = [new CssStyle(CssStyleEnum.BoxShadow, '0 0 12px 6px #ffc107')];
      this.itemStyles[this.hint.from] = glow;
      this.itemStyles[this.hint.to] = glow;
    }
  }

  /** `place`, `card` (v0.56): dropped there in the other cell, by a card that is in the hand already. */
  private moveCard(fromPosition: number, toPosition: number, visibilityOption: play_game.VisibilityOption, place: number | null = null, card: EarlyCard | null = null) {
    const lay = this.pickedIndex ?? (this.pickedCardId === null ? 0 : Math.max(0, this.placeOf(fromPosition, this.pickedCardId)));
    const send = (answer: () => Promise<void>) => card ? this.awaitAnswer([card], answer()) : this.leaveEarly([{from: fromPosition, place: lay, to: toPosition}], answer);
    let trueVisibility: string = visibilityOption.value;
    if (this.pickedIndex !== null) {
      // A card this player can't see has no id: the move names its place in the cell
      const position = this.pickedIndex;
      send(() => this.signalrService.moveCardAt(fromPosition, toPosition, +trueVisibility, position, place));
      this.selectedVisibilityOption = null;
      this.selectedCellId = null;
      this.pickedIndex = null;
      this.updateItemStyles();
      return;
    }
    const action = new Action(ActionEnum.MoveCard);
    action.addParameter(new Parameter(ActionParameterEnum.FromPositions, '' + fromPosition));
    action.addParameter(new Parameter(ActionParameterEnum.ToPosition, '' + toPosition));
    action.addParameter(new Parameter(ActionParameterEnum.Visibility, trueVisibility));
    if (this.pickedCardId !== null) action.addParameter(new Parameter(ActionParameterEnum.Card, '' + this.pickedCardId));
    if (place !== null) action.addParameter(new Parameter(ActionParameterEnum.Place, '' + place));
    send(() => this.signalrService.invokeExplicitAction(action));
    this.selectedVisibilityOption = null;
    this.selectedCellId = null;
    this.pickedCardId = null;
      this.pickedIndex = null;
    this.updateItemStyles();
  }


  // ---- v0.56: cards that leave before the server has answered, refused cards, dragging

  /** A tap for an action. The card leaves at once where the server said beforehand what this tap moves first. */
  private pick(cell: number, index: number | null, cardId: number | null, actionId: number | null, twice: boolean) {
    this.leaveEarly(this.earlyCards(cell, index, actionId, twice), () => this.signalrService.pickCard(cell, index, cardId, actionId, twice));
  }

  private earlyCards(cell: number | null, index: number | null, actionId: number | null, twice: boolean): CardWay[] {
    const now = this.earlyMoves?.update === this.game?.update ? this.earlyMoves!.moves : [];
    return now.find(move => move.cell === cell && move.index === index && move.actionId === actionId && move.doubleClick === twice)?.cards ?? [];
  }

  /** Whether cards fly at all on this screen now. */
  private get flies(): boolean {
    return !this.themeService.still && document.visibilityState !== 'hidden';
  }

  /** The cards fly off now, and the server is asked. */
  private leaveEarly(cards: CardWay[], ask: () => Promise<void>) {
    this.zone.runOutsideAngular(() => {
      const gone = this.flies && !this.animating ? cards.map(way => {
        const card = this.motionPlayer.take(way.from, way.place, this.look, speedFactor(this.look.animationSpeed));
        card?.flyTo(way.to, way.fast);
        return card;
      }).filter(card => !!card) : [];
      this.awaitAnswer(gone, ask());
    });
  }

  /**
   * The server's answer is in: the update it sent (if any) came just before. With cards moving in it, the early ones fly on
   * in there; else nothing came of the tap: they go back, with a shake. `taken`: it was a pick and the action wants more
   * (another pick, a confirm), so they go back without one.
   */
  private awaitAnswer(cards: EarlyCard[], answer: Promise<void>, taken: () => boolean = () => false) {
    cards.forEach(card => [card.held, card.waits] = [false, true]);
    this.tellMoving();
    void answer.catch(() => undefined).then(async () => {
      cards.forEach(card => card.waits = false);
      if (this.animating) return;
      const left = cards.filter(card => !card.gone).map(card => ({card, lay: card.lay}));
      await Promise.all(left.map(({card}) => card.back()));
      if (!taken()) left.forEach(({lay}) => this.motionPlayer.refuse(lay.cell, lay.place));
      this.tellMoving();
    });
  }

  /** A card this player would like to play and can't: one of their own, or one beside cards they can play. */
  private isRefused(cell: GridItem, index: number, cardId: number | null): boolean {
    if (!this.game?.started || this.game.ended || this.handMovable(cell, index, cardId)) return false;
    const starts = this.picking?.starts ?? [];
    if (starts.some(start => start.cells?.includes(cell.id) || start.cards.some(card => card.cell === cell.id && card.index === index))) return false;
    return !!cell.mine || !!this.refusalAt(cell.id, index) || this.cardsBySource.has(cell.id) || starts.some(start => start.cards.some(card => card.cell === cell.id));
  }

  private refusalAt(cell: number, index: number): string | null {
    return this.game?.refusals?.find(refusal => refusal.cards.some(card => card.cell === cell && card.index === index))?.text ?? null;
  }

  /** It shakes where it lies, with the reason the maker wrote (if any) over it. */
  private refuse(cell: number, index: number, text = this.refusalAt(cell, index)) {
    if (this.flies) this.motionPlayer.refuse(cell, index);
    if (this.refusalTimer) clearTimeout(this.refusalTimer);
    this.refusal = null;
    const el = text ? this.boardEl?.querySelector(`[data-cell-id="${cell}"]`) : null;
    const box = (el?.querySelector(`.placed[data-index="${index}"]`) ?? el?.querySelector('app-card') ?? el)?.getBoundingClientRect();
    if (!text || !box) return;
    this.refusal = {x: Math.max(90, Math.min(window.innerWidth - 90, box.left + box.width / 2)), y: Math.max(48, box.top - 6), text};
    this.refusalTimer = setTimeout(() => this.zone.run(() => {
      this.refusal = null;
      this.cdr.detectChanges();
    }), 2200);
  }

  private placeOf(cell: number, cardId: number): number {
    const item = this.grid.find(one => one.id === cell);
    return item?.cards ? item.cards.findIndex(card => card.id === cardId) : item?.topCard?.id === cardId ? 0 : -1;
  }

  /** Every card that has somewhere to be dragged to (its cell doesn't scroll the page then). */
  private cardsToDrag(): Map<number, Set<number>> | null {
    const found = new Map<number, Set<number>>();
    for (const cell of this.grid) {
      // (the top card of an open pile can't be taken away: nobody has told what lies under it, unless it shows through)
      const covers = !cell.cards && !!cell.topCard?.isFaceUp && (cell.count ?? 1) > 1 && !cell.under;
      const places = cell.cards ? cell.cards.map((_, i) => i) : cell.topCard && !covers ? [0] : [];
      const can = places.filter(index => this.dropTargets(cell.id, index).length > 0);
      if (can.length) found.set(cell.id, new Set(can));
    }
    return found.size ? found : null;
  }

  /** Where a card may be dropped now: where a hand move may put it, and where the actions it starts would take it. */
  private dropTargets(cellId: number, index: number): (DropTarget & { act: DragAct })[] {
    const cell = this.grid.find(item => item.id === cellId);
    if (!cell || !this.game?.started || this.game.ended) return [];
    const cardId = this.cardIdAt(cellId, index);
    const ordered = (id: number) => !!this.grid.find(item => item.id === id)?.canReorder;
    const found: (DropTarget & { act: DragAct })[] = [];
    if (this.drafting) {
      // The card picked last can be dragged onto what the action asks for next
      const picking = this.picking!;
      if (!picking.picked.some(card => card.cell === cellId && card.index === index)) return [];
      picking.canPickCells.filter(id => id !== cellId).forEach(id => found.push({cell: id, index: null, shown: true, places: false, act: {then: {cell: id, index: null}}}));
      picking.canPick.filter(card => card.cell !== cellId).forEach(card => found.push({...card, shown: true, places: false, act: {then: card}}));
      return found;
    }
    if (this.handMovable(cell, index, cardId) && (cell.cards && this.cardsBySource.has(cellId) || index === 0)) {
      this.movesBySource.get(cellId)!.forEach(target => found.push({cell: target.to, index: null, shown: true, places: ordered(target.to), act: {hand: true}}));
    }
    const now = this.earlyMoves?.update === this.game.update ? this.earlyMoves!.moves : [];
    for (const move of now.filter(one => one.cell === cellId && one.index === index && one.actionId !== null)) {
      const act = {actionId: move.actionId!, twice: move.doubleClick};
      const way = move.cards.find(card => card.from === cellId && card.place === index);
      if (way) found.push({cell: way.to, index: null, shown: true, places: false, act});
      move.drops.forEach(drop => found.push({...drop, places: false, act: {...act, then: drop}}));
    }
    // Back into its own hand, at another place
    if (found.length && cell.canReorder && cardId) found.push({cell: cellId, index: null, shown: false, places: true, act: {order: true}});
    return found;
  }

  /** The drag begins: the card is in the hand, and the table shows where it may go as it does for a tap. */
  private pickUp(cell: number, index: number): EarlyCard | null {
    const card = this.motionPlayer.take(cell, index, this.look, speedFactor(this.look.animationSpeed));
    if (!card) return null;
    this.dragged = {cell, index, cardId: this.cardIdAt(cell, index)};
    this.zone.run(() => {
      this.clearHint();
      this.pickMenu = null;
      this.refusal = null;
      const item = this.grid.find(one => one.id === cell)!;
      if (!this.drafting && this.handMovable(item, index, this.dragged!.cardId)) {
        this.select(cell, index, this.dragged!.cardId);
        this.selectFirstActiveOption();
      }
      this.cdr.detectChanges();
    });
    return card;
  }

  /** The card a hand move takes: this one, or a cell's top card where only that can be taken. */
  private select(cell: number, index: number, cardId: number | null) {
    const single = this.cardsBySource.has(cell);
    this.selectedCellId = cell;
    this.pickedCardId = single ? cardId : null;
    this.pickedIndex = single && !cardId ? index : null;
  }

  /** The card is no longer in the hand. */
  private putDown() {
    this.dragged = null;
    this.selectedCellId = null;
    this.pickedCardId = null;
    this.pickedIndex = null;
    this.selectedVisibilityOption = null;
    this.updateItemStyles();
    this.cdr.detectChanges();
    if (this.sizeWaits && !this.gone) this.positionGrid();
  }

  private dropCard(target: DropTarget, place: number | null, card: EarlyCard) {
    const from = this.dragged!;
    // The table may have changed while the card was held: it lies where it lies now, and may go where it may go now
    const index = from.cardId ? this.placeOf(from.cell, from.cardId) : from.index;
    const now = index < 0 ? undefined : this.dropTargets(from.cell, index).find(one => one.cell === target.cell && one.index === target.index);
    const act = now?.act;
    if (!now || !act || this.animating) {
      this.putDown();
      void card.back();
      return;
    }
    card.liesAt(index);
    if (act.hand) {
      this.select(from.cell, index, from.cardId); // (an update meanwhile forgot what was selected)
      const option = this.layOn(now.cell) ?? this.waysToLie(this.movesBySource.get(from.cell)!.find(t => t.to === now.cell)!)[0];
      if (option) this.moveCard(from.cell, now.cell, option, now.places ? place : null, card);
      else void card.back();
    } else if (act.order) {
      if (place !== null && place !== index) {
        this.boardView?.orderAs(from.cell, from.cardId!, place);
        this.signalrService.reorderCard(from.cell, from.cardId!, place);
        this.cdr.detectChanges();
      }
      void card.back(); // to where it lies now
    } else {
      const start = act.actionId === undefined ? Promise.resolve() : this.signalrService.pickCard(from.cell, index, from.cardId, act.actionId, !!act.twice);
      const then = act.then;
      this.awaitAnswer([card], then ? start.then(() => this.signalrService.pickCard(then.cell, then.index, then.index === null ? null : this.cardIdAt(then.cell, then.index), null, false)) : start,
        () => this.drafting && !this.picking?.refused);
    }
    this.putDown();
  }

  openPlayerAssignmentDialog(): void {
    const dialogRef = this.dialog.open(PlayerAssignmentDialogComponent, {
      width: '700px',
      maxWidth: '96vw',
      maxHeight: '100dvh',
      disableClose: false
    });

    dialogRef.afterClosed().subscribe(result => {
      // No need to start game here, it's already running
      console.log('Player assignment dialog closed');
    });
  }
}
