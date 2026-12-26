import {Component, computed, DestroyRef, inject, input, signal} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {MatIcon} from "@angular/material/icon";
import {SignalRService} from "../../shared/services/signalr.service";
import {Game} from "../namespace/classes/game";

/** How long somebody's connection may be gone before the table says so (a phone that slept for a moment). */
const SAID_AFTER = 8000;

/**
 * v0.58: a player left the running game, or lost the connection. Everyone reads whom the table waits for; the host can
 * let a bot play on. The seat stays theirs: when they are back they play again.
 * The bots that stopped at the host's number wait here too: the Bots panel may be closed.
 */
@Component({
  selector: 'app-waiting-for',
  imports: [MatIcon],
  templateUrl: './waiting-for.component.html',
  styleUrl: './waiting-for.component.scss',
})
export class WaitingForComponent {
  private signalr = inject(SignalRService);

  readonly game = input<Game | null>(null);
  readonly host = input(false);

  private readonly room = toSignal(this.signalr.roomState$, {initialValue: null});
  private readonly bots = toSignal(this.signalr.botPanel$, {initialValue: null});
  /** The number of moves in a row the bots stopped at (null: they play). */
  protected readonly botsStopped = computed(() => this.host() && !this.game()?.ended && this.bots()?.stopped ? this.bots()!.autoMoveCap : null);
  /** When each person's connection was first seen gone, by user id. */
  private readonly goneSince = new Map<string, number>();
  private readonly now = signal(Date.now());

  protected readonly missing = computed(() => {
    const game = this.game();
    const room = this.room();
    const now = this.now();
    if (!game?.started || game.ended || !room) return [];
    const bots = new Set(room.botPlayerIds ?? []);
    const role = (id: number) => game.players?.find(p => p.id === id)?.role ?? '';
    const left = (room.keptSeats ?? []).filter(s => !s.byBot && !bots.has(s.playerId))
      .map(s => ({playerId: s.playerId, name: s.name, role: role(s.playerId), why: 'left the game'}));
    const gone = room.participants.filter(p => p.assignedPlayer && p.isConnected === false && !bots.has(p.assignedPlayer.id))
      .filter(p => now - (this.goneSince.get(p.userId) ?? now) >= SAID_AFTER)
      .map(p => ({playerId: p.assignedPlayer!.id, name: p.userName, role: role(p.assignedPlayer!.id), why: 'lost the connection'}));
    return [...left, ...gone];
  });

  constructor() {
    const watch = setInterval(() => {
      const people = this.room()?.participants ?? [];
      const at = Date.now();
      for (const p of people) {
        if (p.isConnected !== false) this.goneSince.delete(p.userId);
        else if (!this.goneSince.has(p.userId)) this.goneSince.set(p.userId, at);
      }
      // (nothing to look at again while everyone is here)
      if (this.goneSince.size) this.now.set(at);
    }, 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(watch));
  }

  goOn() {
    this.signalr.continueBots();
  }

  letBotPlay(playerId: number) {
    this.signalr.addBot(playerId);
  }
}
