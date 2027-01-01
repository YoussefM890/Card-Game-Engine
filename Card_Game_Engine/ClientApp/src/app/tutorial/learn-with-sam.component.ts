import {ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal} from '@angular/core';
import {ChapterCardsComponent} from './chapter-cards.component';
import {NoPracticeRoom, SignalRService} from '../shared/services/signalr.service';
import {CHAPTERS, nextChapter} from './chapters';
import {HOME} from './sam-says';
import {SamComponent} from './sam.component';
import {tellsHim} from './told';
import {TutorialService} from './tutorial.service';

/** The builder needs a computer: a mouse and a screen this wide. */
const COMPUTER = '(min-width: 1000px) and (min-height: 560px) and (any-pointer: fine)';

/** v0.63: the tutorial on the first page. A phone only says that it needs a computer. */
@Component({
  selector: 'app-learn-with-sam',
  imports: [SamComponent, ChapterCardsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section aria-labelledby="learn-title" class="learn">
      <app-sam [mood]="opening() ? 'laugh' : 'smile'" class="face"/>
      <div class="words">
        <h2 id="learn-title">{{ says.title }}</h2>
        <p aria-live="polite">{{ computer() ? words() : says.phone }}</p>
        @if (computer()) { <p class="seen">{{ says.seen }} <a href="what-we-keep" target="_blank">{{ says.whatWeKeep }}</a></p> }
      </div>
      @if (computer()) {
        @if (next(); as n) {
          <button (click)="start(n.key)" [disabled]="opening()" class="start" type="button">{{ gone() ? says.anew : finished().size ? says.next : says.start }}</button>
        }
        <app-chapter-cards (picked)="start($event)" [finished]="finished()" [waiting]="opening()" class="cards"/>
      }
    </section>`,
  styles: `
    .learn {
      display: grid; grid-template-columns: auto 1fr auto; align-items: center; gap: 14px 18px; margin: 18px 0; padding: 16px 20px;
      border: 1px solid var(--border); border-radius: 16px; background: var(--surface-1);
    }
    .face { width: 46px; }
    h2 { margin: 0; font: 600 20px/1.25 var(--font-display, serif); color: var(--text); }
    p { margin: 2px 0 0; color: var(--text-muted); }
    .seen { font-size: 13px; }
    .seen a { color: inherit; }
    .cards { grid-column: 1 / -1; }
    .start {
      padding: 10px 26px; border: 0; border-radius: var(--radius-control, 20px); background: var(--accent); color: var(--accent-contrast);
      font: 600 15px var(--font-body, sans-serif); cursor: pointer;
    }
    .start:disabled { opacity: .6; }
    .start:focus-visible { outline: 3px solid var(--focus-ring); outline-offset: 2px; }`,
})
export class LearnWithSamComponent {
  private readonly tutorial = inject(TutorialService);
  protected readonly says = HOME;
  protected readonly finished = this.tutorial.finished;
  private readonly room = inject(SignalRService);
  /** The chapter he was in, when its room is gone. */
  protected readonly gone = computed(() => this.room.practiceGone() ? CHAPTERS.find(it => it.key === this.tutorial.lesson()?.chapter) ?? null : null);
  protected readonly next = computed(() => this.gone() ?? nextChapter(this.finished()));
  /** Why no table came when he pressed. */
  private readonly noTable = signal<NoPracticeRoom['why'] | null>(null);
  protected readonly words = computed(() => {
    const next = this.next(), why = this.noTable();
    if (why) return HOME[why];
    if (!this.gone() && !this.finished().size) return HOME.begin;
    return next ? (this.gone() ? HOME.gone : HOME.goOn).replace('{chapter}', '' + next.id).replace('{title}', next.title) : HOME.waiting;
  });
  protected readonly opening = signal(false);

  private readonly screen = window.matchMedia(COMPUTER);
  protected readonly computer = signal(this.screen.matches);

  constructor() {
    const look = () => this.computer.set(this.screen.matches);
    this.screen.addEventListener('change', look);
    inject(DestroyRef).onDestroy(() => this.screen.removeEventListener('change', look));
  }

  protected async start(chapter: string) {
    tellsHim(); // (the line stands beside what he pressed)
    this.opening.set(true);
    this.noTable.set(null);
    // (when no room comes, he says why; the button then works again)
    setTimeout(() => this.opening.set(false), 5000);
    try { await this.tutorial.start(chapter); } catch (e) {
      this.opening.set(false);
      this.noTable.set(e instanceof NoPracticeRoom ? e.why : 'closed');
    }
  }
}
