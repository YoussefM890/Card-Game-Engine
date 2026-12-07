import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {picturesFrom} from "../_reusable-components/card/card-visuals";
import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, HostListener, OnDestroy, OnInit, ViewChild, DOCUMENT, inject, DestroyRef} from '@angular/core';
import {GameMessagesComponent} from "./game-messages/game-messages.component";
import {GridComponent} from "../_reusable-components/grid/grid.component";

import {NgStyle} from "@angular/common";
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
import {Subscription} from "rxjs";
import {MatDialog} from "@angular/material/dialog";
import {
  PlayerAssignmentDialogComponent
} from "../shared/components/player-assignment-dialog/player-assignment-dialog.component";
import {MatIcon} from "@angular/material/icon";
import {PlayerRoleDisplayComponent} from "../shared/components/player-role-display/player-role-display.component";
import {MoveSource, MoveTarget} from "./namespace/classes/moves";
import {BotPanelComponent} from "./bot-panel/bot-panel.component";
import {DebugPanelComponent} from "./debug-panel/debug-panel.component";
import {ResolvedAppearance, ThemeService} from "../shared/services/theme.service";
import {CardMotionPlayer, speedFactor} from "./namespace/card-motion-player";
import {SoundService} from "../shared/services/sound.service";
import {GamePicturesService} from "../shared/services/game-pictures.service";
import {ALL_STEPS, AnimationClockService} from "./namespace/animation-clock.service";
import {CardMotion, CardMotionKind} from "./namespace/classes/game";

@Component({
  selector: 'app-play-game',
  imports: [
    GameMessagesComponent,
    GridComponent,
    NgStyle,
    MatTooltip,
    NavComponent,
    MatIcon,
    PlayerRoleDisplayComponent,
    BotPanelComponent,
    DebugPanelComponent,
  ],
  templateUrl: './play-game.component.html',
  styleUrl: './play-game.component.scss'
})
export class PlayGameComponent implements OnInit, OnDestroy, AfterViewInit {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private document = inject<Document>(DOCUMENT);
  private signalrService = inject(SignalRService);
  private dialog = inject(MatDialog);
  private themeService = inject(ThemeService);
  private cdr = inject(ChangeDetectorRef);
  private clock = inject(AnimationClockService);
  private sound = inject(SoundService);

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

  /** Hand moves this user may make now, by the cell the card is taken from. */
  movesBySource = new Map<number, MoveTarget[]>();

  /** Cells where any card may be taken: the cards this user may pick from each (others are dimmed). */
  cardsBySource = new Map<number, Set<number>>();

  /** The card picked up from a cell where any card may be taken (null: the top card of selectedCellId). */
  pickedCardId: number | null = null;

  get pickedCard(): { cell: number, cardId: number } | null {
    return this.selectedCellId !== null && this.pickedCardId !== null
      ? {cell: this.selectedCellId, cardId: this.pickedCardId} : null;
  }

  /** Cells greyed out while a card is picked up: the places it can't go with the chosen visibility. */
  blockedCells: Set<number> | null = null;

  /**
   * A hint being shown: a move (two cells) or a button. Cleared after a few seconds, or, for the bot on
   * your own seat (fromBot), when you approve it or the game changes.
   */
  hint: { from?: number, to?: number, buttonId?: number, text: string, fromBot?: boolean } | null = null;
  private hintTimer: any = null;

  /** Room owner: the bot panel is open. */
  showBots = false;

  /** Room owner: the debugger panel is open. */
  showDebug = false;

  /** The look in use (table, card back...). */
  look: ResolvedAppearance;

  /** Recent moves, newest first, for the side panel. */
  feed: { id: number, text: string }[] = [];
  private feedId = 0;

  @ViewChild('tableEl') tableEl: ElementRef<HTMLElement>;
  private resizeObserver: ResizeObserver | null = null;
  private readonly motionPlayer = new CardMotionPlayer(() => this.tableEl?.nativeElement ?? null, this.sound);
  private readonly pictures = inject(GamePicturesService);
  private lookSub: Subscription;

  /** Updates waiting for the board to finish animating the one before (played in order, never cut short). */
  private queue: Game[] = [];
  /** Cards are moving: the board and buttons wait. */
  animating = false;
  /** Far behind (a reconnect, a hidden tab): the next update is shown at once, without its moves. */
  private skipNextAnimation = false;
  private static readonly MAX_QUEUED = 3;

