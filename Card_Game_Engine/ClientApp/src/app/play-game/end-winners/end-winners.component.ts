import {Component, computed, input} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {Game} from "../namespace/classes/game";

/** v0.58: who won, on the end card, as End Game said it: players, sides, a draw or nobody. Nothing when it said nothing. */
@Component({
  selector: 'app-end-winners',
  imports: [MatIcon],
  template: `
    @if (shown(); as won) {
      <div [class.none]="!won.names.length" class="won">
        <span class="won-title">{{ won.title }}</span>
        @if (won.names.length) {
          <ul>
            @for (name of won.names; track $index) {
              <li><mat-icon aria-hidden="true">emoji_events</mat-icon>{{ name }}</li>
            }
          </ul>
        }
      </div>
    }
  `,
  styleUrl: './end-winners.component.scss',
})
export class EndWinnersComponent {
  readonly game = input<Game | null>(null);
  readonly mySeat = input<number | null>(null);
  /** The people in the room by the seat they have. */
  readonly people = input<{ name: string, seat: string | null }[]>([]);

  protected readonly shown = computed<{ title: string, names: string[] } | null>(() => {
    const game = this.game();
    const won = game?.won;
    if (!won) return null;
    if (won.kind === 'draw') return {title: 'A draw', names: []};
    if (won.kind === 'nobody') return {title: (game!.players?.length ?? 0) > 1 ? 'Nobody won' : 'You lost', names: []};
    const names = won.playerIds.map(id => this.nameOf(game!, id));
    if (won.kind === 'teams') {
      const teams = won.teamIds.map(id => game!.teams?.find(t => t.id === id)?.name ?? '').filter(Boolean);
      return {title: `${teams.join(' and ')} won`, names};
    }
    return {title: names.length > 1 ? 'Winners' : 'Winner', names};
  });

  /** The seat, with who plays it: "North (you)", "East (Alice)". */
  private nameOf(game: Game, id: number): string {
    const role = game.players?.find(p => p.id === id)?.role ?? '';
    if (id === this.mySeat()) return `${role} (you)`;
    const person = this.people().find(p => p.seat === role)?.name;
    if (person) return person === role ? role : `${role} (${person})`;
    return game.botPlayerIds?.includes(id) ? `${role} (bot)` : role;
  }
}
