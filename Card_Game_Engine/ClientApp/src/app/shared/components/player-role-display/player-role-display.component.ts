import {VariableScopeEnum, VariableValue} from "../../../create-game/namespace/classes/variable";
import {Component, OnDestroy, OnInit, effect, input, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {SignalRService} from "../../services/signalr.service";
import {TablePanelsService} from "../../services/table-panels.service";
import {Subscription} from "rxjs";

import {MatCardModule} from "@angular/material/card";
import {MatIconModule} from "@angular/material/icon";
import {MatChipsModule} from "@angular/material/chips";
import {MatTooltipModule} from "@angular/material/tooltip";
import {Game, UserPlayerAssignment} from "../../../play-game/namespace/classes/game";

@Component({
  selector: 'app-player-role-display',
  imports: [
    MatCardModule,
    MatIconModule,
    MatChipsModule,
    MatTooltipModule,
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
      userId: 'bot:' + playerId, userName: 'Bot', playerId, isRoomOwner: false,
    }));
  }

  /** A person whose connection dropped; the room keeps their seat for a while. */
  isDropped(assignment: UserPlayerAssignment): boolean {
    return this.roomState()?.participants?.find(p => p.userId === assignment.userId)?.isConnected === false;
  }

  /** A person's seat that a bot also plays. */
  hasBot(assignment: UserPlayerAssignment): boolean {
    return !assignment.userId.startsWith('bot:') && !!this.game()?.botPlayerIds?.includes(assignment.playerId);
  }

  /** People in seats, then bots. */
  get shownAssignments(): UserPlayerAssignment[] {
    return [...this.assignedUsers, ...this.botAssignments];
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
  get sharedVariables(): { label: string, display: string }[] {
    return (this.game()?.variables ?? [])
      .filter(v => v.scope !== VariableScopeEnum.Player)
      .map(v => ({
        label: v.scope === VariableScopeEnum.Team
          ? `${this.game()?.teams?.find(t => t.id === v.ownerId)?.name ?? 'Team'}: ${v.name}`
          : v.name,
        display: v.display,
      }));
  }

  /** The player variable values of one player that this user may see. */
  getPlayerVariables(assignment: UserPlayerAssignment): VariableValue[] {
    return (this.game()?.variables ?? [])
      .filter(v => v.scope === VariableScopeEnum.Player && v.ownerId === assignment.playerId);
  }
}
