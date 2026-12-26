import {Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, signal} from '@angular/core';
import {TIMER_ROOMS, TimerRoom, sizeOf, timerBox} from '../../shared/table-value/draw-timer';
import {TimerDefinition} from '../../shared/table-value/timers';
import {TimerSampleComponent} from './timer-sample.component';

/** A card of a usual table on a laptop, the space beside it (px), and how much closer than that the preview may come. */
const CARD = {w: 72, h: 96}, GAP = 16, CLOSEST = 1.5;
/** So much bigger a timer gets while it beats (clock-face's last-seconds). */
const BEAT = 1.14;

/**
 * v0.60: the timer of the Timers page beside a card, both as big to each other as on the table where it stands. The bigger
 * it gets, the farther away one looks from: it grows, the card gets smaller, and all of it stays inside at every size.
 */
@Component({
  selector: 'app-timer-stage',
  imports: [TimerSampleComponent],
  template: `
    <span [style.height.px]="card.h * zoom()" [style.width.px]="card.w * zoom()" aria-hidden="true" class="card"></span>
    <app-timer-sample [h]="room().h * zoom()" [length]="length()" [look]="look()" [most]="room().most" [plays]="true" [timer]="timer()" [w]="room().w * zoom()"></app-timer-sample>
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      justify-content: center;
      box-sizing: border-box;
      width: 100%;
      height: 100%;
      padding: 14px;
    }

    .card {
      flex: none;
      box-sizing: border-box;
      border: 1px solid rgba(255, 255, 255, 0.55);
      border-radius: 8%;
      background: repeating-linear-gradient(45deg, rgba(255, 255, 255, 0.16) 0 3px, transparent 3px 7px), #6d3b52;
    }
  `,
  host: {'[style.gap.px]': 'between()'},
})
export class TimerStageComponent {
  readonly timer = input.required<TimerDefinition>();
  readonly length = input(30);
  /** Changes whenever something of the timer does. */
  readonly look = input('');
  readonly in = input<TimerRoom>('bar');

  readonly card = CARD;
  readonly room = computed(() => TIMER_ROOMS[this.in()]);
  /** The room of the stage itself (px). */
  private readonly stage = signal({w: 180, h: 140});

  /** How big it is on the table at size 1. */
  private readonly box = computed(() => {
    this.look(); // (its settings are written into the same timer)
    return timerBox(this.timer(), this.length(), this.room());
  }, {equal: () => false});

  readonly zoom = computed(() => {
    const {most} = this.room(), box = this.box(), stage = this.stage();
    const fits = (size: number) => Math.min(CLOSEST, stage.w / (CARD.w + GAP + box.w * size * BEAT), stage.h / Math.max(CARD.h, box.h * size * BEAT));
    // Half of the growth is the timer's, half the card's: at its biggest it just fits
    const size = sizeOf(this.timer(), most);
    return Math.min(fits(size), fits(most) * Math.sqrt(most / size));
  });

  /** Between the card and the timer: also when it beats it doesn't touch the card. */
  readonly between = computed(() => this.zoom() * (GAP + this.box().w * sizeOf(this.timer(), this.room().most) * (BEAT - 1) / 2));

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement, destroyed = inject(DestroyRef);
    afterNextRender(() => {
      const watch = new ResizeObserver(([{contentRect: {width: w, height: h}}]) => w && h && this.stage.set({w, h}));
      watch.observe(host);
      destroyed.onDestroy(() => watch.disconnect());
    });
  }
}
