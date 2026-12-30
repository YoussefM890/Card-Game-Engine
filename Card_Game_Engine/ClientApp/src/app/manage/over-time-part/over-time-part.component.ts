import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {count, lasting, share} from '../../shared/functions/stats-words';
import {OwnerStatsService, TimeStats} from '../../shared/services/owner-stats.service';
import {CurveComponent} from '../curve.component';
import {StatsFileComponent} from '../stats-file.component';

const STEPS = ['Opened the app', 'Went into a room', 'Started a game', 'Played one to its end'];

/** v0.62: how the app was used over a day, a week, a month or a year. */
@Component({
  selector: 'app-over-time-part',
  imports: [CurveComponent, MatIcon, MatProgressSpinner, StatsFileComponent],
  templateUrl: './over-time-part.component.html',
  styleUrls: ['../manage.scss', '../stats.scss', './over-time-part.component.scss'],
})
export class OverTimePartComponent implements OnInit {
  private stats = inject(OwnerStatsService);
  readonly times = [{days: 1, name: '24 hours'}, {days: 7, name: '7 days'}, {days: 30, name: '30 days'}, {days: 365, name: 'A year'}];
  readonly days = signal(1);
  readonly all = signal<TimeStats | null>(null);
  readonly failed = signal<string | null>(null);
  readonly count = count;
  readonly share = share;
  readonly lasting = lasting;
  readonly number = (n: number) => n.toLocaleString('en');

  readonly lines = computed(() => {
    const curve = this.all()?.curve ?? [];
    return [{name: 'People', one: 'person', points: curve.map(m => ({at: m.at, value: m.people}))}, {name: 'Rooms', one: 'room', points: curve.map(m => ({at: m.at, value: m.rooms}))}];
  });
  readonly steps = computed(() => {
    const steps = this.all()?.people?.steps ?? [0, 0, 0, 0];
    return STEPS.map((name, i) => ({name, visits: steps[i], part: steps[0] ? steps[i] / steps[0] : 0}));
  });
  readonly games = computed(() => {
    const all = this.all()?.games ?? [];
    const sum = (of: 'started' | 'finished' | 'left') => all.reduce((n, g) => n + g[of], 0);
    return {started: sum('started'), finished: sum('finished'), left: sum('left')};
  });

  ngOnInit() {
    void this.show(1);
  }

  async show(days: number) {
    this.days.set(days);
    try {
      const all = await this.stats.overTime(days);
      if (days !== this.days()) return;
      this.all.set(all);
      this.failed.set(null);
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
    }
  }

  /** Against the same time before it ("12 the 7 days before"). */
  get before(): string {
    const before = this.all()?.before;
    const name = this.times.find(t => t.days === this.days())!.name;
    return before?.visits ? `${before.people} the ${this.days() === 365 ? 'year' : name} before` : '';
  }
}
