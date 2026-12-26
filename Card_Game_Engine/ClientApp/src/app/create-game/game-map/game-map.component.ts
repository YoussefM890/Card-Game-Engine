import {Component, ElementRef, OnInit, computed, inject, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {GameMapNode, GameMapService} from '../../shared/services/game-map.service';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {NamedThing} from '../../shared/services/game-variants.service';

/** A box of the overview drawing. */
interface MapBox {
  id: string;
  title: string;
  x: number;
  y: number;
  w: number;
  row: boolean;
}

/** An arrow of the overview: every way from one thing to another, named with what is typed. */
interface MapArrow {
  path: string;
  label: string;
  all: string;
  lx: number;
  ly: number;
  back: boolean;
}

const BOX_H = 48;
const TOP_Y = 60;
const BOTTOM_Y = 280;
/** The things drawn on the top row, in this order (a side only when the game has sides). */
const TOP = ['game', 'player', 'team', 'cell', 'card'];

/**
 * v0.53 (n-formula-graph, PO 2026-12-19): the Game map page. Every thing of the game and how a formula gets from one
 * to another, drawn from the engine's own names (api/names/map), so it is always exactly the game being built.
 * On top a small drawing of the things with each arrow named by what is typed (a phone gets jump buttons); then one
 * section per thing: where it is reached from, where it leads (each a link that jumps there) and its values.
 */
@Component({
  selector: 'app-game-map',
  imports: [MatIcon],
  templateUrl: './game-map.component.html',
  styleUrl: './game-map.component.scss',
})
export class GameMapComponent implements OnInit {
  private service = inject(GameMapService);
  private host: HTMLElement = inject(ElementRef).nativeElement;
  private uses = inject(NameUsesService);
  /** v0.53: the words that name something made in the game (a variable, a column, a table): Go to opens it. */
  private readonly made = computed(() => this.findMade(this.nodes() ?? []));

  readonly nodes = signal<GameMapNode[] | null>(null);
  readonly failed = signal(false);
  readonly lit = signal<string | null>(null);
  /** A way is read through a table keyed by players (◆): only then does the legend say what ◆ is. */
  readonly keyed = computed(() => (this.nodes() ?? []).some(n => n.ways.some(w => !!w.key)));
  boxes: MapBox[] = [];
  arrows: MapArrow[] = [];
  width = 1200;
  height = 400;
  group: { x: number, y: number, w: number, h: number } | null = null;

  async ngOnInit() {
    const nodes = await this.service.map();
    if (!nodes) {
      this.failed.set(true);
      return;
    }
    this.layOut(nodes);
    this.nodes.set(nodes);
  }

  /** A word of a thing that is made in the game: where it is made (Go to). */
  madeAt(node: GameMapNode, word: string): NamedThing | undefined {
    return this.made().get(node.id + '\u0001' + word);
  }

  goTo(thing: NamedThing) {
    this.uses.goToDefinition(thing);
  }

  /**
   * Each word read as a formula would read it after its thing (game.Round, me.Score, this.Strength, row.Hand). The
   * game's names come with its checks, after the map: read again as they come.
   */
  private findMade(nodes: GameMapNode[]): Map<string, NamedThing> {
    this.uses.things();
    const made = new Map<string, NamedThing>();
    const start: Record<string, string> = {game: 'game', player: 'me', team: 'me.team', card: 'this', timer: this.timer, tables: 'tables'};
    for (const node of nodes) {
      const row = node.id.startsWith('row:') ? node.id.slice(4) : null;
      const before = row ? 'row' : start[node.id];
      if (!before) continue;
      for (const {word, call} of [...node.ways, ...node.values]) {
        if (call) continue;
        const text = `${before}.${word}`;
        const thing = this.uses.thingAt(text, text.length, row);
        if (thing?.at) made.set(node.id + '\u0001' + word, thing);
      }
    }
    return made;
  }

  /** v0.60: how a formula reaches a timer: any of the game's, else one each player has. */
  private get timer(): string {
    const timers = this.uses.timers();
    const one = timers.find(t => !t.each) ?? timers[0];
    return one ? `${one.each ? 'me' : 'game'}.${one.name.trim()}` : '';
  }

  title(id: string | null): string {
    return this.nodes()?.find(n => n.id === id)?.title ?? id ?? '';
  }

  /**
   * "Reached from" one line per starting point (PO 2026-12-20: "Player.next, Player.previous" wrapped across lines
   * read as one chain): the words a formula starts with, then "From a player: .next, .previous" and so on, in the
   * order they come.
   */
  fromLines(node: GameMapNode): { from: string | null, label: string, words: string[] }[] {
    const lines: { from: string | null, label: string, words: string[] }[] = [];
    for (const f of node.from) {
      let line = lines.find(l => l.from === f.from);
      if (!line) lines.push(line = {from: f.from, label: f.from ? 'From ' + this.phrase(f.from) : 'Start with', words: []});
      line.words.push(f.from ? '.' + f.word : f.word);
    }
    return lines.sort((a, b) => (a.from === null ? 0 : 1) - (b.from === null ? 0 : 1));
  }

  /** A thing as a "From ..." line says it: the game, a player, a Seats row, the Seats table, a list of players. */
  private phrase(id: string): string {
    if (id === 'game') return 'the game';
    if (id === 'tables') return 'tables';
    if (id === 'team') return 'a side';
    if (id.startsWith('row:')) return `${/^[aeiou]/i.test(id.slice(4)) ? 'an' : 'a'} ${id.slice(4)} row`;
    if (id.startsWith('list:row:')) return `the ${id.slice(9)} table`;
    if (id.startsWith('list:')) return `a list of ${id === 'list:team' ? 'sides' : id.slice(5) + 's'}`;
    return 'a ' + this.title(id).toLowerCase();
  }

  anchor(id: string): string {
    return 'map-' + id.replace(/[^A-Za-z0-9_-]/g, '-');
  }

  /** A box or a link: that thing's section comes into view and lights up a moment. */
  jump(id: string, event?: Event) {
    event?.preventDefault();
    const section = this.host.querySelector<HTMLElement>('#' + this.anchor(id));
    if (!section) return;
    section.scrollIntoView({behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'start'});
    section.focus({preventScroll: true});
    this.lit.set(id);
    setTimeout(() => {
      if (this.lit() === id) this.lit.set(null);
    }, 1600);
  }

  /** The things a list or a table's rows stand for in the drawing (a list of cards is drawn as Card). */
  private drawnAs(id: string): string {
    if (id.startsWith('list:row:')) return id.slice(5);
    if (id.startsWith('list:')) return id.slice(5);
    return id;
  }

  private layOut(nodes: GameMapNode[]) {
    const ids = new Set(nodes.map(n => n.id));
    const top = TOP.filter(id => ids.has(id));
    const bottom = nodes.filter(n => n.kind === 'row').map(n => n.id);
    const topGap = 270, bottomGap = 230;
    this.width = Math.max(top.length * topGap, bottom.length * bottomGap, 600) + 40;
    const place = (list: string[], y: number, gap: number, row: boolean) => list.map((id, i) => {
      const w = Math.min(gap - 50, Math.max(130, this.title(id).length * 8.6 + 28));
      const cx = (this.width / list.length) * (i + 0.5);
      return {id, title: nodes.find(n => n.id === id)?.title ?? id, x: cx - w / 2, y, w, row} as MapBox;
    });
    this.boxes = [...place(top, TOP_Y, topGap, false), ...place(bottom, BOTTOM_Y, bottomGap, true)];
    this.group = bottom.length ? {x: 14, y: BOTTOM_Y - 30, w: this.width - 28, h: BOX_H + 50} : null;
    this.height = (bottom.length ? BOTTOM_Y + BOX_H + 90 : TOP_Y + BOX_H + 110);

    // Every way between two drawn things, one arrow per pair
    const byPair = new Map<string, Pair>();
    for (const node of nodes) {
      if (!this.boxes.some(b => b.id === node.id)) continue;
      for (const way of node.ways) {
        const to = this.drawnAs(way.to);
        if (!this.boxes.some(b => b.id === to)) continue;
        const pair = `${node.id}\u0001${to}`;
        const entry = byPair.get(pair) ?? {from: node.id, to, words: [], key: false, back: true, x1: 0, x2: 0};
        const word = way.call ? `${way.word}(…)` : way.word;
        if (!entry.words.includes(word)) entry.words.push(word);
        entry.key ||= !!way.key;
        entry.back &&= way.back;
        byPair.set(pair, entry);
      }
    }
    const pairs = [...byPair.values()];
    this.spreadEnds(pairs);
    const drawn = pairs.map(p => ({p, geo: this.geometry(p, byPair.has(`${p.to}\u0001${p.from}`))}));
    if (this.group && ids.has('game')) {
      const game = this.box('game');
      const x = game.x + 22, y1 = game.y + BOX_H, y2 = this.group.y;
      drawn.push({
        p: {from: 'game', to: 'tables', words: ['tables'], key: false, back: false, x1: x, x2: x},
        geo: {path: `M${x} ${y1}L${x} ${y2}`, at: t => [x, y1 + (y2 - y1) * t], loop: false},
      });
    }

    // Labels where they cover no box and no other label: tried along their arrow from the middle out
    const taken: Rect[] = this.boxes.map(b => ({x: b.x - 4, y: b.y - 4, w: b.w + 8, h: BOX_H + 8}));
    if (this.group) taken.push({x: this.group.x, y: this.group.y, w: 70, h: 24});
    const label = (p: Pair) => p.words.slice(0, 2).join(' · ') + (p.words.length > 2 ? ` +${p.words.length - 2}` : '') + (p.key ? ' ◆' : '');
    this.arrows = drawn.map(({p, geo}) => {
      const text = label(p);
      const w = text.length * 8.5 + 8, h = 18;
      const tries = geo.loop ? [0.5] : [0.5, 0.35, 0.65, 0.25, 0.75, 0.18, 0.82, 0.42, 0.58];
      let best: Rect | null = null, bestCover = Infinity;
      for (const t of tries) {
        const [px, py] = geo.at(t);
        const rect = {x: px - w / 2, y: py - h / 2 - (geo.loop ? 6 : 0), w, h};
        const cover = taken.reduce((sum, r) => sum + overlap(rect, r), 0);
        if (cover < bestCover) {
          best = rect;
          bestCover = cover;
        }
        if (cover === 0) break;
      }
      taken.push(best!);
      return {path: geo.path, label: text, all: p.words.join(', '), lx: best!.x + w / 2, ly: best!.y + h - 4, back: p.back};
    });
  }

  private box(id: string): MapBox {
    return this.boxes.find(b => b.id === id)!;
  }

  /** Arrows between the two rows leave and reach each box at their own point, so they fan out instead of meeting. */
  private spreadEnds(pairs: Pair[]) {
    const cross = pairs.filter(p => this.box(p.from).y !== this.box(p.to).y);
    const centre = (id: string) => this.box(id).x + this.box(id).w / 2;
    for (const b of this.boxes) {
      const outs = cross.filter(p => p.from === b.id).sort((p, q) => centre(p.to) - centre(q.to));
      outs.forEach((p, k) => p.x1 = b.x + b.w * (k + 1) / (outs.length + 1));
    }
    for (const b of this.boxes) {
      const ins = cross.filter(p => p.to === b.id).sort((p, q) => p.x1 - q.x1);
      ins.forEach((p, k) => p.x2 = b.x + b.w * (k + 1) / (ins.length + 1));
    }
  }

  private geometry(p: Pair, both: boolean): Geo {
    const a = this.box(p.from), b = this.box(p.to);
    const acx = a.x + a.w / 2, bcx = b.x + b.w / 2;
    const line = (x1: number, y1: number, x2: number, y2: number): Geo =>
      ({path: `M${x1} ${y1}L${x2} ${y2}`, at: t => [x1 + (x2 - x1) * t, y1 + (y2 - y1) * t], loop: false});
    const curve = (x1: number, y1: number, cx: number, cy: number, x2: number, y2: number, loop = false): Geo => ({
      path: `M${x1} ${y1}Q${cx} ${cy} ${x2} ${y2}`, loop,
      at: t => [(1 - t) ** 2 * x1 + 2 * (1 - t) * t * cx + t * t * x2, (1 - t) ** 2 * y1 + 2 * (1 - t) * t * cy + t * t * y2],
    });
    if (a === b) return curve(acx - 18, a.y, acx, a.y - 56, acx + 18, a.y - 2, true);
    if (a.y === b.y) {
      const row = this.boxes.filter(x => x.y === a.y);
      const forward = a.x < b.x;
      const neighbours = Math.abs(row.indexOf(a) - row.indexOf(b)) === 1;
      if (neighbours && forward) {
        const y = a.y + BOX_H / 2 - (both ? 9 : 0);
        return line(a.x + a.w, y, b.x - 4, y);
      }
      // Further along the row, or back between neighbours: an arc above (forward) or below (back)
      const y1 = forward ? a.y : a.y + BOX_H, y2 = forward ? b.y - 3 : b.y + BOX_H + 3;
      const lift = Math.min(110, 46 + Math.abs(row.indexOf(a) - row.indexOf(b)) * 18);
      return curve(acx, y1, (acx + bcx) / 2, forward ? a.y - lift : a.y + BOX_H + lift, bcx, y2);
    }
    const down = a.y < b.y;
    return line(p.x1, down ? a.y + BOX_H : a.y, p.x2, down ? b.y - 3 : b.y + BOX_H + 3);
  }
}

interface Pair {
  from: string;
  to: string;
  words: string[];
  key: boolean;
  back: boolean;
  /** Where an arrow between the rows leaves its box and reaches the other. */
  x1: number;
  x2: number;
}

interface Geo {
  path: string;
  at: (t: number) => [number, number];
  loop: boolean;
}

interface Rect {
  x: number;
  y: number;
  w: number;
  h: number;
}

function overlap(a: Rect, b: Rect): number {
  const w = Math.min(a.x + a.w, b.x + b.w) - Math.max(a.x, b.x);
  const h = Math.min(a.y + a.h, b.y + b.h) - Math.max(a.y, b.y);
  return w > 0 && h > 0 ? w * h : 0;
}