  constructor() {
    this.look = this.themeService.current;
    this.lookSub = this.themeService.appearance$.subscribe(look => this.look = look);
  }

  ngAfterViewInit(): void {
    // The board fits the table: re-measure when the table changes size (window, side panels).
    if (typeof ResizeObserver !== 'undefined' && this.tableEl) {
      this.resizeObserver = new ResizeObserver(() => this.positionGrid());
      this.resizeObserver.observe(this.tableEl.nativeElement);
    }
  }

  @HostListener('window:resize', ['$event'])
  onResize(event) {
    this.positionGrid();
  }

  ngOnInit(): void {
    picturesFrom.set('room'); // the table shows the room's game, whatever the builder holds
    this.sound.table(true);
    this.listenToGameObject();
    this.listenToUserInfo();
  }

  ngOnDestroy(): void {
    this.cancelHintTimer();
    this.motionPlayer.finish();
    this.sound.table(false);
    this.resizeObserver?.disconnect();
    this.lookSub?.unsubscribe();
    // Outside a game the game's own look no longer applies.
    this.themeService.setGameAppearance(null);
    if (this.userInfoSubscription) {
      this.userInfoSubscription.unsubscribe();
    }
  }

  listenToUserInfo() {
    this.userInfoSubscription = this.signalrService.userInfo$.subscribe(userInfo => {
      if (!userInfo) return;
      this.userInfo = userInfo;
    });
  }

  /** The player closed the win card to look at the final table (it comes back with the next game's end). */
  winCardHidden = false;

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

