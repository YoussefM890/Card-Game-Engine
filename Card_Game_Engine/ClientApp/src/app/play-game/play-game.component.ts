import {Component, HostListener, Inject, OnDestroy, OnInit} from '@angular/core';
import {GameMessagesComponent} from "./game-messages/game-messages.component";
import {GridComponent} from "../_reusable-components/grid/grid.component";
import {MatButton} from "@angular/material/button";
import {DOCUMENT, NgStyle} from "@angular/common";
import {CdkDrag, CdkDragDrop, CdkDropList, moveItemInArray} from "@angular/cdk/drag-drop";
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

@Component({
  selector: 'app-play-game',
  standalone: true,
  imports: [
    GameMessagesComponent,
    GridComponent,
    MatButton,
    CdkDropList,
    CdkDrag,
    NgStyle,
    MatTooltip,
    NavComponent,
    MatIcon,
    PlayerRoleDisplayComponent,
    BotPanelComponent,
  ],
  templateUrl: './play-game.component.html',
  styleUrl: './play-game.component.scss'
})
export class PlayGameComponent implements OnInit, OnDestroy {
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

  constructor(
    @Inject(DOCUMENT) private document: Document,
    private signalrService: SignalRService,
    private dialog: MatDialog
  ) {
  }

  @HostListener('window:resize', ['$event'])
  onResize(event) {
    this.positionGrid();
  }

  ngOnInit(): void {
    this.listenToGameObject();
    this.listenToUserInfo();
  }

  ngOnDestroy(): void {
    this.cancelHintTimer();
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

  startGame() {
    console.log('Starting game');
    this.signalrService.invokeExplicitTrigger(TriggerEnum.GameStart);
  }

  positionGrid() {
    this.gridStyles = generateGridDimensionsFromHeight(this.cols, this.rows, 0.8, 1.25, 0.8, 0)
  }

  /**
   * Click a card to pick it up (only cells you may take from), click it again to change its visibility,
   * then click a cell that isn't greyed out to put it there. Clicking another card you may take picks
   * that one up instead.
   */
  onCellClick(item: GridItem) {
    this.clearHint();
    if (this.selectedCellId === item.id) {
      this.cycleVisibilityOption();
    } else if (this.selectedCellId !== null && this.selectedVisibilityOption !== null &&
      this.canDrop(this.selectedCellId, item.id, this.selectedVisibilityOption)) {
      this.moveCard(this.selectedCellId, item.id, this.selectedVisibilityOption);
    } else if (this.movesBySource.has(item.id)) {
      this.selectedCellId = item.id;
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
    } else {
      this.selectedVisibilityOption = activeOptions[currentIndex + 1];
    }
    this.updateItemStyles();
  }

  private selectFirstActiveOption() {
    this.selectedVisibilityOption = this.usableOptions()[0] ?? null;
    if (this.selectedVisibilityOption === null) this.selectedCellId = null;
    this.updateItemStyles();
  }

  /** The "Team" layer only makes sense when the game has real (non-solo) teams. */
  get hasTeams(): boolean {
    return !!this.game?.teams?.some(t => !t.solo);
  }

  listenToGameObject() {
    this.signalrService.game$.subscribe((gameObject: Game) => {
      this.game = gameObject;
      this.grid = [...gameObject.grid];
      this.manualTriggers = gameObject.manualTriggers;
      this.movesBySource = new Map((gameObject.moves ?? []).map((m: MoveSource) => [m.from, m.targets]));
      // A shown bot move is out of date once the game changes.
      if (this.hint?.fromBot) this.hint = null;
      // The picked-up card may not be movable any more (someone else moved, or the turn changed).
      if (this.selectedCellId !== null && !this.movesBySource.has(this.selectedCellId)) {
        this.selectedCellId = null;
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
    });
  }

  private updateItemStyles() {
    this.itemStyles = {};
    this.blockedCells = null;
    if (this.selectedCellId !== null && this.selectedVisibilityOption !== null) {
      this.itemStyles[this.selectedCellId] = [
        new CssStyle(CssStyleEnum.BoxShadow, `0 0 10px 5px ${this.selectedVisibilityOption.background}`)
      ];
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
    this.signalrService.invokeExplicitAction(action);
    this.selectedVisibilityOption = null;
    this.selectedCellId = null;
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
