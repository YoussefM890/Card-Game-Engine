import {Chapter, State, Step} from './chapter';

/** How all was when the player came to a step. */
export interface Stop {
  /** The step: its place in the chapter. */
  at: number;
  /** The game in the builder, and the one before Sam broke it on purpose (texts that the builder takes again). */
  game: string;
  whole?: string;
  page: string;
  /** What lay on the table, if he stood there and it was the builder's game: which game of the room, and its cards and points. */
  table?: { game: number, started: boolean, lay: string };
  seat: number | null;
  sam: { seat: number | null } | null;
  mia?: { seat: number | null } | null;
  /** The panels he had on the table. */
  shown: readonly string[];
  /** It is how all was when he was where the step happens, not only when it was its turn. */
  here?: boolean;
}

/** The same for the tab: each game only once, and what is the same in several games (the deck, a rule page nobody touched) once too. */
export interface KeptStops {
  parts: readonly any[];
  games: readonly Record<string, number>[];
  stops: readonly (Omit<Stop, 'game' | 'whole'> & { game: number, whole?: number })[];
}

/**
 * Where Back leads to. `anew`: the table can't be put back to how it was there, so the game is set up again: for the lobby, or the
 * round begins again with the same cards (then it leads to where the round began).
 */
export interface Way { stop: Stop; anew: 'lobby' | 'round' | null; }

const PANELS = ['Players', 'Variables'];
const atTable = (step: Step) => step.on === 'table' || step.on === 'lobby';
const found = ({page, table}: State) => ({
  page, seat: table.seat, sam: table.sam, ...table.mia ? {mia: table.mia} : {}, shown: PANELS.filter(table.shown),
  table: page === 'table' && !table.old ? {game: table.game, started: table.started, lay: table.lay()} : undefined,
});

const NOTHING = ['[]', '{}', '""', 'null', 'false', undefined];
/** What can be compared: in one order, without what says nothing (an empty list, a field that is off) and the numbers that saving gives to rules and permissions. */
const plain = (it: any): any => Array.isArray(it) ? it.map(plain) : it && typeof it === 'object'
  ? Object.fromEntries(Object.keys(it).sort().filter(key => key !== 'id' || !('triggers' in it || 'effect' in it)).map(key => [key, plain(it[key])]).filter(([, value]) => !NOTHING.includes(JSON.stringify(value)))) : it;
const isLike = (one: any, other: any) => JSON.stringify(plain(one)) === JSON.stringify(plain(other));

/** A game with its variants as the builder holds it: one of them is open, and the differences of that one are only worked out when it is left or saved. */
function opened(text: string) {
  const {openWay, variants, variantsLabel, baseName, ...shown} = JSON.parse(text);
  return {way: (openWay?.id ?? '') as string, shown, base: openWay?.base ?? shown, names: [variantsLabel, baseName], variants: (variants ?? []) as any[]};
}

/** What was made is the same. While two different variants are open, the two themselves can't be looked at. */
export function isSame(one: string, other: string): boolean {
  if (one === other) return true;
  const [a, b] = [opened(one), opened(other)], open = [a.way, b.way];
  const beside = ({base, names, variants}: typeof a) => [base, names, variants.map(it => open.includes(it.id) ? {...it, changes: null} : it)];
  return isLike(beside(a), beside(b)) && (a.way !== b.way || isLike(a.shown, b.shown));
}

/**
 * v0.63: the way the player came through a chapter, step by step, so that Back takes back what was made since. What he had made
 * himself in the steps he went back from is kept, until he makes one of them in another way: those after it stood on the old one.
 */
export class Trail {
  /** What was kept of the step he stands at, until the same variant is open again and the two can be compared. */
  private older: string | null = null;

  constructor(private readonly chapter: Chapter, private stops: readonly Stop[] = []) {}

  static of(chapter: Chapter, kept?: KeptStops): Trail {
    const games = kept?.games.map(game => JSON.stringify(Object.fromEntries(Object.entries(game).map(([key, part]) => [key, kept.parts[part]])))) ?? [];
    return new Trail(chapter, kept?.stops.map(stop => ({...stop, game: games[stop.game], whole: stop.whole === undefined ? undefined : games[stop.whole]})));
  }

