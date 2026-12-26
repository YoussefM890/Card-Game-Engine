import {Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, input, untracked, viewChild} from '@angular/core';
import {TIMER_ROOMS, TimerRoom, drawTimer, inItsLastSeconds, timerLook} from "../../shared/table-value/draw-timer";
import {leftOf} from "../../shared/table-value/timers";
import {TableClock, TableClocksService} from "./table-clocks.service";

/** What the name beside a clock takes (px; .clock-label with its gap). */
const LABEL = 96;

let faces = 0;

/**
 * v0.60: one started timer in its look, as big as the room it is given. It draws itself (outside Angular, a few times a
 * second); its last seconds have a color of their own and pulse, and it is pale while its time stands still.
 */
@Component({
  selector: 'app-clock-face',
  template: `<svg #picture aria-hidden="true"></svg>@if (label()) {<span class="clock-label">{{ label() }}</span>}`,
  host: {role: 'timer', '[attr.aria-label]': 'clock().view.name', '[attr.title]': 'clock().view.name', '[class.pale]': 'pale()'},
  styleUrl: './clock-face.component.scss',
})
export class ClockFaceComponent {
  readonly clock = input.required<TableClock>();
  /** Where it stands: how much room there is, and how big it may get there. */
  readonly in = input<TimerRoom>('bar');
  /** The room as the table measured it (px, at size 1), and what is there in all. */
  readonly room = input<{ w: number, h: number } | null>(null);
  readonly limit = input<{ w: number, h: number } | null>(null);
  /** Whose it is, written beside it where that can't be seen from its place. */
  readonly label = input('');
  /** Written downward, as the names beside a side seat are. */
  readonly turned = input(false);

  private readonly clocks = inject(TableClocksService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly picture = viewChild.required<ElementRef<SVGSVGElement>>('picture');
  private readonly id = 'clock-' + ++faces;
  private readonly show = computed(() => timerLook(this.clock().view.timer));
  /** Paused, or the whole game's time stands still (not the moment while cards move). */
  readonly pale = computed(() => !this.clock().clock.runs || this.clock().clock.startsIn === null);

  constructor() {
    const destroyed = inject(DestroyRef);
    afterNextRender(() => destroyed.onDestroy(this.clocks.watch(now => this.draw(now))));
    effect(() => {
      this.clock();
      this.show();
      this.in();
      this.room();
      this.limit();
      this.label();
      this.turned();
      untracked(() => this.draw(Date.now()));
    });
  }

  private draw(now: number) {
    const {clock, since, view: {timer}} = this.clock();
    const left = leftOf(clock, since, now) / 1000, length = clock.length / 1000;
    const usual = TIMER_ROOMS[this.in()], limit = this.limit();
    drawTimer(this.picture().nativeElement, this.show(), timer, left, length, this.room() ?? usual, this.id,
      {turned: this.turned(), most: usual.most, limit: limit && {w: limit.w - (this.label() ? LABEL : 0), h: limit.h}});
    this.host.nativeElement.classList.toggle('last', inItsLastSeconds(timer, left) && clock.runs && left > 0 && timer.lastPulse !== false);
  }
}
