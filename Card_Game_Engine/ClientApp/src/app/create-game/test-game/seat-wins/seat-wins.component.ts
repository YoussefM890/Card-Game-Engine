import {Component, computed, input} from '@angular/core';
import {SeatWins, SeatWinsReport} from "../../../shared/services/simulate.service";

/**
 * v0.58, "Is my game fair?": how often each seat (or side) won the simulated games, with a line where an equal chance
 * would be. Rows, not a pie: the difference to the line is what matters.
 */
@Component({
  selector: 'app-seat-wins',
  templateUrl: './seat-wins.component.html',
  styleUrl: './seat-wins.component.scss',
})
export class SeatWinsComponent {
  readonly wins = input.required<SeatWinsReport>();
  /** The level of the bots that played ("Medium"). */
  readonly level = input('');
  /** The run stopped at its time limit. */
  readonly cut = input(false);

  /** Sides when the game names sides as winners, else seats. */
  protected readonly rows = computed<SeatWins[]>(() => this.wins().teams.length ? this.wins().teams : this.wins().seats);

  /** The scale ends a little after the longest bar, and never before 40%. */
  private readonly scale = computed(() => Math.min(100, Math.max(40, ...this.rows().map(r => Math.max(r.percent, r.fair) * 1.15))));

  protected width(percent: number): number {
    return Math.min(100, percent * 100 / this.scale());
  }

  protected readonly rest = computed(() => {
    const w = this.wins();
    const games = (n: number) => `${n} ${n === 1 ? 'game' : 'games'}`;
    return [
      w.draws ? `${games(w.draws)} ended in a draw` : '',
      w.nobody ? `nobody won ${games(w.nobody)}` : '',
      w.notSaid ? `${games(w.notSaid)} ended without saying who won` : '',
    ].filter(Boolean).join(', ');
  });
}