  kept(): KeptStops {
    const games = [...new Set(this.stops.flatMap(({game, whole}) => whole === undefined ? [game] : [game, whole]))];
    const parts = new Map<string, number>(), part = (it: any) => {
      const text = JSON.stringify(it);
      if (!parts.has(text)) parts.set(text, parts.size);
      return parts.get(text)!;
    };
    const packed = games.map(game => Object.fromEntries(Object.entries(JSON.parse(game)).map(([key, it]) => [key, part(it)])));
    return {games: packed, parts: [...parts.keys()].map(text => JSON.parse(text)), stops: this.stops.map(({game, whole, ...stop}) => ({...stop, game: games.indexOf(game), ...whole === undefined ? {} : {whole: games.indexOf(whole)}}))};
  }

  has(at: number): boolean { return this.stops.some(stop => stop.at === at); }

  /** He stands at a step, before he does anything there. */
  comes(at: number, now: State, game: string, whole?: string) {
    const next = this.stops.find(stop => stop.at >= at), same = !!next && isSame(next.game, game);
    this.older = same && next.at === at && opened(next.game).way !== opened(game).way ? next.game : null;
    this.stops = [...this.stops.filter(stop => stop.at < at), {at, game, whole, ...found(now)}, ...same ? this.stops.filter(stop => stop.at > at) : []];
  }

  /** ... and now he is where the step happens (maybe he had to open another variant for it). */
  arrives(at: number, now: State, game: string): boolean {
    const here = this.stops.find(stop => stop.at === at);
    if (!here || here.here) return false;
    const same = !this.older || isSame(this.older, game);
    this.older = null;
    this.stops = this.stops.filter(stop => same || stop.at <= at).map(stop => stop === here ? {...stop, ...found(now), game: isSame(stop.game, game) ? game : stop.game, here: true} : stop);
    return true;
  }

  /** One step back from this one. Null: there is none before it. */
  before(at: number, now: State): Way | null {
    let i = this.stops.filter(stop => stop.at < at).length - 1;
    // (what waited for its Apply belongs to the step that has it)
    while (i > 0 && this.stops[i - 1].at === this.stops[i].at - 1 && this.chapter.steps[this.stops[i - 1].at].unapplied) i--;
    return i < 0 ? null : this.way(i, now);
  }

  /** To the first step from this one on. */
  from(at: number, now: State): Way | null {
    const i = this.stops.findIndex(stop => stop.at >= at);
    return i < 0 ? null : this.way(i, now);
  }

  private way(i: number, now: State): Way {
    const stop = this.stops[i], {table} = stop;
    if (!table || table.game === now.table.game && table.started === now.table.started && table.lay === now.table.lay()) return {stop, anew: null};
    if (!table.started) return {stop, anew: 'lobby'};
    // The round began when nothing had been played yet: the last step of it that found the table so
    let first = i;
    while (this.stops[first - 1]?.table?.started && this.stops[first - 1].table!.game === table.game) first--;
    while (this.stops[i].table!.lay !== this.stops[first].table!.lay) i--;
    return {stop: this.stops[i], anew: 'round'};
  }

  /** What he had made in this step (`last`: together with those up to there) is in the game of the step he came to then. Null: nothing. */
  made(at: number): { last: number, stop: Stop } | null {
    const {steps} = this.chapter, stop = this.stops.find(it => it.at === at);
    let last = at;
    while (steps[last].unapplied && steps[last + 1]) last++;
    const next = this.stops.find(it => it.at > last), step = steps[last], makes = !!step.done || !!step.task;
    if (!stop || !next || step.trick && !makes) return null; // (that was Sam)
    if (atTable(step)) return next.shown.some(panel => !stop.shown.includes(panel)) ? {last, stop: next} : null;
    const others = opened(stop.game).way !== opened(next.game).way;
    return isSame(stop.game, next.game) && !(others && makes && step.on !== 'any') ? null : {last, stop: next};
  }
}
