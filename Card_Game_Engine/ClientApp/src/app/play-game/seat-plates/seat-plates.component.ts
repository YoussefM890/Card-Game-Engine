import {Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, input, signal} from '@angular/core';
import {Game} from "../namespace/classes/game";
import {GridItem} from "../namespace/classes/grid-item";
import {plateNames} from "../../_reusable-components/grid/cell-names";
import {VariableScopeEnum} from "../../create-game/namespace/classes/variable";

/** Where a plate stands, relative to its player's cells: the outer side of the table. */
type Side = 'above' | 'below' | 'left' | 'right';

interface Plate {
  playerId: number;
  text: string;
  score: string | null;
  title: string;
  mine: boolean;
  acting: boolean;
  side: Side;
  cellIds: number[];
}

interface Spot {
  x: number;
  y: number;
  span: number;
}

/** A plate keeps this far from its cells (the cards of a fan reach a little past them). */
const GAP = 5, GAP_SIDE = 8;

/**
 * v0.42: a plate per player, at that player's side of the table, in place of the name of their hand ("North hand"
 * becomes "Lina 12"): who it is ("You", a person, a "Bot"), the game's main score for them, and an accent glow while
 * they can act (the server says who: `actingPlayerIds`; when everybody can act, nobody glows). A hand's plate stands
 * on the strip the cell's name would have used (cell-names.ts), found from where the player's cells are drawn. A game
 * with no hands that belong to one player shows none. It lies over the board's wrap and never takes a click.
 */
@Component({
  selector: 'app-seat-plates',
  templateUrl: './seat-plates.component.html',
  styleUrl: './seat-plates.component.scss',
})
export class SeatPlatesComponent {
  readonly game = input<Game | null>(null);
  readonly grid = input<GridItem[]>([]);
  readonly rows = input(0);
  readonly cols = input(0);
  /** The seat this viewer holds (their plate says "You"). */
  readonly mySeat = input<number | null>(null);
  /** Changes when the board's size may have changed: the plates are placed again. */
  readonly layoutKey = input<unknown>(null);

  private host = inject(ElementRef<HTMLElement>);
  private destroyRef = inject(DestroyRef);
  private spots = signal(new Map<number, Spot>());

  /** The plates this table shows: one per player who owns a hand, in the order the cells come. */
  readonly plates = computed<Plate[]>(() => {
    const game = this.game();
    if (!game?.started || !this.rows() || !this.cols()) return [];
    const acting = new Set(game.actingPlayerIds ?? []);
    // Nobody glows when everybody may act (a game without turns)
    const glow = acting.size > 0 && acting.size < (game.players?.length ?? 0);
    const seen = new Set<number>();
    const out: Plate[] = [];
    for (const name of plateNames(this.grid(), this.rows(), this.cols())) {
      if (name.owner === undefined || seen.has(name.owner)) continue;
      seen.add(name.owner);
      const player = game.players?.find(p => p.id === name.owner);
      const mine = name.owner === this.mySeat();
      const person = game.userAssignments?.find(a => a.playerId === name.owner);
      const bot = !!game.botPlayerIds?.includes(name.owner);
      const role = player?.role ?? name.text;
      const score = (game.variables ?? []).find(v => v.scope === VariableScopeEnum.Player && v.ownerId === name.owner);
      out.push({
        playerId: name.owner,
        // A person's name also when a bot helps on that seat (as the lobby's seat card says it)
        text: mine ? 'You' : person ? person.userName : bot ? `Bot ${role}` : role,
        score: score ? score.display : null,
        title: `${name.text}: ${role}${score ? ` · ${score.name} ${score.display}` : ''}`,
        mine,
        acting: glow && acting.has(name.owner),
        side: name.place as Side,
        cellIds: name.cellIds ?? [],
      });
    }
    return out;
  });

  constructor() {
    effect(() => {
      this.plates();
      this.layoutKey();
      this.rows(); this.cols();
      requestAnimationFrame(() => this.measure());
    });
    afterNextRender(() => {
      const wrap = this.host.nativeElement.parentElement as HTMLElement | null;
      if (!wrap || typeof ResizeObserver === 'undefined') return;
      const watch = new ResizeObserver(() => this.measure());
      watch.observe(wrap);
      const board = wrap.querySelector('.grid-container');
      if (board) watch.observe(board);
      this.destroyRef.onDestroy(() => {
        watch.disconnect();
        ((this.host.nativeElement as HTMLElement).closest('.play-table') as HTMLElement | null)?.style.removeProperty('--top-plate-bottom');
      });
    });
  }