  /** Seats the host can take in one click: theirs, free ones and bot seats (not another person's). */
  get playAsSeats(): { id: number, role: string, bot: boolean }[] {
    const me = this.signalrService.connectionId;
    const takenByOthers = new Set((this.game?.userAssignments ?? [])
      .filter(a => a.userId !== me && a.playerId !== null).map(a => a.playerId));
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

  startGame() {
    console.log('Starting game');
    this.signalrService.invokeExplicitTrigger(TriggerEnum.GameStart);
  }

  /** Sizes the board to fit the table (cells are cards: 3 wide by 4 high), leaving room for banner and dock. */
  positionGrid() {
    const table = this.tableEl?.nativeElement;
    if (!table || !this.cols || !this.rows) {
      this.gridStyles = generateGridDimensionsFromHeight(this.cols, this.rows, 0.8, 1.25, 0.8, 0);
      return;
    }
    // Same gaps as the grid's table style: rows leave room for the cell names under the cards.
    const colGap = 8;
    const rowGap = 22;
    const availableWidth = Math.max(120, table.clientWidth - 120);
    // 208 px leaves room for the banner, a top cell's name strip and a one-line button row; a row that wraps (many buttons) takes more,
    // and the board stays centred, so it gives up twice the extra height (it never covers the bottom hand).
    const dock = table.querySelector('.dock') as HTMLElement | null;
    if (dock) this.resizeObserver?.observe(dock);
    const extraDock = Math.max(0, (dock?.offsetHeight ?? 0) - 42);
    const availableHeight = Math.max(120, table.clientHeight - 208 - 2 * extraDock);
    const cellWidth = Math.min(
      (availableWidth - colGap * (this.cols - 1)) / this.cols,
      ((availableHeight - rowGap * (this.rows - 1)) / this.rows) * 3 / 4,
      150,
    );
    const cellHeight = cellWidth * 4 / 3;
    this.gridStyles = {
      width: `${cellWidth * this.cols + colGap * (this.cols - 1)}px`,
      height: `${cellHeight * this.rows + rowGap * (this.rows - 1)}px`,
    };
  }

  /** Cells this player may pick a card up from now. */
  get movableCells(): Set<number> {
    return new Set(this.movesBySource.keys());
  }

  /** "yours": this player can act; "waiting": seated but nothing to do; "watching": no seat. */
  get turnState(): 'yours' | 'waiting' | 'watching' {
    const seated = this.game?.userAssignments?.some(a => a.userId === this.signalrService.connectionId && a.playerId !== null);
    if (!seated) return 'watching';
    const canAct = this.movesBySource.size > 0 || this.manualTriggers.some(t => t.available !== false);
    return canAct ? 'yours' : 'waiting';
  }

  get turnTitle(): string {
    if (this.game?.paused) return 'Paused by the host’s debugger';
    if (this.animating) return 'Cards on the move…';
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
    if (this.animating) return '';
    if (this.turnState !== 'yours') return '';
    if (this.selectedCellId !== null) return 'Now pick where it goes';
    const sources = [...this.movesBySource.keys()];
    if (sources.length > 0) {
      const names = [...new Set(sources.map(id => this.cellName(id)))];
      return names.length <= 2 ? `Pick a card from ${names.join(' or ')}` : 'Pick up a glowing card';
    }
    const buttons = this.manualTriggers.filter(t => t.available !== false).map(t => `“${t.name}”`);
    return buttons.length ? `Press ${buttons.slice(0, 2).join(' or ')}` : '';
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
  onCellClick(item: GridItem) {
    if (this.animating) return;
    this.clearHint();
    if (this.selectedCellId === item.id) {
      this.cycleVisibilityOption();
    } else if (this.selectedCellId !== null && this.selectedVisibilityOption !== null &&
      this.canDrop(this.selectedCellId, item.id, this.selectedVisibilityOption)) {
      this.moveCard(this.selectedCellId, item.id, this.selectedVisibilityOption);
    } else if (this.movesBySource.has(item.id) && !this.cardsBySource.has(item.id)) {
      // (In a cell where any card may be taken, the player clicks the card itself: onCardClick.)
      this.selectedCellId = item.id;
      this.pickedCardId = null;
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  /**
   * A card clicked in a spread-out cell. With a card in hand and this cell a place it may go, it's a drop (any
   * card of the target cell will do); else, in a cell where any card may be taken, it picks that card up (clicking
   * it again changes its visibility, like a pile); else it counts as a click on the cell.
   */
  onCardClick(cell: GridItem, cardId: number) {
    if (this.animating) return;
    const dropping = this.selectedCellId !== null && this.selectedCellId !== cell.id &&
      this.selectedVisibilityOption !== null && this.canDrop(this.selectedCellId, cell.id, this.selectedVisibilityOption);
    if (dropping || !this.cardsBySource.get(cell.id)?.has(cardId)) {
      this.onCellClick(cell);
      return;
    }
    this.clearHint();
    if (this.selectedCellId === cell.id && this.pickedCardId === cardId) {
      this.cycleVisibilityOption();
    } else {
      this.selectedCellId = cell.id;
      this.pickedCardId = cardId;
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  toggleOption(option: play_game.VisibilityOption) {
    option.disabled = !option.disabled;
    if (option === this.selectedVisibilityOption && !this.usableOptions().includes(option)) {
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
  }

  /** Whether the picked-up card may go to a cell with this visibility choice. */
  private canDrop(from: number, to: number, option: play_game.VisibilityOption): boolean {
    const target = this.movesBySource.get(from)?.find(t => t.to === to);
    return !!target && (target.visibilities === null || target.visibilities.includes(Number(option.value)));
  }

  /** The visibility choices the game allows somewhere for the picked-up card. */
  private allowedOptions(from: number): play_game.VisibilityOption[] {
    const targets = this.movesBySource.get(from) ?? [];
    return this.visibilityOptions.filter(option =>
      targets.some(t => t.visibilities === null || t.visibilities.includes(Number(option.value))));
  }

  /**
   * The choices to cycle through: the layers the player switched on that the game allows. If none of
   * those is allowed, every allowed one (so a card can always be moved where the game lets it).
   */
  private usableOptions(): play_game.VisibilityOption[] {
    if (this.selectedCellId === null) return [];
    const allowed = this.allowedOptions(this.selectedCellId);
    const chosen = allowed.filter(option => !option.disabled);
    return chosen.length ? chosen : allowed;
  }

  /**
   * The visibility layers are hidden when the game only ever allows Cell (the card simply takes the
   * visibility of the cell it is put on), since there is nothing to choose.
   */
  get showVisibilityLayers(): boolean {
    const targets = [...this.movesBySource.values()].flat();
    if (targets.length === 0) return true;
    return !targets.every(t => t.visibilities?.length === 1 && t.visibilities[0] === Number(play_game.VisibilityEnum.Cell));
  }

  /** Shows one random legal move or available button for a few seconds. */
  showHint() {
    const moves = [...this.movesBySource.entries()];
    const buttons = this.manualTriggers.filter(t => t.available !== false);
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

  invokeTrigger(triggerId: number) {
    if (this.animating) return;
    this.sound.play('button');
    this.signalrService.invokeExplicitTrigger(triggerId);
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
      if (this.queue.length > PlayGameComponent.MAX_QUEUED) {
        // Too far behind to replay everything: land what's moving and jump to the latest state.
        this.queue = [this.queue[this.queue.length - 1]];
        this.skipNextAnimation = true;
        this.motionPlayer.finish();
      }
      if (!this.animating) this.playNext();
    });
  }

  /**
   * Shows the next queued update. With card moves to play, the board switches to the new cards first (each
   * destination hidden until its card lands), the moves play step by step, and only then do scores, buttons and
   * legal moves update. Meanwhile the player's clicks wait.
   */
  private async playNext() {
    const gameObject = this.queue.shift();
    if (!gameObject) {
      this.animating = false;
      this.clock.set(ALL_STEPS);
      return;
    }
    this.themeService.setGameAppearance(gameObject.appearance ?? null);
    // A new game (Play again, Restart by anyone) closes the last game's win card before its cards move.
    if (!gameObject.ended) this.winCardHidden = true;
    const motions = gameObject.motions ?? [];
    // A game that hasn't started (the lobby after Save & play or a game loaded from the Library) starts a fresh
    // log: the last game's moves name cells this game may not have.
    if (!gameObject.started) this.feed = [];
    this.logMotions(motions);
    const animate = motions.length > 0 && !this.skipNextAnimation && !this.look.reduceMotion &&
      document.visibilityState !== 'hidden' &&
      !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    this.skipNextAnimation = false;

    if (animate) {
      this.animating = true;
      this.clearHint();
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.selectedVisibilityOption = null;
      this.blockedCells = null;
      // Remember how the touched piles look now, before the board switches to the new state.
      this.motionPlayer.captureStandIns(motions);
      this.grid = [...gameObject.grid];
      if (this.cols != gameObject.width || this.rows != gameObject.height) {
        this.cols = gameObject.width;
        this.rows = gameObject.height;
      }
      this.cdr.detectChanges();
      this.positionGrid();
      this.cdr.detectChanges();
      this.clock.set(motions[0].step - 1);
      await this.motionPlayer.play(motions, this.look, speedFactor(this.look.animationSpeed),
        step => this.clock.set(step));
      this.clock.set(motions[motions.length - 1].step);
    }

    this.applyState(gameObject);
    // This update has landed: a moment worth a picture for the game's card in My games? (Counted per update,
    // not only when nothing is queued: with fast bots the next move always arrives before the board rests.)
    this.cdr.detectChanges();
    this.pictures.settled(this.tableEl?.nativeElement ?? null, !!gameObject.started, !!gameObject.ended,
      (gameObject.grid ?? []).filter(cell => cell.topCard).length);
    if (this.queue.length === 0) {
      this.animating = false;
      this.clock.set(ALL_STEPS);
    } else {
      await this.playNext();
    }
  }

  /** Shows a game state: board, buttons, legal moves, players and scores. */
  private applyState(gameObject: Game) {
    const couldAct = this.turnState === 'yours';
    const sawItRunning = !!this.game && !this.game.ended;
    this.game = gameObject;
    if (!gameObject.ended) this.winCardHidden = false;
    this.grid = [...gameObject.grid];
    this.manualTriggers = gameObject.manualTriggers;
    this.movesBySource = new Map((gameObject.moves ?? []).map((m: MoveSource) => [m.from, m.targets]));
    this.cardsBySource = new Map((gameObject.moves ?? []).filter((m: MoveSource) => m.cardIds)
      .map((m: MoveSource) => [m.from, new Set(m.cardIds!)]));
    // Heard: the game ending (for those who saw it running), and this player's move coming up
    if (gameObject.ended) {
      if (sawItRunning) this.sound.play('game.end');
    } else if (gameObject.started && !couldAct) {
      const now: string = this.turnState;
      if (now === 'yours') this.sound.play('turn');
    }
    // A shown bot move is out of date once the game changes.
    if (this.hint?.fromBot) this.hint = null;
    // The picked-up card may not be movable any more (someone else moved, or the turn changed).
    const pickedGone = this.pickedCardId !== null && !this.cardsBySource.get(this.selectedCellId!)?.has(this.pickedCardId);
    if (this.selectedCellId !== null && (!this.movesBySource.has(this.selectedCellId) || pickedGone)) {
      this.selectedCellId = null;
      this.pickedCardId = null;
      this.selectedVisibilityOption = null;
    } else if (this.selectedCellId !== null && !this.usableOptions().includes(this.selectedVisibilityOption)) {
      this.selectFirstActiveOption();
    }
    this.updateItemStyles();
    if (this.cols != gameObject.width || this.rows != gameObject.height) {
      this.cols = gameObject.width;
      this.rows = gameObject.height;
      this.positionGrid();
    }
  }

  /** Adds the moves to the table log ("Draw pile → Alice's hand · 2 cards"). */
  private logMotions(motions: CardMotion[]) {
    const lines: string[] = [];
    // Consecutive identical moves (a deal) collapse into one line.
    for (const motion of motions) {
      if (motion.kind === CardMotionKind.Pause) continue;
      const text = motion.kind === CardMotionKind.Shuffle
        ? `Shuffled ${this.cellName(motion.from)}`
        : `${this.cellName(motion.from)} → ${this.cellName(motion.to!)}` +
        (motion.count > 1 ? ` · ${motion.count} cards` : motion.card ? ` · ${motion.card.name}` : '');
      if (lines[lines.length - 1] !== text) lines.push(text);
    }
    if (lines.length > 6) lines.splice(3, lines.length - 5, `… ${lines.length - 5} more moves`);
    const entries = lines.map(text => ({id: ++this.feedId, text}));
    this.feed = [...entries.reverse(), ...this.feed].slice(0, 30);
  }

  private updateItemStyles() {
    this.itemStyles = {};
    this.blockedCells = null;
    if (this.selectedCellId !== null && this.selectedVisibilityOption !== null) {
      // A card picked from a spread-out cell glows on its own (in the visibility colour), not the whole cell.
      this.itemStyles[this.selectedCellId] = this.pickedCardId !== null
        ? [new CssStyle(CssStyleEnum.PickGlow, this.selectedVisibilityOption.background)]
        : [new CssStyle(CssStyleEnum.BoxShadow, `0 0 10px 5px ${this.selectedVisibilityOption.background}`)];
      const option = this.selectedVisibilityOption;
      this.blockedCells = new Set(this.grid
        .map(g => g.id)
        .filter(id => id !== this.selectedCellId && !this.canDrop(this.selectedCellId, id, option)));
    }
    if (this.hint?.from !== undefined && this.hint?.to !== undefined) {
      const glow = [new CssStyle(CssStyleEnum.BoxShadow, '0 0 12px 6px #ffc107')];
      this.itemStyles[this.hint.from] = glow;
      this.itemStyles[this.hint.to] = glow;
    }
  }

  private moveCard(fromPosition: number, toPosition: number, visibilityOption: play_game.VisibilityOption) {
    console.log(`Moving card ${fromPosition} to ${toPosition} with visibility ${visibilityOption.display}`);
    let trueVisibility: string = visibilityOption.value;
    const action = new Action(ActionEnum.MoveCard);
    action.addParameter(new Parameter(ActionParameterEnum.FromPositions, '' + fromPosition));
    action.addParameter(new Parameter(ActionParameterEnum.ToPosition, '' + toPosition));
    action.addParameter(new Parameter(ActionParameterEnum.Visibility, trueVisibility));
    if (this.pickedCardId !== null) action.addParameter(new Parameter(ActionParameterEnum.Card, '' + this.pickedCardId));
    this.signalrService.invokeExplicitAction(action);
    this.selectedVisibilityOption = null;
    this.selectedCellId = null;
    this.pickedCardId = null;
    this.updateItemStyles();
  }


  openPlayerAssignmentDialog(): void {
    const dialogRef = this.dialog.open(PlayerAssignmentDialogComponent, {
      width: '700px',
      maxWidth: '90vw',
      disableClose: false
    });

    dialogRef.afterClosed().subscribe(result => {
      // No need to start game here, it's already running
      console.log('Player assignment dialog closed');
    });
  }
}
