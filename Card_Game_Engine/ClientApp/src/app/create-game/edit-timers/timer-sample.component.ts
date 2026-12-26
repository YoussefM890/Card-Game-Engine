import {Component, DestroyRef, ElementRef, effect, inject, input, untracked, viewChild} from '@angular/core';
import {TIMER_SIZES, drawTimer, inItsLastSeconds, timerLook} from '../../shared/table-value/draw-timer';
import {TimerDefinition, USUAL_LAST} from '../../shared/table-value/timers';
import {ThemeService} from '../../shared/services/theme.service';

/** How long the seconds before the last ones take in the preview, and how long the end stays (ms). */
const FIRST = 3000, END = 1200;

let samples = 0;

/**
 * v0.60: a timer as the table will draw it, on the Timers page: standing still for a list of looks, or playing (its long
 * part quickly, its last seconds as they are), again and again.
 */
@Component({
  selector: 'app-timer-sample',
  template: `<svg #picture aria-hidden="true"></svg>`,
  styleUrl: '../../play-game/table-clocks/clock-face.component.scss',
})
export class TimerSampleComponent {
  readonly timer = input.required<TimerDefinition>();
  /** How long it runs (seconds). */
  readonly length = input(30);
  readonly w = input(150);
  readonly h = input(110);
  /** How many times that room it may be. */
  readonly most = input(TIMER_SIZES.most);
  readonly plays = input(false);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly picture = viewChild.required<ElementRef<SVGSVGElement>>('picture');
  private readonly still = inject(ThemeService).still;
  private readonly id = 'timer-sample-' + ++samples;
  private started = performance.now();
  private frame = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => cancelAnimationFrame(this.frame));
    effect(() => {
      // (its settings are written into the same timer: read as text, so each change is seen)
      this.look();
      this.w();
      this.h();
      this.most();
      const plays = this.plays() && !this.still;
      untracked(() => {
        cancelAnimationFrame(this.frame);
        if (plays) this.play();
        else this.draw(this.length() * 0.62);
      });
    });
  }

  /** Changes whenever something of the timer does. */
  readonly look = input('');

  private play() {
    const length = this.length(), last = Math.min(length, this.timer().last ?? USUAL_LAST), first = length > last ? FIRST : 0;
    const t = (performance.now() - this.started) % (first + last * 1000 + END);
    this.draw(t < first ? length - (length - last) * t / first : Math.max(0, last - (t - first) / 1000));
    this.frame = requestAnimationFrame(() => this.play());
  }

  private draw(left: number) {
    const timer = this.timer();
    drawTimer(this.picture().nativeElement, timerLook(timer), timer, left, this.length(), {w: this.w(), h: this.h()}, this.id, {most: this.most()});
    this.host.nativeElement.classList.toggle('last', this.plays() && inItsLastSeconds(timer, left) && left > 0 && timer.lastPulse !== false);
  }
}
