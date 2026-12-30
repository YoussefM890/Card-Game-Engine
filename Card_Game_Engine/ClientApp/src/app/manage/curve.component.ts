import {Component, computed, ElementRef, inject, input, linkedSignal, OnDestroy, OnInit, signal} from '@angular/core';
import {roundTop} from '../shared/functions/stats-words';

export interface Line {
  name: string;
  /** The name for one of them. */
  one: string;
  points: { at: number, value: number }[];
}

const HEIGHT = 230, LEFT = 34, RIGHT = 14, TOP = 12, BOTTOM = 26;

/**
 * v0.62: one or two lines over time, on one scale. A stretch without numbers (the server was off, or nothing was counted yet) stays open.
 * Pointing at it (or the arrow keys) says what it was then.
 */
@Component({
  selector: 'app-curve',
  template: `
    <div class="legend">
      @for (line of lines(); track line.name; let i = $index) {
        <span><i [style.background]="color(i)"></i>{{ line.name }}</span>
      }
      <span class="said" role="status">{{ said() }}</span>
    </div>
    <svg (blur)="index.set(null)" (keydown)="key($event)" (pointerdown)="point($event)" (pointerleave)="index.set(null)" (pointermove)="point($event)"
         [attr.aria-label]="summary()" [attr.height]="height" [attr.viewBox]="'0 0 ' + width() + ' ' + height" role="img" tabindex="0" width="100%">
      @for (tick of ticks(); track tick.value) {
        <line [attr.x1]="left" [attr.x2]="width() - right" [attr.y1]="tick.y" [attr.y2]="tick.y" class="grid"/>
        <text [attr.x]="left - 8" [attr.y]="tick.y + 4" text-anchor="end">{{ tick.value }}</text>
      }
      @for (time of times(); track time.x) {
        <text [attr.x]="time.x" [attr.y]="height - 6" text-anchor="middle">{{ time.name }}</text>
      }
      @for (line of paths(); track $index; let i = $index) {
        <path [attr.d]="line" [style.stroke]="color(i)" class="line"/>
      }
      @if (at(); as here) {
        <line [attr.x1]="here.x" [attr.x2]="here.x" [attr.y1]="top" [attr.y2]="height - bottom" class="here"/>
        @for (dot of here.dots; track $index; let i = $index) {
          <circle [attr.cx]="here.x" [attr.cy]="dot" [style.fill]="color(i)" class="dot" r="4.5"/>
        }
      }
    </svg>
    @if (!lines()[0]?.points?.length) {
      <p class="empty">Nothing was counted in this time.</p>
    }
  `,
  styles: `
    :host { display: block; position: relative; padding: 12px 6px 4px; border-radius: 18px; background: var(--surface-1); }
    svg { display: block; touch-action: pan-y; outline: none; border-radius: 12px; }
    svg:focus-visible { box-shadow: 0 0 0 2px var(--focus-ring); }
    text { fill: var(--text-muted); font-size: 11.5px; font-variant-numeric: tabular-nums; }
    .grid { stroke: var(--border); stroke-width: 1; }
    .line { fill: none; stroke-width: 2; stroke-linejoin: round; stroke-linecap: round; }
    .here { stroke: var(--text-muted); stroke-width: 1; }
    .dot { stroke: var(--surface-1); stroke-width: 2; }
    .legend { display: flex; flex-wrap: wrap; gap: 4px 16px; min-height: 22px; padding: 0 12px 6px; font-size: 13px; color: var(--text-muted); }
    .legend i { display: inline-block; width: 14px; height: 3px; margin-right: 6px; border-radius: 2px; vertical-align: middle; }
    .said { flex: 1; color: var(--text); text-align: right; }
    .empty { position: absolute; inset: 45% 0 auto; margin: 0; color: var(--text-muted); font-size: 14px; text-align: center; }
  `,
})
export class CurveComponent implements OnInit, OnDestroy {
  readonly lines = input.required<Line[]>();
  readonly from = input.required<number>();
  readonly to = input.required<number>();
  /** How many seconds one point stands for. */
  readonly step = input.required<number>();
  readonly height = HEIGHT;
  readonly left = LEFT;
  readonly right = RIGHT;
  readonly top = TOP;
  readonly bottom = BOTTOM;
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly width = signal(800);
  /** Which point is pointed at. (Other lines: none any more.) */
  readonly index = linkedSignal<Line[], number | null>({source: this.lines, computation: () => null});
  readonly at = computed(() => {
    const index = this.index(), points = this.lines()[0]?.points;
    return index === null || !points?.[index] ? null : {x: this.x(points[index].at), index, dots: this.lines().map(l => this.y(l.points[index].value))};
  });
  private sizes?: ResizeObserver;