  /** Where each plate stands, in px from the host's top-left corner. */
  private measure() {
    const host = this.host.nativeElement as HTMLElement;
    const wrap = host.parentElement;
    if (!wrap) return;
    const origin = host.getBoundingClientRect();
    const next = new Map<number, Spot>();
    this.handBottoms.clear();
    for (const plate of this.plates()) {
      let left = Infinity, top = Infinity, right = -Infinity, bottom = -Infinity;
      for (const id of plate.cellIds) {
        const cell = wrap.querySelector(`.grid-item[data-cell-id="${id}"]`);
        if (!cell) continue;
        // The cell and its cards: a fan or a bigger hand reaches past the cell's square
        for (const r of [cell, ...Array.from(cell.querySelectorAll('app-card'))].map(e => e.getBoundingClientRect())) {
          left = Math.min(left, r.left); top = Math.min(top, r.top);
          right = Math.max(right, r.right); bottom = Math.max(bottom, r.bottom);
        }
      }
      if (left === Infinity) continue;
      this.handBottoms.set(plate.playerId, bottom);
      const across = plate.side === 'above' || plate.side === 'below';
      const x = plate.side === 'left' ? left - GAP_SIDE : plate.side === 'right' ? right + GAP_SIDE : (left + right) / 2;
      let y = plate.side === 'above' ? top - GAP : plate.side === 'below' ? bottom + GAP : (top + bottom) / 2;
      if (plate.side === 'below') {
        // Never down into the buttons' row: at most the strip the table keeps under its board (a fan's cards hang lower)
        const strip = parseFloat(wrap.style.getPropertyValue('--strip-bottom')) || 0;
        const lowest = wrap.getBoundingClientRect().bottom - parseFloat(getComputedStyle(wrap).paddingBottom) + strip - 24;
        y = Math.min(y, lowest);
      }
      next.set(plate.playerId, {x: x - origin.left, y: y - origin.top, span: across ? right - left : bottom - top});
    }
    const now = this.spots();
    const same = next.size === now.size && [...next].every(([id, s]) => {
      const o = now.get(id);
      return !!o && Math.abs(o.x - s.x) < 0.5 && Math.abs(o.y - s.y) < 0.5 && Math.abs(o.span - s.span) < 0.5;
    });
    if (!same) this.spots.set(next);
    // The plates have their places now (or move): the top plate's bottom edge is told to the table
    requestAnimationFrame(() => this.publishTopPlate());
  }

  /** Where each player's cells and cards end (viewport px), from the last measure. */
  private readonly handBottoms = new Map<number, number>();

  /**
   * The bottom edge of the top player's seat (the plate and the cards under it), in px from the table's top (0
   * without one), as `--top-plate-bottom` on the `.play-table`: the toasts line up under it, so they cover neither
   * that player's name nor their cards (PO, 2026-12-11). A hand that reaches far down the table (over 40% of it)
   * would push the toasts into the middle: then only the plate is kept free.
   */
  private publishTopPlate() {
    const host = this.host.nativeElement as HTMLElement;
    const table = host.closest('.play-table') as HTMLElement | null;
    if (!table) return;
    const area = table.getBoundingClientRect();
    let bottom = 0;
    for (const el of Array.from(host.querySelectorAll<HTMLElement>('.plate.above'))) {
      const r = el.getBoundingClientRect();
      // Only a plate in the upper part of the table: an "above" plate of a lower row does not count
      if (r.height <= 0 || r.top - area.top >= area.height * 0.35) continue;
      // The count badge hangs a little under the cards
      const hand = (this.handBottoms.get(Number(el.dataset['playerId'])) ?? 0) + 8 - area.top;
      const seat = hand > 0 && hand <= area.height * 0.4 ? hand : r.bottom - area.top;
      bottom = Math.max(bottom, Math.ceil(seat));
    }
    if (bottom > 0) table.style.setProperty('--top-plate-bottom', `${bottom}px`);
    else table.style.removeProperty('--top-plate-bottom');
  }

  spot(plate: Plate): Spot | null {
    return this.spots().get(plate.playerId) ?? null;
  }
}
