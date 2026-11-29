import {VariableScopeEnum, VariableValue} from "../../../create-game/namespace/classes/variable";
import {Component, Input, OnDestroy, OnInit} from '@angular/core';
import {SignalRService} from "../../services/signalr.service";
import {Subscription} from "rxjs";
import {CommonModule} from "@angular/common";
import {MatCardModule} from "@angular/material/card";
import {MatIconModule} from "@angular/material/icon";
import {MatChipsModule} from "@angular/material/chips";
import {MatTooltipModule} from "@angular/material/tooltip";
import {Game, UserPlayerAssignment} from "../../../play-game/namespace/classes/game";

@Component({
  selector: 'app-player-role-display',
  standalone: true,
  imports: [
    CommonModule,
    MatCardModule,
    MatIconModule,
    MatChipsModule,
    MatTooltipModule
  ],
  templateUrl: './player-role-display.component.html',
  styleUrl: './player-role-display.component.scss'
})
export class PlayerRoleDisplayComponent implements OnInit, OnDestroy {
  @Input() game: Game | null = null; // Game object as source of truth
  currentUserId: string | null = null;

  private gameSubscription?: Subscription;
  private userInfoSubscription?: Subscription;

  constructor(private signalrService: SignalRService) {
  }

  get userAssignments(): UserPlayerAssignment[] {
    return this.game?.userAssignments || [];
  }

  get assignedUsers(): UserPlayerAssignment[] {
    return this.userAssignments.filter(u => u.playerId !== null);
  }

  /** Seats played by bots, shown like players (as "Bot"). */
  get botAssignments(): UserPlayerAssignment[] {
    const seated = new Set(this.assignedUsers.map(a => a.playerId));
    return (this.game?.botPlayerIds ?? []).filter(playerId => !seated.has(playerId)).map(playerId => ({
      userId: 'bot:' + playerId, userName: 'Bot', playerId, isRoomOwner: false,
    }));
  }

  /** A person's seat that a bot also plays. */
  hasBot(assignment: UserPlayerAssignment): boolean {
    return !assignment.userId.startsWith('bot:') && !!this.game?.botPlayerIds?.includes(assignment.playerId);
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
    if (!assignment.playerId || !this.game?.players) return null;
    return this.game.players.find(p => p.id === assignment.playerId);
  }

  /** Name of the player's team, or null when they play on their own. */
  getTeamName(assignment: UserPlayerAssignment): string | null {
    const player = this.getPlayerForAssignment(assignment);
    const team = this.game?.teams?.find(t => t.id === player?.teamId);
    return team && !team.solo ? team.name : null;
  }

  /** Game and team variable values this user may see ("Red Team: Tricks" for team values). */
  get sharedVariables(): { label: string, display: string }[] {
    return (this.game?.variables ?? [])
      .filter(v => v.scope !== VariableScopeEnum.Player)
      .map(v => ({
        label: v.scope === VariableScopeEnum.Team
          ? `${this.game?.teams?.find(t => t.id === v.ownerId)?.name ?? 'Team'}: ${v.name}`
          : v.name,
        display: v.display,
      }));
  }

  /** The player variable values of one player that this user may see. */
  getPlayerVariables(assignment: UserPlayerAssignment): VariableValue[] {
    return (this.game?.variables ?? [])
      .filter(v => v.scope === VariableScopeEnum.Player && v.ownerId === assignment.playerId);
  }
}