  ngOnInit() {
    this.sizes = new ResizeObserver(([entry]) => this.width.set(Math.max(240, Math.round(entry.contentRect.width))));
    this.sizes.observe(this.host.nativeElement);
  }

  ngOnDestroy() {
    this.sizes?.disconnect();
  }

  color(i: number): string {
    return `var(--chart-${i + 1})`;
  }

  private readonly most = computed(() => roundTop(Math.max(0, ...this.lines().flatMap(l => l.points.map(p => p.value)))));

  private x(at: number): number {
    return LEFT + (at - this.from()) / (this.to() - this.from()) * (this.width() - LEFT - RIGHT);
  }

  private y(value: number): number {
    return HEIGHT - BOTTOM - value / this.most() * (HEIGHT - TOP - BOTTOM);
  }

  readonly ticks = computed(() => [0, 1, 2, 3, 4].map(i => i * this.most() / 4).map(value => ({value, y: this.y(value)})));

  readonly paths = computed(() => this.lines().map(line => line.points.map((p, i) => {
    const joined = i > 0 && p.at - line.points[i - 1].at <= this.step() * 1.5;
    // (one point alone would draw nothing)
    return `${joined ? 'L' : 'M'}${this.x(p.at).toFixed(1)} ${this.y(p.value).toFixed(1)}${joined ? '' : 'h0.1'}`;
  }).join('')));

  readonly times = computed(() => {
    const [from, to] = [this.from() * 1000, this.to() * 1000];
    const days = (to - from) / 86_400_000;
    const many = Math.max(2, Math.floor((this.width() - LEFT - RIGHT) / (days <= 1 ? 90 : 110)));
    const found: { x: number, name: string }[] = [];
    const start = new Date(from);
    if (days <= 1) {
      const hours = [1, 2, 3, 4, 6, 8, 12].find(h => 24 / h <= many) ?? 12;
      const at = new Date(start.getFullYear(), start.getMonth(), start.getDate());
      for (; at.getTime() < to; at.setHours(at.getHours() + hours)) if (at.getTime() > from) found.push({x: this.x(at.getTime() / 1000), name: `${at.getHours()}:00`});
    } else if (days <= 31) {
      const each = Math.max(1, Math.ceil(days / many));
      const at = new Date(start.getFullYear(), start.getMonth(), start.getDate() + 1);
      for (; at.getTime() < to; at.setDate(at.getDate() + each)) found.push({x: this.x(at.getTime() / 1000), name: `${at.getDate()} ${at.toLocaleString('en', {month: 'short'})}`});
    } else {
      const each = Math.max(1, Math.ceil(12 / many));
      const at = new Date(start.getFullYear(), start.getMonth() + 1, 1);
      for (; at.getTime() < to; at.setMonth(at.getMonth() + each)) found.push({x: this.x(at.getTime() / 1000), name: at.toLocaleString('en', {month: 'short'})});
    }
    return found.filter(t => t.x > LEFT + 14 && t.x < this.width() - RIGHT - 14);
  });

  readonly summary = computed(() => this.lines().map(l => `${l.name}: at most ${Math.max(0, ...l.points.map(p => p.value))} at once`).join(', '));

  readonly said = computed(() => {
    const here = this.at();
    const points = this.lines()[0]?.points;
    if (!here || !points?.[here.index]) return '';
    const when = new Date(points[here.index].at * 1000);
    const day = when.toLocaleDateString('en', {weekday: 'short', day: 'numeric', month: 'short'});
    const time = this.step() >= 86400 ? '' : ` ${when.getHours()}:${String(when.getMinutes()).padStart(2, '0')}`;
    return `${day}${time} · ${this.lines().map(l => {
      const value = l.points[here.index].value;
      return `${value} ${(value === 1 ? l.one : l.name).toLowerCase()}`;
    }).join(' · ')}`;
  });

  point(event: PointerEvent) {
    const points = this.lines()[0]?.points;
    if (!points?.length) return;
    const box = (event.currentTarget as SVGElement).getBoundingClientRect();
    const x = (event.clientX - box.left) / box.width * this.width();
    let nearest = 0;
    points.forEach((p, i) => { if (Math.abs(this.x(p.at) - x) < Math.abs(this.x(points[nearest].at) - x)) nearest = i; });
    this.index.set(nearest);
  }

  key(event: KeyboardEvent) {
    const way = {ArrowLeft: -1, ArrowRight: 1}[event.key];
    const last = (this.lines()[0]?.points.length ?? 0) - 1;
    if (!way || last < 0) return;
    event.preventDefault();
    this.index.set(Math.min(last, Math.max(0, (this.at()?.index ?? last) + way)));
  }
}
