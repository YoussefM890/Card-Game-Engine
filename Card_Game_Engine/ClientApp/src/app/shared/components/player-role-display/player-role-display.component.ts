import {VariableScopeEnum, VariableValue} from "../../../create-game/namespace/classes/variable";
import {Component, OnDestroy, OnInit, effect, input, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {SignalRService} from "../../services/signalr.service";
import {TablePanelsService} from "../../services/table-panels.service";
import {VariableChoiceService} from "../../services/variable-choice.service";
import {Subscription} from "rxjs";

import {MatCardModule} from "@angular/material/card";
import {MatIconModule} from "@angular/material/icon";
import {MatChipsModule} from "@angular/material/chips";
import {MatTooltipModule} from "@angular/material/tooltip";
import {ClockFaceComponent} from "../../../play-game/table-clocks/clock-face.component";
import {TableClocksService} from "../../../play-game/table-clocks/table-clocks.service";
import {Game, UserPlayerAssignment} from "../../../play-game/namespace/classes/game";

@Component({
  selector: 'app-player-role-display',
  imports: [
    MatCardModule,
    MatIconModule,
    MatChipsModule,
    MatTooltipModule,
    ClockFaceComponent,
  ],
  templateUrl: './player-role-display.component.html',
  styleUrls: ['./player-role-display.component.scss', './player-role-display-panels.scss']
})
export class PlayerRoleDisplayComponent implements OnInit, OnDestroy {
  private signalrService = inject(SignalRService);

  readonly game = input<Game | null>(null); // Game object as source of truth
  /** v0.40: the players, the game's shared variables, or both (the table shows them as two panels). */
  readonly part = input<'all' | 'players' | 'variables'>('all');
  private panels = inject(TablePanelsService);
  /** v0.60: the timers that are shown at their player. */
  readonly clocks = inject(TableClocksService);
  private roomState = toSignal(this.signalrService.roomState$);

  constructor() {
    // v0.42: the Players panel tells the table whether the game has player variables (scores) shown to the players.
    effect(() => {
      if (this.part() !== 'players') return;
      this.panels.scoresShown.set((this.game()?.variables ?? []).some(v => v.scope === VariableScopeEnum.Player));
    });
  }
  currentUserId: string | null = null;

  private gameSubscription?: Subscription;
  private userInfoSubscription?: Subscription;

  get userAssignments(): UserPlayerAssignment[] {
    return this.game()?.userAssignments || [];
  }

  get assignedUsers(): UserPlayerAssignment[] {
    return this.userAssignments.filter(u => u.playerId !== null);
  }

  /** Seats played by bots, shown like players (as "Bot"). */
  get botAssignments(): UserPlayerAssignment[] {
    const seated = new Set(this.assignedUsers.map(a => a.playerId));
    return (this.game()?.botPlayerIds ?? []).filter(playerId => !seated.has(playerId)).map(playerId => ({
      userId: 'bot:' + playerId, userName: this.botFor(playerId), playerId, isRoomOwner: false,
    }));
  }

  /** A person whose connection dropped; the room keeps their seat for a while. */
  isDropped(assignment: UserPlayerAssignment): boolean {
    return this.roomState()?.participants?.find(p => p.userId === assignment.userId)?.isConnected === false;
  }

  /** v0.58: a bot that plays on for someone who left says for whom. */
  private botFor(playerId: number): string {
    const kept = this.roomState()?.keptSeats?.find(s => s.playerId === playerId);
    return kept ? `Bot for ${kept.name}` : 'Bot';
  }

  /** v0.58: seats kept for players who left the running game: they stay in the list, with their values. */
  get leftAssignments(): UserPlayerAssignment[] {
    const taken = new Set([...this.assignedUsers.map(a => a.playerId), ...(this.game()?.botPlayerIds ?? [])]);
    return (this.roomState()?.keptSeats ?? []).filter(s => !taken.has(s.playerId)).map(s => ({
      userId: 'left:' + s.playerId, userName: `${s.name} (left)`, playerId: s.playerId, isRoomOwner: false,
    }));
  }

  /** A person's seat that a bot also plays. */
  hasBot(assignment: UserPlayerAssignment): boolean {
    return !assignment.userId.startsWith('bot:') && !!this.game()?.botPlayerIds?.includes(assignment.playerId);
  }

  /** People in seats, then bots. */
  get shownAssignments(): UserPlayerAssignment[] {
    return [...this.assignedUsers, ...this.botAssignments, ...this.leftAssignments];
  }

  get spectatorCount(): number {
    return this.userAssignments.filter(u => u.playerId === null).length;
  }

  ngOnInit(): void {
    // Subscribe to connection ID from service
    this.userInfoSubscription = this.signalrService.connectionId$.subscribe(connectionId => {
      this.currentUserId = connectionId;
    });
  }

  ngOnDestroy(): void {
    this.gameSubscription?.unsubscribe();
    this.userInfoSubscription?.unsubscribe();
  }

  isCurrentUser(assignment: UserPlayerAssignment): boolean {
    return assignment.userId === this.currentUserId;
  }

  getPlayerForAssignment(assignment: UserPlayerAssignment): any {
    const game = this.game();
    if (!assignment.playerId || !game?.players) return null;
    return game.players.find(p => p.id === assignment.playerId);
  }

  /** Name of the player's team, or null when they play on their own. */
  getTeamName(assignment: UserPlayerAssignment): string | null {
    const player = this.getPlayerForAssignment(assignment);
    const team = this.game()?.teams?.find(t => t.id === player?.teamId);
    return team && !team.solo ? team.name : null;
  }

  /** Game and team variable values this user may see ("Red Team: Tricks" for team values). */
  get sharedVariables(): { id: number, label: string, display: string, hidden: boolean }[] {
    const game = this.game();
    return (game?.variables ?? [])
      .filter(v => v.scope !== VariableScopeEnum.Player)
      .map(v => {
        const label = v.scope === VariableScopeEnum.Team
          ? `${game?.teams?.find(t => t.id === v.ownerId)?.name ?? 'Team'}: ${v.name}`
          : v.name;
        return {id: v.variableId, label, display: v.display, hidden: this.choice.isHidden(game?.name, label)};
      });
  }

  // v0.44: each player picks which variables they see (their own choice, kept in the browser per game).
  private choice = inject(VariableChoiceService);
  /** The player is ticking which variables to see (every one is listed, with a box). */
  choosing = false;
  /** The hidden ones are shown for a look. */
  showHidden = false;

  /** The lines of the panel: everything while choosing; else what the player did not hide. */
  get variableLines() {
    const all = this.sharedVariables;
    return this.choosing ? all : all.filter(v => !v.hidden || this.showHidden);
  }

  get hiddenCount(): number {
    return this.sharedVariables.filter(v => v.hidden).length;
  }

  toggleHidden(label: string) {
    this.choice.toggle(this.game()?.name, label);
  }

  /** The player variable values of one player that this user may see. */
  getPlayerVariables(assignment: UserPlayerAssignment): VariableValue[] {
    return (this.game()?.variables ?? [])
      .filter(v => v.scope === VariableScopeEnum.Player && v.ownerId === assignment.playerId);
  }
}
