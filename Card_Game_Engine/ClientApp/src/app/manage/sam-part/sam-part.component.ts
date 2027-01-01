import {Component, computed, inject, OnDestroy, OnInit, signal} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {lasting} from '../../shared/functions/stats-words';
import {whenText} from '../../shared/functions/when-text';
import {Learner, LearnerStats, OwnerStatsService} from '../../shared/services/owner-stats.service';
import {AskComponent} from '../ask.component';
import {StatsFileComponent} from '../stats-file.component';
import {alsoWords, chapterWords, finishedWords, furthest, stepWords, stops} from './learners';

const EVERY = 5000;

/** v0.63: who learns with Sam: who is in a chapter at this moment, and how far everybody came. */
@Component({
  selector: 'app-sam-part',
  imports: [MatIcon, MatProgressSpinner, StatsFileComponent],
  template: `
    <div class="head">
      <h2>Sam</h2>
      <span class="hint">Who learns to make games with him, and how far they come</span>
    </div>

    @if (failed(); as why) {
      <p class="note"><mat-icon aria-hidden="true">warning_amber</mat-icon><span>{{ why }}</span></p>
    }
    @if (all(); as it) {
      <app-stats-file [file]="it.file"/>
      <p class="none stops"><span><b>{{ it.learners.length }}</b> {{ it.learners.length === 1 ? 'person' : 'people' }}</span>
        @for (stop of stops(); track stop[0]) { <span>{{ $first ? 'finished ' : '' }}{{ stop[0] }}: <b>{{ stop[1] }}</b></span> }
      </p>

      <section>
        <h3>Here now</h3>
        @for (who of it.here; track $index) {
          <article class="entry">
            <div class="text">
              <h3><i aria-hidden="true" class="dot"></i>{{ who.name ?? noName }}@if (also(known().get(who.id ?? '')); as names) { <span class="also">{{ names }}</span> }</h3>
              <div class="meta">
                @if (who.chapter; as chapter) {
                  <span class="where">{{ words(chapter) }}</span>
                  <span>step {{ who.step }} of {{ who.steps }}</span>
                }
                <span>in it for {{ lasts(who.since) }}</span>
              </div>
            </div>
          </article>
        } @empty {
          <p class="none">Nobody is in a chapter at this moment.</p>
        }
      </section>

      <section>
        <h3>Everybody</h3>
        @for (one of it.learners; track one.id) {
          <article class="entry">
            <div class="text">
              <h3>@if (here().has(one.id)) { <i aria-label="Here now" class="dot" role="img" title="Here now"></i> }{{ one.name ?? noName }}@if (also(one); as names) { <span class="also" title="Other names that were used in the same browser">{{ names }}</span> }</h3>
              <div class="meta">
                <span class="where">{{ words(furthest(one)) }}</span>
                @if (stuckAt(one); as step) { <span>{{ step }}</span> }
                <span>{{ finished(one) }}</span>
                <span>last time {{ when(one.last) }}</span>
                <span>first time {{ when(one.first) }}</span>
              </div>
            </div>
            <button (click)="remove(one)" [attr.aria-label]="'Delete ' + (one.name ?? noName)" [disabled]="busy()" class="btn small bare" title="Delete" type="button"><mat-icon aria-hidden="true">delete</mat-icon></button>
          </article>
        } @empty {
          <p class="none">Nobody yet. Somebody is listed from the first step on that they do with Sam.</p>
        }
        @if (it.learners.length) {
          <p class="none">One line is one browser, with all the names that were used there. Somebody with another browser or another device is a line of their own.</p>
        }
      </section>
    } @else if (!failed()) {
      <mat-spinner diameter="36"></mat-spinner>
    }
  `,
  styleUrls: ['../manage.scss', '../stats.scss'],
  styles: `
    .stops { display: flex; flex-wrap: wrap; gap: 2px var(--space-3); }
    .stops b { color: var(--text); }
    .where { color: var(--text); font-weight: 600; }
    .also { margin-left: 8px; color: var(--text-muted); font-size: 13px; font-weight: 400; }
    .dot { display: inline-block; width: 10px; height: 10px; margin-right: 8px; border-radius: 50%; background: var(--success); }
  `,
})
export class SamPartComponent implements OnInit, OnDestroy {
  private stats = inject(OwnerStatsService);
  private dialog = inject(MatDialog);
  readonly all = signal<LearnerStats | null>(null);
  readonly failed = signal<string | null>(null);
  readonly busy = signal(false);
  readonly here = computed(() => new Set(this.all()?.here.map(who => who.id)));
  readonly known = computed(() => new Map(this.all()?.learners.map(one => [one.id, one])));
  readonly stops = computed(() => stops(this.all()?.learners ?? []));
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  readonly noName = 'No name yet';
  readonly words = chapterWords;
  readonly also = alsoWords;
  readonly furthest = furthest;
  readonly stuckAt = stepWords;
  readonly finished = finishedWords;
  readonly when = (at: number) => whenText(at * 1000);
  readonly lasts = (since: number) => lasting(Math.max(0, Date.now() / 1000 - since));

  ngOnInit() {
    void this.look();
  }

  ngOnDestroy() {
    this.gone = true;
    clearTimeout(this.timer);
  }

  /** Again and again while somebody looks at it. */
  private async look() {
    if (!document.hidden) {
      try {
        this.all.set(await this.stats.learners());
        this.failed.set(null);
      } catch (problem: any) {
        this.failed.set(problem?.message ?? String(problem));
      }
    }
    if (!this.gone) this.timer = setTimeout(() => this.look(), EVERY);
  }

  async remove(one: Learner) {
    const sure = await AskComponent.ask(this.dialog, {
      title: `Delete ${one.name ? `“${one.name}”` : 'this person'}?`, yes: 'Delete',
      text: 'The name and how far they came are gone from the server for good. They are listed again only when they go on learning.',
    });
    if (!sure) return;
    this.busy.set(true);
    let problem: string | null = null;
    try {
      await this.stats.deleteLearner(one.id);
    } catch (e: any) {
      problem = e?.message ?? String(e);
    }
    clearTimeout(this.timer);
    await this.look();
    if (problem) this.failed.set(problem);
    this.busy.set(false);
  }
}
