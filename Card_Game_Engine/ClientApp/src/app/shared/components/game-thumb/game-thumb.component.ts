import {Component, computed, effect, input, OnDestroy, signal} from '@angular/core';
import {TABLES, THEMES, DEFAULT_THEME} from "../../services/theme.service";
import {cellAreas} from "../../functions/cell-areas";

interface Slot {
  x: number;
  y: number;
  w: number;
  h: number;
  labelled: boolean;
  pile: boolean;
}

/**
 * A game's picture on a game card (library, My games). Shows the screenshots taken while it was played, flipping
 * through them while the pointer is over the card; a game never played gets a drawing of its board instead (table
 * colour, cells, the starting pile), made from the game itself.
 */
@Component({
  selector: 'app-game-thumb',
  template: `
    <div class="thumb" [class]="'table-' + table()" [class.has-pictures]="urls().length > 0" [class.flippable]="urls().length > 1"
         (pointerenter)="onPointerEnter($event)" (pointerleave)="onPointerLeave($event)" (click)="next()">
      @if (urls().length) {
        @for (url of urls(); track url; let i = $index) {
          <img [src]="url" [class.shown]="i === shown()" alt="" draggable="false">
        }
        @if (urls().length > 1) {
          <div class="dots">
            @for (url of urls(); track url; let i = $index) {
              <span [class.on]="i === shown()"></span>
            }
          </div>
        }
      } @else {
        <svg [attr.viewBox]="viewBox()" preserveAspectRatio="xMidYMid meet" class="board">
          @for (slot of slots(); track $index) {
            <rect [attr.x]="slot.x" [attr.y]="slot.y" [attr.width]="slot.w" [attr.height]="slot.h" rx="1.4"
                  [class.labelled]="slot.labelled"></rect>
            @if (slot.pile) {
              <rect [attr.x]="slot.x + 1.2" [attr.y]="slot.y - 0.6" width="10" height="14" rx="1.4" class="back"></rect>
              <rect [attr.x]="slot.x + 0.6" [attr.y]="slot.y - 0.3" width="10" height="14" rx="1.4" class="back"></rect>
              <rect [attr.x]="slot.x" [attr.y]="slot.y" width="10" height="14" rx="1.4" class="back"></rect>
            }
          }
        </svg>
      }
    </div>
  `,
  styles: [`
    :host { display: block; }
    .thumb {
      position: relative;
      aspect-ratio: 7 / 5;
      overflow: hidden;
      background: var(--table-surface, #1d5a3b);
      border-radius: inherit;
    }
    .thumb.has-pictures { background: var(--surface-2, #161616); }
    .thumb.flippable { cursor: pointer; }
    img {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      object-fit: contain; /* the whole table, whatever shape the screen gave it */
      opacity: 0;
      transition: opacity 300ms ease;
    }
    img.shown { opacity: 1; }
    .dots {
      position: absolute;
      bottom: 6px;
      left: 0;
      right: 0;
      display: flex;
      justify-content: center;
      gap: 4px;
    }
    .dots span {
      width: 5px;
      height: 5px;
      border-radius: 50%;
      background: rgba(255, 255, 255, 0.45);
    }
    .dots span.on { background: #fff; }
    .board {
      position: absolute;
      inset: 8% 6%;
      width: 88%;
      height: 84%;
    }
    .board rect {
      fill: var(--table-slot, rgba(255, 255, 255, 0.07));
      stroke: var(--table-slot-border, rgba(255, 255, 255, 0.16));
      stroke-width: 0.35;
    }
    .board rect.labelled { stroke: var(--table-ink-muted, rgba(255, 255, 255, 0.5)); }
    .board rect.back {
      fill: #7a1f2b;
      stroke: #f4e6c8;
      stroke-width: 0.5;
    }
  `]
})
export class GameThumbComponent implements OnDestroy {
  /** Screenshots: URLs, or Blobs from My games. */
  readonly pictures = input<(string | Blob)[]>([]);
  /** The game, for the drawing when there are no pictures. */
  readonly game = input<any>(null);

  readonly shown = signal(0);
  private timer?: ReturnType<typeof setInterval>;
  private objectUrls: string[] = [];
  private lastPictures: (string | Blob)[] = [];

  readonly urls = signal<string[]>([]);

  constructor() {
    // Blobs become object URLs, freed when the pictures change or the card goes away. A parent may hand over a
    // new array with the same pictures on every check: only a real change starts again from the first one.
    effect(() => {
      const pictures = this.pictures();
      if (pictures.length === this.lastPictures.length && pictures.every((p, i) => p === this.lastPictures[i])) return;
      this.lastPictures = pictures;
      this.revoke();
      this.urls.set(pictures.map(p => {
        if (typeof p === 'string') return p;
        const url = URL.createObjectURL(p);
        this.objectUrls.push(url);
        return url;
      }));
      this.shown.set(0);
    });
  }

  readonly table = computed(() => {
    const appearance = this.game()?.appearance ?? {};
    const theme = THEMES.find(t => t.id === appearance.theme) ?? THEMES.find(t => t.id === DEFAULT_THEME)!;
    return TABLES.some(t => t.id === appearance.table) ? appearance.table : theme.table;
  });

  private readonly size = computed(() => ({
    w: Math.max(1, Number(this.game()?.width) || 9),
    h: Math.max(1, Number(this.game()?.height) || 5),
  }));

  readonly viewBox = computed(() => {
    const {w, h} = this.size();
    return `-1 -1 ${w * 12} ${h * 16}`;
  });

  readonly slots = computed<Slot[]>(() => {
    const {w, h} = this.size();
    const grid = this.game()?.grid ?? {};
    const start = Number(this.game()?.startingPosition ?? 0);
    const slots: Slot[] = [];
    // A merged cell is one bigger slot; the squares it covers aren't drawn.
    const {areas, covered} = cellAreas(grid, w, h);
    for (let i = 0; i < w * h; i++) {
      if (covered.has(i)) continue;
      const area = areas.get(i);
      slots.push({
        x: (i % w) * 12,
        y: Math.floor(i / w) * 16,
        w: area ? area.cols * 12 - 2 : 10,
        h: area ? area.rows * 16 - 2 : 14,
        labelled: !!grid[i]?.label,
        pile: i === start,
      });
    }
    return slots;
  });

  onPointerEnter(event: PointerEvent) {
    if (event.pointerType === 'mouse') this.startFlipping();
  }

  onPointerLeave(event: PointerEvent) {
    if (event.pointerType === 'mouse') this.stopFlipping();
  }

  /** One step to the next picture (a tap or click). */
  next() {
    if (this.urls().length < 2) return;
    clearInterval(this.timer);
    this.timer = undefined;
    this.shown.set((this.shown() + 1) % this.urls().length);
  }

  startFlipping() {
    if (this.urls().length < 2) return;
    this.stopFlipping();
    this.shown.set((this.shown() + 1) % this.urls().length);
    this.timer = setInterval(() => this.shown.set((this.shown() + 1) % this.urls().length), 900);
  }

  stopFlipping() {
    clearInterval(this.timer);
    this.timer = undefined;
    this.shown.set(0);
  }

  ngOnDestroy() {
    this.stopFlipping();
    this.revoke();
  }

  private revoke() {
    this.objectUrls.forEach(u => URL.revokeObjectURL(u));
    this.objectUrls = [];
  }
}
