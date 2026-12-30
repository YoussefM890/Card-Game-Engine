import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {count} from '../../shared/functions/stats-words';
import {whenText} from '../../shared/functions/when-text';
import {AppProblem, OwnerStatsService, ProblemKind, StatsFile} from '../../shared/services/owner-stats.service';
import {StatsFileComponent} from '../stats-file.component';

/** v0.62: what went wrong in the app, each once, with how often. */
@Component({
  selector: 'app-errors-part',
  imports: [MatIcon, MatProgressSpinner, StatsFileComponent],
  templateUrl: './errors-part.component.html',
  styleUrls: ['../manage.scss', '../stats.scss', './errors-part.component.scss'],
})
export class ErrorsPartComponent implements OnInit {
  private stats = inject(OwnerStatsService);
  readonly all = signal<AppProblem[] | null>(null);
  readonly file = signal<StatsFile | null>(null);
  readonly failed = signal<string | null>(null);
  readonly showDone = signal(false);
  readonly open = signal<number | null>(null);
  readonly left = computed(() => (this.all() ?? []).filter(p => !p.done));
  readonly shown = computed(() => this.showDone() ? (this.all() ?? []).filter(p => p.done) : this.left());
  readonly count = count;
  readonly when = (at: number) => whenText(at * 1000);
  readonly kinds: Record<ProblemKind, string> = {rule: 'A rule was skipped', server: 'The server', page: 'A page broke', ai: 'The AI didn\'t answer'};

  ngOnInit() {
    void this.look();
  }

  async look() {
    try {
      const {problems, file} = await this.stats.problems();
      this.all.set(problems);
      this.file.set(file);
      this.failed.set(null);
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
    }
  }

  async done(problem: AppProblem, is: boolean) {
    try {
      await this.stats.problemDone(problem.id, is);
      this.all.update(all => all!.map(p => p.id === problem.id ? {...p, done: is} : p));
      this.failed.set(null);
    } catch (e: any) {
      this.failed.set(e?.message ?? String(e));
    }
  }
}
