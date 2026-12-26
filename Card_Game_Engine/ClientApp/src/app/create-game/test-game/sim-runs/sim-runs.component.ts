import {Component, computed, inject, input, output, signal} from '@angular/core';
import {DatePipe} from "@angular/common";
import {MatIcon} from "@angular/material/icon";
import {SimulateRun, SimulateRunsService} from "./simulate-runs.service";

/** The game on the Test page now, to compare the runs with. */
export interface GameNow {
  name: string;
  way: string;
  print: string;
}

/** Rows shown before "Show all". */
const FEW = 5;

/** What a run was played with, when it isn't the game as it is now (empty: it is). */
export function notThisGame(run: SimulateRun, now: GameNow): string {
  if (run.game !== now.name) return `Played with another game: ${run.game || 'without a name'}`;
  if (run.way !== now.way) return run.way ? `Played with another way to play: ${run.way}` : 'Played with the game itself, not this way to play';
  return run.print === now.print ? '' : 'Played before the game was last changed';
}

/** v0.58: every run of Simulate since the builder was opened, newest first. A click opens its whole report. */
@Component({
  selector: 'app-sim-runs',
  imports: [DatePipe, MatIcon],
  templateUrl: './sim-runs.component.html',
  styleUrl: './sim-runs.component.scss',
})
export class SimRunsComponent {
  protected readonly store = inject(SimulateRunsService);
  readonly now = input.required<GameNow>();
  readonly opened = output<void>();
  protected readonly all = signal(false);

  protected readonly rows = computed(() => (this.all() ? this.store.runs() : this.store.runs().slice(0, FEW)).map(run => ({
    run, old: notThisGame(run, this.now()), wins: this.wins(run), wrong: this.wrong(run),
  })));
  protected readonly more = computed(() => this.store.runs().length - FEW);

  open(id: number) {
    this.store.openId.set(id);
    this.opened.emit();
  }

  /** The main result: how often each side or seat won ("South 38%, West 28%"), or how the games ended. */
  private wins({report}: SimulateRun): string {
    const wins = report.wins;
    const rows = wins?.teams.length ? wins.teams : wins?.seats ?? [];
    if (!report.finished) return 'No game was finished';
    if (!wins?.games) return "It isn't said who won";
    if (wins.nobody === wins.games) return 'Nobody won';
    // Everyone wins or loses together: one number says it all
    if (wins.together) return `Won ${Math.round(rows[0].percent)}% of the games`;
    const said = rows.slice(0, 6).map(r => `${r.name} ${Math.round(r.percent)}%`);
    return (rows.length === 1 ? 'Won: ' : 'Wins: ') + said.join(', ') + (rows.length > 6 ? ', …' : '');
  }

  private wrong({report}: SimulateRun): string {
    const failed = report.tests.filter(t => !t.passed).length;
    return [
      report.stuck ? `${report.stuck} got stuck` : '',
      report.hitMoveCap ? `${report.hitMoveCap} never ended` : '',
      report.crashed ? `${report.crashed} crashed` : '',
      failed ? `${failed} ${failed === 1 ? 'test' : 'tests'} failed` : '',
      report.timedOut ? `${report.games} of ${report.gamesAsked} played in the time` : '',
    ].filter(Boolean).join(', ');
  }
}
