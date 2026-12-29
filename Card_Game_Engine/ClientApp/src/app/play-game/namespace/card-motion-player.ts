import {CardMotion, CardMotionKind, CellCards, EffectSpot, EffectView, TableStepView} from "./classes/game";
import {ResolvedAppearance} from "../../shared/services/theme.service";
import {buildFaceElement, buildOwnBackElement} from "../../_reusable-components/card/card-visuals";
import {Card} from "./classes/card";
import {VariableValue} from "../../create-game/namespace/classes/variable";
import {CardValues, drawValuesOn, ownIds, ownValuesOn, settledCopy} from "../../shared/card-values/card-values";
import {roomCardShows, sameValues} from "../../shared/card-values/card-shows";
import {ShownValue} from "../../shared/card-values/model";
import {isThere} from "../../shared/card-values/settings";
import {AirCard} from "../../shared/card-moves/air-card";
import {SHOWN, shareOf} from "../../shared/card-moves/animations";
import {darken, dim, glow, impact, peekLift, peekMark, shake} from "../../shared/card-moves/marks";
import {comeUp, Eye} from "../../shared/card-moves/near";
import {darkness, fillHand, MadeRoom, Move, MovingCard, planStep, waiting, WEAVE_OF, Way, weaveWays} from "../../shared/card-moves/moves";
import {Pose, poseOf, Spot, transformOf, widestOf} from "../../shared/card-moves/path";
import {cardsOnTable, edgeOf} from "../../shared/card-moves/pile";
import {seenPart} from "../../shared/card-moves/room";
import {pileCard, placedAt, placeInPile, restSpot} from "./cards-on-board";
import {Glides} from "./glides";
import {heardOf, heardStill, MoveSound, weaveTicks} from "../../shared/card-moves/sounds";
import {MOVE_MS} from "../../shared/card-moves/timing";
import {Place, playEffect, Stage} from "../../shared/effects/effects";
import {ASIDE_MS, EFFECT_MS, HOME_MS, timesOf} from "../../shared/effects/timing";

/** v0.56: every move's time and way comes from the library of moves (shared/card-moves). */
const FLIP_MS = MOVE_MS.flip;
const SORT_MS = MOVE_MS.sort;
const SHUFFLE_MS = MOVE_MS.split + MOVE_MS.weave;
/** How far a shuffled fan closes: 1 would stack every card exactly on the middle. */
const CLOSE = 0.8;
/** v0.59: a card in front goes aside so fast when the next step plays on the table under it. */
/** A move to a pile of more cards than this sounds as one stack, not card by card. */
const STACK_OF = 3;

/** What the moving cards say (the sound service); left out, they move in silence. */
export interface MotionSounds {
  /** `named`: a sound of this name instead, at the same moment. (Those of v0.61 are silent until a game has a sound for them.) */
  play(event: MoveSound | 'card.shuffle' | 'card.turn' | 'card.sort' | 'card.value', delayMs?: number, lasts?: number, named?: string): void;

  /** There is a sound of this name: one that only some moves make (a slam, a fire), or one a step names. */
  has(name: string): boolean;

  /** A pile is shuffled: its cards come in at these times (ms from now). */
  shuffle(times: number[]): void;

  /** v0.59: a sound by its name (an effect's), its moment on that time. */
  playNamed(name: string, delayMs?: number, exact?: boolean): boolean;

  /** Drops what was to sound later: the cards were landed at once. */
  hush(): void;
}

/** The table the moves are played on (the play screen). */
export interface MotionTable {
  /** The element the board is drawn in. */
  board(): HTMLElement | null;

  /** A cell's cards as the board shows them now. */
  cell(id: number): CellCards | undefined;

  /** Draws these cells with these cards, at once. */
  show(cells: CellCards[]): void;

  /** From here on every card keeps showing the values it shows now (v0.55), until they are let go: then they change. */
  holdValues(): void;
  /** Says whether one of them changes (what only comes or goes doesn't count). */
  releaseValues(slower: number, atOnce?: boolean): boolean;

  /** v0.59: where a player or a value is on the page: their plate, their line on the scoreboard; null: nowhere. */
  spotOf(player: number | null, variable: number | null): HTMLElement | null;

  /** v0.59: these values outside the cards (scores, plates, the scoreboard) read like this now. */
  score(values: VariableValue[]): void;

  /** Nothing is in the air: the board may take a new size now (a message wants room), never under a flying card. */
  settle(): Promise<void>;

  /** Another update waits to be played after this one. */
  more(): boolean;
}

/**
 * Plays an update step by step on a board that is true at every step (v0.55). The board starts as it was before the
 * update; the server sends what each step changed (TableStepView). For each step, one action of the rule chain:
 * - see where the cards that move are now, draw the board as this step leaves it, then fly every moved card in one
 *   layer over the page from where it was to where it is; its real card stays hidden until it lands;
 * - a spread-out cell (fan, row, scatter, ...) changes at once: its other cards slide to their new places by
 *   themselves (cell-cards), and an arriving card already has its place there. A pile shows one card only, so it
 *   changes when its last card has left it or landed on it;
 * - cards turned over turn where they lie, a shuffled cell shuffles, sorted cards slide, a Pause holds still;
 * - v0.56: how a card goes (off a pile, picked up by another, shown big, burnt, slammed down, ...) is worked out by
 *   shared/card-moves from the whole step; in a hand dealt from nothing the cards make room for each other;
 * - values on cards (health, attack) and outside them (scores, v0.59) change once the step's cards have landed;
 * - v0.59: a step's effect (an attack, a heal: shared/effects) plays first; all the rest of the step begins as it touches;
 * - v0.61: whatever is shown with a glow or with nothing (CardMotion.animation) is simply there as the board is drawn anew,
 *   and nothing waits for it; what is shown fast takes half its time (the server counts the same: MoveTiming.Share);
 * - v0.59: a card a step shows in front stays there while the next ones play, until one moves it, or it goes back at the end;
 * - the board only changes its size between two steps (settle).
 * So nothing on the table ever shows something that only happens later. Cards fly face up only when this player sees
 * them where they land, else as they looked where they lay. Cells are found by data-cell-id: a turned board works too.
 */
export class CardMotionPlayer {
  private running = new Set<Animation>();
  /** Those of the step being drawn, until they start (startTogether). */
  private starting: Animation[] = [];
  private sleeps = new Set<() => void>();
  /** Real cards hidden while a copy of them flies or turns. */
  private hidden = new Set<HTMLElement>();
  /** The one layer everything in the air is drawn in, over the page. */
  private layer: HTMLElement | null = null;
  /** Where the board's first cell stood when the step's cards took off (or the first one that left on a tap). */
  private stood: DOMRect | null = null;
  private skipping = false;
  private playing = false;
  /** v0.56: cards on their way before the server has answered (a tap), by cell and place: see leaveEarly. */
  private early = new Map<string, EarlyCard>();
  /** v0.59: the table is dark behind the cards in front (inFront). */
  private dark: ReturnType<typeof dim> | null = null;

  /** v0.61: the cards that glide. */
  readonly glides = new Glides();

  constructor(private table: MotionTable, private sounds: MotionSounds | null = null) {
  }

  /**
   * v0.61: updates in which nothing takes time (takesNoTime) are drawn once, as they end. Called before; call what it gives right
   * after: cards that glide set off (`behind`: how long the last update waited), others light up, and what is heard is heard.
   */
  still(updates: CardMotion[][], speed: number, behind: number): () => void {
    const board = this.table.board(), moves = updates.flat().filter(isMove);
    if (!board || !moves.length) return () => undefined;
    const set = this.setOff(board, updates.map(motions => motions.filter(isMove)), speed, behind, true);
    this.landStill(moves);
    const drawn = this.pacedAt(board, new Map(moves.flatMap(m => [[m.from, 0], [m.to!, 0]])));
    return () => {
      drawn();
      set();
      for (const {sound, named} of heardStill(moves, name => !!this.sounds?.has(name))) this.sounds?.play(sound, 0, undefined, named);
      this.glows(board, moves, speed);
    };
  }

  /** The cards of these moves that glide: called before the table is drawn with the moves done, and what it gives right after. */
  private setOff(board: HTMLElement, updates: CardMotion[][], speed: number, behind = 0, goesOn = false): () => void {
    const taken = (cell: number, place: number) => {
      const early = this.awayFrom(cell, place);
      return early && !early.held && !early.front ? early.el.getBoundingClientRect() : null;
    };
    const el = board.querySelector<HTMLElement>('[data-cell-id]')?.parentElement ?? board;
    return this.glides.leave(updates, {el, cell: id => this.cell(board, id), lies: id => this.table.cell(id), taken}, speed, behind, goesOn);
  }

  /** The whole board stands somewhere else on the page now: what is in the air goes with it. */
  follow() {
    const now = this.stands();
    if (!this.layer || !this.stood || !now) return;
    this.layer.style.translate = `${now.left - this.stood.left}px ${now.top - this.stood.top}px`;
  }

  /** Ends whatever is playing at once; the caller then shows the board as it ends. */
  finish() {
    this.skipping = true;
    this.glides.land();
    this.sounds?.hush();
    this.running.forEach(a => a.finish());
    [...this.early.values()].forEach(early => early.drop());
    [...this.sleeps].forEach(wake => wake());
    this.table.releaseValues(1, true);
    this.clear();
  }

  /**
   * Plays an update; onStep(step) is called after each step has played. Resolves when everything has landed (or
   * finish() was called).
   */
  async play(motions: CardMotion[], steps: TableStepView[], look: ResolvedAppearance, speed: number,
             onStep: (step: number) => void = () => undefined): Promise<void> {
    this.skipping = false;
    this.playing = true;
    for (const step of stepsOf(motions, steps)) {
      const board = this.table.board();
      if (!board || this.skipping) break;
      await this.table.settle();
      if (this.skipping) break;
      try {
        await this.playStep(board, step, look, speed);
      } catch (e) {
        // Only something to see: whatever goes wrong with it, the game goes on, as the table stands after this update
        console.error(e);
        this.table.releaseValues(1, true);
      }
      if (!this.skipping) onStep(step.number);
    }
    // (the update that answers a tap may be the next one)
    if (!this.table.more()) {
      this.lightUp(speed);
      await this.home();
    }
    // (landed at once while a step was beginning: it may have held them again)
    if (this.skipping) this.table.releaseValues(1, true);
    this.playing = false;
    this.clear();
  }

  /** The cards that left on a tap and that nothing came of go back; one that is held or still waits for its answer stays. */
  async home(): Promise<void> {
    await Promise.all([...this.early.values()].filter(early => !early.held && !early.waits).map(early => early.back()));
  }

  /** A card left on a tap and is still away. */
  get away(): boolean {
    return [...this.early.values()].some(early => !early.held);
  }

  private async playStep(board: HTMLElement, step: Step, look: ResolvedAppearance, speed: number) {
    const moves = step.motions.filter(isMove), still = moves.filter(m => !shareOf(m.animation));
    const flips = step.motions.filter(m => m.kind === CardMotionKind.Flip);
    const shuffles = step.motions.filter(m => m.kind === CardMotionKind.Shuffle);
    const after = new Map(step.cells.map(cell => [cell.id, cell]));
    const going = this.going(step);
    await this.aside(board, step, going, speed);
    if (this.skipping) return;
    const played = step.motions.flatMap(m => m.effect ?? []), effect = played.length ? await this.effects(board, played, look, speed) : null;
    if (this.skipping) return;

    // Everything is measured on the table as it still is
    this.starting = [];
    this.stood = this.stands();
    if (this.layer) this.layer.style.translate = '';
    const flights = this.flightsOf(board, moves.filter(m => !still.includes(m)));
    const turns = flips.map(motion => ({motion, old: this.lying(board, motion.from, motion.index ?? 0)}));
    // When each card sets off is known before the board changes (where exactly it lands only afterwards)
    for (const flight of flights) {
      const pile = after.get(flight.to) ?? this.table.cell(flight.to);
      flight.end = boxSpot(this.cell(board, flight.to)!);
      flight.open = !!pile && !pile.cards && !!pile.topCard?.id;
    }
    const dealt = new Set(step.opens);
    this.plan(flights, dealt);

    // A pile that cards leave or reach changes in its own time; everything else is now as this step leaves it
    const piles = new Map<number, { leaves: number, left: number, landings: Promise<void>[] }>();
    for (const flight of flights) {
      for (const id of [flight.from, flight.to]) {
        // (one that looks the same afterwards isn't among the step's cells: two face-down cards that change places)
        const cell = after.get(id) ?? this.table.cell(id);
        if (!cell || cell.cards || piles.has(id)) continue;
        piles.set(id, {leaves: 0, left: 0, landings: []});
        after.set(id, cell);
      }
      const source = piles.get(flight.from);
      if (source) source.leaves = Math.max(source.leaves, flight.way!.acts[0].wait * speed);
    }
    moves.forEach(m => {
      const source = piles.get(m.from);
      if (source) source.left += m.count;
    });
    const reached = new Set(flights.map(flight => flight.to));
    // A card nobody may see has no name: which of them left and which arrived is told by its place
    const places = (list: CardMotion[], of: (m: CardMotion) => number[] | null | undefined) =>
      new Set(list.flatMap(m => of(m) ?? []).filter(place => place >= 0));
    for (const cell of step.cells) {
      if (cell.cards) nameBacks(this.table.cell(cell.id)?.cards, cell.cards,
        places(moves.filter(m => m.from === cell.id), m => m.places), places(moves.filter(m => m.to === cell.id), m => m.landsAt));
    }
    // A card that turns its back over what showed through it: that goes on showing until the back is there
    const covers = turns.filter(({motion}) => !(motion.index ?? 0) && this.table.cell(motion.from)?.under && after.has(motion.from) && !after.get(motion.from)!.under)
      .map(({motion}) => motion.from).filter(id => !piles.has(id));
    const atOnce = step.cells.filter(cell => {
      const pile = piles.get(cell.id);
      return !pile || (!reached.has(cell.id) && pile.leaves === 0);
    }).map(cell => covers.includes(cell.id) ? {...cell, under: this.table.cell(cell.id)!.under} : cell);
    const holds = step.valuesChange || step.values > 0;
    if (holds) this.table.holdValues();
    const set = this.setOff(board, [step.motions.filter(m => flips.includes(m) || still.includes(m) && !reached.has(m.to!))], speed);
    const turned = this.glides.turn(step.motions);
    this.landStill(still);
    if (atOnce.length) {
      const drawn = this.paced(board, step, still, new Set(flights.flatMap(flight => [flight.from, flight.to])));
      this.table.show(atOnce);
      drawn();
    }
    turned();
    set();

    const work: Promise<unknown>[] = [];
    // The places cards land on are only there now. All of them are measured before anything is drawn: a page that
    // changes between two measures is laid out again for each card.
    for (const flight of flights) this.aim(board, flight);
    for (const id of dealt) this.fill(id, flights.filter(flight => flight.to === id && flight.target));
    const planned = this.plan(flights, dealt);
    const cells = flights.some(flight => flight.way!.acts.some(act => act.hits !== null))
      ? Array.from(board.querySelectorAll<HTMLElement>('[data-cell-id]'), el => ({el, box: el.getBoundingClientRect()})) : [];
    for (const flight of flights) this.lift(flight, look);
    this.dropEarly(flights);
    // (of a big stack only a few cards are seen flying: the others went with it)
    going.forEach(card => card.drop());
    this.frontsLieAt(step, moves);
    const dark = darkness(planned.ways.values()), table = this.table.board();
    if (dark && table) void this.track(darken(this.air(), seenPart(table), dark, speed, getComputedStyle(table).borderRadius));
    // Asked for now, on the sound's own clock: exact however busy the page is, and dropped if everything is landed at once
    for (const {sound, at, lasts, named} of heardOf(planned.moves, planned.ways, speed, name => !!this.sounds?.has(name))) this.sounds?.play(sound, at, lasts, named);
    for (const {sound, named} of heardStill(still, name => !!this.sounds?.has(name))) this.sounds?.play(sound, 0, undefined, named);
    this.glows(board, still, speed);
    for (const flight of flights) {
      flight.landed = this.fly(flight, cells, speed);
      piles.get(flight.to)?.landings.push(flight.landed);
      work.push(flight.landed);
      const room = this.makeRoom(flight, speed);
      if (room) work.push(this.track(room));
    }
    for (const [id, pile] of piles) this.thin(board, id, after.get(id)!, flights, pile.leaves, speed);
    for (const [id, pile] of piles) {
      const cell = after.get(id)!;
      if (!reached.has(id)) {
        if (pile.leaves > 0) work.push(this.inStep(pile.leaves).then(() => this.showLater([cell])));
        continue;
      }
      // Cards leave this pile and others reach it: once the last one has left, nothing of the old pile may stay
      const old = this.table.cell(id);
      const stays = old && staysOf(old, pile.left, places(moves.filter(m => m.from === id), m => m.places ?? [0]));
      if (stays) work.push((pile.leaves > 0 ? this.inStep(pile.leaves) : Promise.resolve()).then(() => this.showLater([stays])));
      work.push(Promise.all(pile.landings).then(() => {
        this.showLater([cell]);
        flights.filter(flight => flight.to === id).forEach(flight => flight.airs?.forEach(air => air.remove()));
      }));
    }

    shuffles.forEach(motion => work.push(this.riffle(board, motion, look, speed * shareOf(motion.animation))));
    for (const m of step.motions.filter(m => m.kind === CardMotionKind.Peek)) {
      const share = shareOf(m.animation), seen = this.peek(board, m.from, m.index ?? null, speed * (share || 1), !!share);
      if (share) work.push(seen);
    }
    turns.forEach(turn => work.push(this.flip(board, turn.motion, turn.old, look, speed * shareOf(turn.motion.animation))
      .then(() => covers.includes(turn.motion.from) ? this.showLater([after.get(turn.motion.from)!]) : undefined)));
    if (step.sorted && !shuffles.length) {
      this.sounds?.play('card.sort', 0, undefined, step.sortSound ?? undefined);
      const ms = SORT_MS * speed * shareOf(step.sorting);
      if (ms) work.push(this.sleep(ms));
    }
    this.startTogether();
    await Promise.all(work);
    if (step.scores && !this.skipping) this.table.score(step.scores);
    if (holds && !this.skipping) {
      if (this.table.releaseValues(speed)) this.sounds?.play('card.value');
      this.frontsChange(speed);
      if (step.values) await this.sleep(step.values * speed);
    }
    await effect?.over;
    for (const pause of step.motions.filter(m => m.kind === CardMotionKind.Pause)) await this.sleep(pause.seconds! * 1000);
  }

  /** v0.61: a card that left on a tap or is held, and is now simply where it goes: nothing of it flies any more. */
  private landStill(moves: CardMotion[]) {
    const taken = new Set<EarlyCard>();
    for (const motion of moves) {
      const spread = !!this.table.cell(motion.from)?.cards;
      for (let nth = 0; nth < motion.count; nth++) {
        const early = this.awayFrom(motion.from, motion.places?.[nth] ?? (spread ? nth : 0), taken);
        if (!early || early.held || early.front) continue;
        taken.add(early);
        early.drop();
      }
    }
  }

  /**
   * v0.61: the cells whose cards are simply at their new places, or take half the time to get there (a move with a glow or
   * with nothing, a sort shown so). A cell reads it as it is drawn (cell-cards, data-pace); call what this gives right after.
   */
  private paced(board: HTMLElement, step: Step, still: CardMotion[], flown: Set<number>): () => void {
    const at = new Set(still.flatMap(m => [m.from, m.to!]));
    return this.pacedAt(board, new Map(step.cells.map(({id, cards}) => [id, !cards || flown.has(id) ? 1 : at.has(id) ? 0 : step.sorted ? shareOf(step.sorting) : 1])));
  }

  private pacedAt(board: HTMLElement, shares: Map<number, number>): () => void {
    const marked: HTMLElement[] = [];
    for (const [id, share] of shares) {
      const host = share === 1 ? null : this.cell(board, id)?.querySelector<HTMLElement>('app-cell-cards');
      if (!host) continue;
      host.dataset['pace'] = `${share}`;
      marked.push(host);
    }
    return () => marked.forEach(host => {
      // (looked at now, the cards have moved: the browser has nothing left to slide)
      void host.offsetWidth;
      delete host.dataset['pace'];
    });
  }

  /** v0.61: the cards that are there with a glow light up. Nobody waits for it: it ends by itself, whatever comes next. */
  private glows(board: HTMLElement, moves: CardMotion[], speed: number) {
    const lit = new Set<HTMLElement>();
    for (const {to, landsAt, cards} of moves.filter(m => m.animation === SHOWN.glow)) {
      const cell = this.cell(board, to!);
      if (!cell) continue;
      // (on a pile those that are seen there; when none is, what lies on them shows that something came)
      const seen = landsAt ? [] : (cards ?? []).map(card => placeInPile(this.table.cell(to!), card.id || null)).filter(place => place >= 0);
      const cardsThere = landsAt ? landsAt.map(place => placedAt(cell, place)) : (seen.length ? seen : [0]).map(place => pileCard(cell, place));
      for (const el of cardsThere) if (el) lit.add(el);
    }
    lit.forEach(el => void this.track(glow(el, el.offsetWidth, speed)));
  }

  /** Plays a step's effects, all of them touching in one moment; done when they do, `over` when nothing of them is left. */
  private async effects(board: HTMLElement, effects: EffectView[], look: ResolvedAppearance, speed: number): Promise<{ over: Promise<unknown> }> {
    this.starting = [];
    this.stood = this.stands();
    const slower = (one: EffectView) => one.slower * speed, touches = Math.max(...effects.map(one => timesOf(one.kind, one.ends).contact * slower(one)));
    const taken: (() => void)[] = [];
    const stage: Stage = {
      layer: this.air(), screen: board,
      take: place => {
        const picture = this.pictureOf(place, look);
        if (picture) taken.push(picture.renew);
        return picture;
      },
    };
    // A card that strikes is away: what hits it in the same moment (a duel) hits it where the two meet
    const fronts = effects.filter(one => one.kind === 'in_front');
    const away = new Map<HTMLElement, Place>(), spot = (one: EffectSpot) => {
      const place = this.placeOf(board, one);
      return place.el && away.get(place.el) || place;
    };
    const work = effects.filter(one => !fronts.includes(one)).sort((a, b) => +(b.kind === 'attack') - +(a.kind === 'attack')).flatMap(one => {
      const from = one.from ? this.placeOf(board, one.from) : null, targets = one.targets.map(spot);
      const later = touches - timesOf(one.kind, one.ends).contact * slower(one);
      const {runs, over, meets} = playEffect(one.kind, stage, from, targets, {
        color: one.color ?? undefined, ends: one.ends, texts: one.targets.map(target => target.text), slower: slower(one), later,
      });
      if (from?.el && meets) away.set(from.el, meets);
      if (one.sound) this.sounds?.playNamed(one.sound, touches, true);
      return [...runs.map(run => this.track(run)), this.inStep(over)];
    });
    for (const one of fronts) {
      const later = touches - timesOf(one.kind, one.ends).contact * slower(one), shown = this.inFront(board, one, look, slower(one), later);
      const words = playEffect('in_front', stage, null, shown.at, {color: one.color ?? undefined, texts: shown.texts, slower: slower(one), later});
      if (one.sound) this.sounds?.playNamed(one.sound, touches, true);
      work.push(...words.runs.map(run => this.track(run)), this.inStep(words.over));
    }
    const contact = this.inStep(touches);
    this.startTogether();
    await contact;
    // A card that is on its way back shows its own new values by then
    if (taken.length) work.push(this.inStep(60).then(() => taken.forEach(renew => renew())));
    return {over: Promise.all(work)};
  }

  /**
   * v0.59: these cards come up before the eyes over a dark table and stay there (EarlyCard: away from their places, as a
   * card that left on a tap is). A player who gets to see a card's face sees it turn up. Gives where they stand then.
   */
  private inFront(board: HTMLElement, one: EffectView, look: ResolvedAppearance, slower: number, later: number): { at: Place[], texts: (string | null | undefined)[] } {
    const room = seenPart(this.table.board());
    const cards = one.targets.flatMap((spot, nth) => {
      const cell = spot.cell == null ? null : this.cell(board, spot.cell), key = `${spot.cell}:${spot.place ?? `?${nth}`}`;
      if (!cell || this.early.has(key)) return [];
      // (one under a pile's top card, or one that isn't told: a card comes up out of its cell)
      const lies = (spot.place == null ? null : this.lying(board, spot.cell!, spot.place)) ?? {spot: boxSpot(cell), look: null, up: false};
      return [{spot, cell, lies, turns: !!spot.card && !lies.up}];
    });
    if (!cards.length) return {at: [], texts: []};
    const eye: Eye = {x: room.x + room.width / 2, y: room.y + room.height / 2, size: cards[0].lies.spot.width};
    const ways = comeUp(cards.map(card => card.lies.spot), eye, room, EFFECT_MS['in_front'].contact), table = this.table.board();
    if (table && !this.dark) this.dark = dim(this.air(), room, EFFECT_MS['in_front'].contact * slower, getComputedStyle(table).borderRadius);
    const at = cards.map(({spot, cell, lies, turns}, i): Place => {
      const start = poseOf(lies.spot), end = ways[i].path!(1);
      const lay = this.side(null, look, lies.look, lies.spot), face = turns ? this.side(spot.card!, look, null, {...lies.spot, ...end, height: end.width * 4 / 3}) : null;
      const air = new AirCard(this.air(), start, widestOf(start, [ways[i]]), lay, face);
      // The real one is unseen meanwhile; of a pile of backs the next one shows
      const place = spot.place ?? 0, pile = this.table.cell(spot.cell!), spread = !!pile?.cards;
      const real = spot.place == null ? null : spread ? placedAt(cell, place) : (pile?.count ?? 1) > 1 && !lies.up ? null : pileCard(cell, place);
      const picture = (face ?? lay).firstElementChild as HTMLElement;
      const card = this.awayCard({air, real, up: lies.up || turns, lying: lies.spot, look: picture, cell: spot.cell!, place: spot.place ?? `?${i}`, spread, speed: slower});
      card.front = true;
      card.turned = turns;
      card.shows(picture, (turns ? spot.card : this.cardAt(card.lay))?.shows, end.width);
      card.runs = air.play({wait: later / slower, start, legs: [ways[i]], turns: turns ? [{at: 60, ms: 260}] : [], vanish: null, shows: 0, hits: null, near: {...eye, last: true}}, slower, i);
      card.runs.forEach(run => void this.track(run));
      return {...end, height: end.width * 4 / 3, el: air.el};
    });
    return {at, texts: cards.map(card => card.spot.text)};
  }

  /** The card the table has at this place now, when it is told. */
  private cardAt({cell, place}: EarlyCard['lay']): Card | null {
    return typeof place !== 'number' ? null : cardsOnTable(this.table.cell(cell))[place] ?? null;
  }

  /** The cards in front that this step moves. Of those whose place nobody told, as many as leave their cell besides the others. */
  private going(step: Step): Set<EarlyCard> {
    const fronts = [...this.early.values()].filter(card => card.front), going = new Set<EarlyCard>();
    for (const m of step.motions.filter(isMove)) {
      const here = fronts.filter(card => card.lay.cell === m.from && !going.has(card)), told = here.filter(card => (m.places ?? [0]).includes(card.lay.place));
      [...told, ...here.filter(card => typeof card.lay.place !== 'number').slice(0, Math.max(0, m.count - told.length))].forEach(card => going.add(card));
    }
    return going;
  }

  /** The cards in front that stay. */
  private staying(going: Set<EarlyCard>): EarlyCard[] {
    return [...this.early.values()].filter(card => card.front && !going.has(card));
  }

  /** What changed on a card in front is seen on it, not on its place on the table. */
  private frontsChange(speed: number) {
    for (const card of this.early.values()) if (card.front && card.up) card.changes(this.cardAt(card.lay)?.shows, speed);
  }

  /** Something happens on the table under the cards in front: they go to its edge, smaller, and the table is light again. */
  private async aside(board: HTMLElement, step: Step, going: Set<EarlyCard>, speed: number) {
    const effects = step.motions.flatMap(m => m.effect ?? []), fronts = this.staying(going);
    if (!fronts.length) return void this.lightUp(speed);
    const plays = effects.some(one => one.kind !== 'in_front') || step.motions.some(isMove);
    if (!plays || fronts.every(card => card.moved)) return;
    const room = seenPart(this.table.board()), wide = room.width > room.height, first = fronts[0].spot();
    const width = Math.min(first.width, room.width * (wide ? .16 : .3), room.height * .3), height = width * 4 / 3, step1 = Math.min(width * 1.08, (wide ? room.height - height : room.width - width) / Math.max(1, fronts.length - 1) / (wide ? 4 / 3 : 1));
    // The edge with the least of what the step is about under it
    const busy = [...effects.flatMap(one => [...one.targets, ...(one.from ? [one.from] : [])]).flatMap(spot => spot.cell != null ? [spot.cell] : []), ...step.motions.filter(isMove).flatMap(m => [m.from, m.to!])].filter(id => fronts.every(card => card.lay.cell !== id))
      .flatMap(id => this.cell(board, id)?.getBoundingClientRect() ?? []);
    const places = (near: boolean) => fronts.map((_, i): Pose => {
      const off = i - (fronts.length - 1) / 2, edge = near ? width * .62 : (wide ? room.width : room.height) - (wide ? width : height) * .62;
      return wide ? {x: room.x + edge, y: room.y + room.height / 2 + off * step1 * 4 / 3, width, rotate: 0} : {x: room.x + room.width / 2 + off * step1, y: room.y + (near ? height * .6 : edge), width, rotate: 0};
    });
    const covers = (poses: Pose[]) => poses.reduce((sum, p) => sum + busy.filter(r => r.left < p.x + width / 2 && r.right > p.x - width / 2 && r.top < p.y + height / 2 && r.bottom > p.y - height / 2).length, 0);
    const [near, far] = [places(true), places(false)], to = covers(far) < covers(near) ? far : near;
    this.lightUp(speed);
    await Promise.all(fronts.map((card, i) => {
      card.moved = true;
      return this.track(card.go(to[i], ASIDE_MS));
    }));
  }

  /** No card is up before the eyes any more, so the table is light again. */
  private lightUp(speed: number) {
    if (this.dark && !this.skipping) void this.track(this.dark.lift(ASIDE_MS * speed));
    this.dark = null;
  }

  /** Other cards left or reached the cells of the cards in front, so those lie at other places now. */
  private frontsLieAt(step: Step, moves: CardMotion[]) {
    for (const card of [...this.early.values()].filter(one => one.front)) {
      const {cell, place} = card.lay, now = step.cells.find(one => one.id === cell);
      if (!now || typeof place !== 'number') continue;
      const left = moves.filter(m => m.from === cell).flatMap(m => m.places ?? []), landed = new Set(moves.filter(m => m.to === cell).flatMap(m => m.landsAt ?? Array.from({length: m.count}, (_, i) => i)));
      const nth = place - left.filter(at => at >= 0 && at < place).length, open = Array.from({length: now.count + 1}, (_, at) => at).filter(at => !landed.has(at));
      if (open[nth] !== undefined && open[nth] !== place) card.liesAt(open[nth]);
    }
  }

  /** Where a spot is on the page now, and what stands there. */
  private placeOf(board: HTMLElement, spot: EffectSpot): Place {
    const cell = spot.cell == null ? null : this.cell(board, spot.cell);
    if (cell) {
      const cards = this.table.cell(spot.cell!), spread = !!cards?.cards;
      const nth = spot.place ?? (spread && cards!.cards!.length !== 1 ? null : 0), lying = nth === null ? null : this.lying(board, spot.cell!, nth);
      const front = nth === null ? null : this.awayFrom(spot.cell!, nth);
      if (front?.front) return {...front.spot(), el: front.el};
      const el = nth === null ? null : spread ? placedAt(cell, nth) : pileCard(cell, nth) ?? pileCard(cell, 0);
      if (lying && el) return {...lying.spot, el};
      const r = cell.getBoundingClientRect();
      return {x: r.left + r.width / 2, y: r.top + r.height / 2, width: r.width, height: r.height};
    }
    // A plate is small: what plays there is as big as on a card
    const el = this.table.spotOf(spot.player ?? null, spot.variable ?? null), r = (el ?? board).getBoundingClientRect(), size = Math.min(72, Math.max(56, r.height));
    return {x: r.left + r.width / 2, y: r.top + r.height / 2, width: size, height: size, el: el ?? undefined};
  }

  /** What stands at a place as a picture of its own in the air, the real one unseen until it is back; null: nothing to take. */
  private pictureOf(place: Place, look: ResolvedAppearance): { el: HTMLElement, back(): void, renew(): void } | null {
    const real = place.el;
    if (!real) return null;
    const front = [...this.early.values()].find(one => one.front && one.el === real);
    const shown = () => front?.look ?? real.querySelector<HTMLElement>('.card');
    const card = shown(), box = real.getBoundingClientRect(), spot: Spot = {...place, rotate: place.rotate ?? 0};
    const el = document.createElement('div');
    const {width, height} = card ? place : box;
    Object.assign(el.style, {
      position: 'absolute', left: `${place.x - width / 2}px`, top: `${place.y - height / 2}px`, width: `${width}px`, height: `${height}px`, rotate: `${spot.rotate}deg`,
      filter: 'drop-shadow(0 6px 7px rgba(0,0,0,.32))',
    } as Partial<CSSStyleDeclaration>);
    const copy = () => {
      if (card) {
        const side = this.side(null, look, settledCopy(shown() ?? card, spot.width), spot);
        Object.assign(side.style, {position: 'absolute', inset: '0'});
        return side;
      }
      const same = real.cloneNode(true) as HTMLElement;
      Object.assign(same.style, {position: 'absolute', inset: '0', left: '0', top: '0', transform: 'none'});
      return same;
    };
    el.append(copy());
    this.air().append(el);
    // (a card on the board has a class for it, a plate or a card in front only its style)
    const lies = card && !front;
    if (lies) {
      real.classList.add('in-flight');
      this.hidden.add(real);
    } else real.style.opacity = '0';
    return {
      el, renew: () => el.replaceChildren(copy()),
      back: () => {
        el.remove();
        real.classList.remove('in-flight');
        this.hidden.delete(real);
        if (!lies) real.style.opacity = '';
      },
    };
  }

  private showLater(cells: CellCards[]) {
    if (!this.skipping) this.table.show(cells);
  }

  /**
   * Every card this step flies, with where it is now and how it looks there. A move between two piles flies as a
   * small stack (`flying`, the server's count); any other move flies each of its cards.
   */
  private flightsOf(board: HTMLElement, moves: CardMotion[]): Flight[] {
    const flights: Flight[] = [], taken = new Set<EarlyCard>();
    for (const motion of moves) {
      if (!this.cell(board, motion.from) || !this.cell(board, motion.to!)) continue;
      const flying = Math.max(1, Math.min(motion.flying || motion.count, motion.count));
      const spread = !!this.table.cell(motion.from)?.cards;
      for (let k = 0; k < flying; k++) {
        // In landing order: the last card is the one that ends on top
        const nth = motion.count - flying + k;
        const place = motion.places?.[nth] ?? (spread ? k : 0);
        const start = this.lying(board, motion.from, place, taken) ?? {spot: boxSpot(this.cell(board, motion.from)!), look: null, up: false};
        if (start.early) taken.add(start.early);
        const known = (card: Card | null | undefined) => card?.id ? card : null;
        const face = known(motion.cards?.[nth] ?? (nth === motion.count - 1 ? motion.card : null)), onWay = known(motion.faces?.[nth]);
        // (a card from under a pile's top one, whose face nobody told this player, is drawn as a back)
        if (!start.look && !face && !onWay) start.up = false;
        flights.push({motion, from: motion.from, to: motion.to!, spread, place, start, face, onWay, landsAt: motion.landsAt?.[nth] ?? null, picks: motion.picker === nth});
      }
    }
    return flights;
  }

  /** Works out every flight's way from where it starts to where it ends, as one picture (shared/card-moves). */
  private plan(flights: Flight[], dealt: Set<number>): { moves: Move[], ways: Map<MovingCard, Way> } {
    const moves = new Map<CardMotion, Move>();
    const cards = new Map<Flight, MovingCard>();
    for (const flight of flights) {
      const {motion} = flight;
      const early = !!flight.start.early;
      const card: MovingCard = {
        from: flight.start.spot, to: flight.end!, lies: flight.start.up, lands: this.landsUp(flight),
        way: motion.faces ? !!flight.onWay : undefined, offPile: !!motion.offPile && !early, place: flight.place, left: early, picks: flight.picks,
        look: {leaves: motion.leaves, travels: motion.travels, lands: motion.lands},
      };
      cards.set(flight, card);
      if (!moves.has(motion)) {
        moves.set(motion, {
          from: motion.from, to: motion.to!, part: motion.part ?? 0, swap: !!motion.swap, spread: !!motion.spread,
          ownPlaces: !!motion.landsAt, dealt: dealt.has(motion.to!), stack: !motion.landsAt && motion.count > STACK_OF, sound: motion.sound,
          hushed: motion.hushed, animation: motion.animation, cards: [],
        });
      }
      moves.get(motion)!.cards.push(card);
    }
    const all = [...moves.values()], ways = planStep(all, seenPart(this.table.board())), waits = waiting(all, ways);
    cards.forEach((card, flight) => Object.assign(flight, {way: ways.get(card), waits: waits.get(card)}));
    return {moves: all, ways};
  }

  /**
   * This player sees its face where it lands. Of a pile only the top card is told: the others go down under it as they
   * were seen when the pile lies open.
   */
  private landsUp(flight: Flight): boolean {
    return !!flight.face || !!flight.target?.querySelector('.card:not(.back)') || (!!flight.open && (flight.start.up || !!flight.onWay));
  }

  /** The card that is away from this place; one in front whose place nobody told came from anywhere in its cell (but `taken`). */
  private awayFrom(cell: number, place: number, taken?: Set<EarlyCard>): EarlyCard | undefined {
    const told = this.early.get(`${cell}:${place}`), untold = `${cell}:?${place}`, free = (card?: EarlyCard) => card && !taken?.has(card) ? card : undefined;
    return free(told) ?? free(this.early.get(untold)) ?? [...this.early.values()].find(card => card.front && card.lay.cell === cell && typeof card.lay.place !== 'number' && free(card));
  }

  /** Where a card lies on the board right now and how it looks: by its place in a spread-out cell, or a pile's card. */
  private lying(board: HTMLElement, cellId: number, place: number, taken?: Set<EarlyCard>): Lying | null {
    const early = this.awayFrom(cellId, place, taken);
    // (one that somebody holds stays in their hand: what leaves this place now is another card)
    if (early && !early.held) return {spot: early.spot(), look: early.look, up: early.up, early};
    const cell = this.cell(board, cellId);
    if (!cell) return null;
    if (this.table.cell(cellId)?.cards) {
      const el = placedAt(cell, place);
      const look = el?.querySelector<HTMLElement>('.card') ?? null;
      return el && {spot: spotOf(el), look, up: !!look && !look.classList.contains('back')};
    }
    const own = pileCard(cell, place), card = (own ?? pileCard(cell, 0))?.querySelector<HTMLElement>('.card');
    // (a copy: the pile's one element may show its next card by the time this one flies). Under a pile's top card nothing
    // is known of how a card looks but its side, unless it shows through
    return card ? {spot: spotOfCard(card), look: own ? card.cloneNode(true) as HTMLElement : null, up: !card.classList.contains('back')} : null;
  }

  /** Finds the place a card lands on, on the board as this step leaves it. */
  private aim(board: HTMLElement, flight: Flight) {
    const cell = this.cell(board, flight.to)!;
    flight.target = flight.landsAt !== null ? placedAt(cell, flight.landsAt) : null;
    flight.end = flight.target ? restSpot(flight.target) : boxSpot(cell);
  }

  /** Draws the card that flies, where it lies now; the real one waits unseen on its new place. */
  private lift(flight: Flight, look: ResolvedAppearance) {
    const target = flight.target;
    if (target) {
      target.classList.add('in-flight');
      this.hidden.add(target);
    }
    // Its face as it is seen where it lands, else on its way, else where it lay; its back as it lay, or a card back
    const seen = target?.querySelector<HTMLElement>('.card:not(.back)') ?? null;
    const {start} = flight, known = flight.face ?? flight.onWay;
    const lay = (up: boolean) => start.up === up ? start.look : null;
    const face = () => seen ? this.side(null, look, seen, start.spot) : known ? this.side(known, look, null, start.spot) : this.side(null, look, lay(true), start.spot);
    const back = () => this.side(null, look, lay(false), start.spot);
    const landsUp = this.landsUp(flight);
    flight.airs = flight.way!.acts.map((act, i) => {
      const first = i ? landsUp : start.up;
      const air = new AirCard(this.air(), act.start, widestOf(act.start, act.legs), first ? face() : back(), act.turns.length ? (first ? back() : face()) : null);
      air.waits(i ? null : flight.waits!);
      return air;
    });
  }

  private async fly(flight: Flight, cells: CellBox[], speed: number): Promise<void> {
    const {airs, way, target} = flight as Required<Flight>;
    const runs = way.acts.flatMap((act, i) => airs[i].play(act, speed, way.over));
    for (const act of way.acts) {
      if (act.hits === null) continue;
      const at = (act.wait + act.hits) * speed, {x, y, width} = flight.end!;
      runs.push(impact(this.air(), x, y, width, at, speed));
      runs.push(...around(flight.end!, cells).map(el => shake(el, Math.max(2, width * .05), at, 260 * speed)));
    }
    // It has landed when its last act is over; what still glows or falls away around it ends by itself
    runs.forEach(run => void this.track(run));
    await this.inStep(way.lands * speed);
    if (target) {
      // Landed on its own place: the real card takes over
      target.classList.remove('in-flight');
      this.hidden.delete(target);
    }
    // On a pile it lies until the pile itself shows it (playStep); else it is there, or moved on within the same step
    if (target || flight.landsAt !== null) airs.forEach(air => air.remove());
  }

  /**
   * A hand dealt from nothing (fillHand): each card flies to its place among those that are there by then, and those move
   * over as the next one lands.
   */
  private fill(cellId: number, flights: Flight[]) {
    // (a card that comes without a flight lies where it belongs from the start: then the others go straight to theirs too)
    if (flights.length < 2 || flights.length !== this.table.cell(cellId)?.cards?.length) return;
    const places = fillHand(flights.map(flight => ({to: flight.end!, place: flight.landsAt!, lands: flight.way!.lands})));
    flights.forEach((flight, i) => {
      flight.rest = flight.end;
      flight.end = {...flight.end!, ...places[i][0]};
      flight.room = places[i];
    });
  }

  /** The real card, from the moment it has landed in a hand that is still being dealt: it makes room for each one after it. */
  private makeRoom({target, rest, room}: Flight, speed: number): Animation | null {
    if (!target || !rest || !room || room.length < 2) return null;
    const from = room[0].at, all = room[room.length - 1].at - from, frames: Keyframe[] = [];
    const lies = (nth: number, at: number, easing: string): Keyframe => ({
      offset: Math.min(1, (at - from) / all), easing,
      translate: `${room[nth].x - rest.x}px ${room[nth].y - rest.y}px`, rotate: `${room[nth].rotate - rest.rotate}deg`,
    });
    room.slice(0, -1).forEach(({at}, nth) => {
      const until = room[nth + 1].at, moves = Math.min(MOVE_MS.dealRoom, until - at);
      if (moves < until - at) frames.push(lies(nth, at, 'linear'));
      // (one after the other without a rest is one even movement)
      frames.push(lies(nth, until - moves, moves < MOVE_MS.dealRoom ? 'linear' : 'ease-in-out'));
    });
    return target.animate([...frames, lies(room.length - 1, room[room.length - 1].at, 'linear')], {delay: from * speed, duration: all * speed, fill: 'backwards'});
  }

  /** A pile gets thinner while its cards leave, thicker while cards land on it (the edge under it, grid.component). */
  private thin(board: HTMLElement, id: number, after: CellCards, flights: Flight[], leaves: number, speed: number) {
    const edge = this.cell(board, id)?.querySelector<HTMLElement>('.pile-edge i');
    const was = this.table.cell(id), before = was ? edgeOf(was) : 0, now = edgeOf(after);
    if (!edge || before === now) return;
    const lands = flights.filter(flight => flight.to === id).map(flight => flight.way!.lands * speed);
    const from = lands.length ? Math.min(...lands) : 0, to = Math.max(leaves, ...lands);
    if (to - from < 80) return;
    const thins = edge.animate([{translate: `0 ${before}%`}, {translate: `0 ${now}%`}], {delay: from, duration: to - from, fill: 'both'});
    // The pile itself is drawn with its new count by then
    void this.track(thins).then(() => thins.cancel());
  }

  /** Somebody else looked at a card this player can't see: it lifts, an eye on it. Which card isn't told: an eye on the cell. */
  private async peek(board: HTMLElement, cellId: number, index: number | null, speed: number, lifts: boolean) {
    const cell = this.cell(board, cellId);
    if (!cell || this.skipping) return;
    const spread = !!this.table.cell(cellId)?.cards;
    const real = index === null ? null : spread ? placedAt(cell, index) : pileCard(cell, index);
    const spot = (real && this.lying(board, cellId, index!)?.spot) ?? boxSpot(cell);
    const seen = this.track(peekMark(this.air(), spot.x, spot.y - spot.width * .16, spot.width, speed));
    await (real && lifts ? this.track(peekLift(real, spot.width, speed)) : seen);
  }

  /**
   * v0.56: a card leaves its place before the server has answered: it flies off on a tap (flyTo) or follows a finger
   * (follow). The server still decides: its answer (play) takes the card over where it is by then; when nothing comes of
   * it, back() returns it. Null: it can't be taken here (not drawn, or a face-up pile whose next card isn't known; one that
   * shows through is).
   */
  take(cellId: number, place: number, look: ResolvedAppearance, speed: number): EarlyCard | null {
    const board = this.table.board();
    const lying = board && !this.early.has(`${cellId}:${place}`) ? this.lying(board, cellId, place) : null;
    const from = board && this.cell(board, cellId);
    if (!board || !lying?.look || !from) return null;
    const spread = !!this.table.cell(cellId)?.cards;
    const more = (this.table.cell(cellId)?.count ?? 1) > 1, through = !!this.table.cell(cellId)?.under;
    if (!spread && more && lying.up && !through) return null;
    const real = spread ? placedAt(from, place) : more && !through ? null : pileCard(from, 0);
    const start = poseOf(lying.spot);
    const air = new AirCard(this.air(), start, start.width * 1.12, this.side(null, look, lying.look, lying.spot));
    air.el.style.zIndex = '400';
    const card = this.awayCard({air, real, up: lying.up, lying: lying.spot, look: lying.look, cell: cellId, place, spread, speed});
    card.flyTo = (toCell, fast = false) => {
      const target = this.cell(this.table.board()!, toCell);
      if (!target) return;
      const to = boxSpot(target), at = card.spot();
      const way = planStep([{
        from: cellId, to: toCell, part: 0, swap: false, spread, ownPlaces: true, animation: fast ? SHOWN.fast : SHOWN.usual,
        cards: [{from: at, to: {...to, width: Math.min(to.width, lying.spot.width * 1.2)}, lies: true, lands: true, offPile: !spread && more, look: {}}],
      }], seenPart(this.table.board())).values().next().value!;
      card.runs = air.play(way.acts[0], speed, 0);
      this.sounds?.play('card.slide');
    };
    return card;
  }

  /** A card that is away from its place though nothing moved it (yet): a tap, a finger, or it is shown in front (v0.59). */
  private awayCard({air, real, up, lying, look, cell: cellId, place, spread, speed}: {
    air: AirCard, real: HTMLElement | null, up: boolean, lying: Spot, look: HTMLElement, cell: number, place: number | string, spread: boolean, speed: number
  }): EarlyCard {
    const HELD = ['in-flight', 'held-up'];
    real?.classList.add('in-flight');
    const width = Math.min(lying.width, air.drawn.width);
    let values: CardValues | null = null;
    const now = () => {
      const m = new DOMMatrix(getComputedStyle(air.el).transform);
      return {x: air.drawn.x + m.e, y: air.drawn.y + m.f, width: air.drawn.width * (Math.hypot(m.a, m.b) || 1), rotate: Math.atan2(m.b, m.a) * 180 / Math.PI};
    };
    const go = (to: Pose, ms: number) => (air.lower(ms), air.el).animate([{transform: transformOf(now(), air.drawn), zIndex: 400}, {transform: transformOf(to, air.drawn), zIndex: 400}],
      {duration: ms * speed, easing: 'cubic-bezier(.3,.7,.2,1)', fill: 'forwards'});
    let key = `${cellId}:${place}`;
    const card: EarlyCard = {
      el: air.el, runs: [], front: false, turned: false, moved: false, go,
      look: look.cloneNode(true) as HTMLElement, up, gone: false, held: false, waits: false, lay: {cell: cellId, place: place as number},
      spot: () => {
        const at = now();
        return {...at, height: at.width * 4 / 3};
      },
      liesAt: at => {
        if (this.early.get(key) === card) this.early.delete(key);
        key = `${cellId}:${at}`;
        card.lay.place = at;
        this.early.set(key, card);
      },
      shows: (picture, shown, wide) => {
        card.look = picture;
        // (its change is seen here, so it isn't played on the real one too: held-up)
        real?.classList.add('held-up');
        values?.destroy();
        values = shown?.length ? ownValuesOn(picture, roomCardShows(), shown, wide) : null;
      },
      changes: (shown, slower) => {
        if (shown && values && !sameValues(values.now, shown.filter(isThere))) values.play(roomCardShows(), shown, slower);
      },
      isNow: el => {
        if (el === real) return;
        real?.classList.remove(...HELD);
        real = el;
        real.classList.add(...HELD);
      },
      turnsTo: (side, seen, ms) => {
        card.up = seen;
        card.turned = false;
        return air.turnTo(side, ms);
      },
      flyTo: () => undefined,
      follow: (x, y) => air.el.style.transform = transformOf({x, y, width: width * 1.1, rotate: 0}, air.drawn),
      drop: () => {
        if (card.gone) return;
        card.gone = true;
        if (this.early.get(key) === card) this.early.delete(key);
        card.runs.forEach(run => run.cancel());
        values?.destroy();
        air.remove();
        real?.classList.remove(...HELD);
      },
      back: async () => {
        if (card.gone) return;
        card.held = card.waits = false;
        const home = real?.isConnected ? spread ? restSpot(real) : boxSpot(this.cell(this.table.board()!, cellId)!) : lying;
        if (card.turned) air.turnOver(0, HOME_MS * speed, true);
        // (dropped meanwhile, its way ends too: nobody waits for it, not even in a tab nobody sees)
        const way = go(poseOf(home), HOME_MS);
        card.runs.push(way);
        await way.finished.catch(() => undefined);
        card.drop();
        this.tidy();
      },
    };
    this.early.set(key, card);
    return card;
  }

  /** A card that can't be played: it shakes where it lies. */
  refuse(cellId: number, place: number) {
    const board = this.table.board(), cell = board && this.cell(board, cellId);
    const real = !cell ? null : this.table.cell(cellId)?.cards ? placedAt(cell, place) : pileCard(cell, place);
    if (real) shake(real, Math.max(4, real.offsetWidth * .07));
  }

  /** The cards that left early and fly on in this step are drawn by their real flights now. */
  private dropEarly(flights: Flight[]) {
    for (const {start} of flights) if (start.early && !start.early.held) start.early.drop();
  }

  /** One card turning over where it lies: the old side turns to its edge, the new side turns in from the edge. (`speed` 0: it simply shows it.) */
  private async flip(board: HTMLElement, motion: CardMotion, old: Lying | null, look: ResolvedAppearance, speed: number) {
    const cell = this.cell(board, motion.from);
    const index = motion.index ?? 0;
    const spread = !!this.table.cell(motion.from)?.cards;
    const real = !cell ? null : spread ? placedAt(cell, index) : pileCard(cell, index);
    if (!real || !old || this.skipping) return;
    const heard = () => this.sounds?.play(this.sounds.has('card.turn') ? 'card.turn' : 'card.slide', 0, undefined, motion.sound ?? undefined);
    const now = real.querySelector<HTMLElement>('.card');
    if (old.early?.front) {
      const card = old.early, up = !!now && !now.classList.contains('back');
      card.isNow(real);
      // (whoever saw its face already sees nothing new: it only stays so)
      if (card.up && up) return void (card.turned = false);
      const side = this.side(null, look, now, old.spot), picture = side.firstElementChild as HTMLElement;
      heard();
      const runs = card.turnsTo(side, up, FLIP_MS * speed);
      card.shows(picture, up ? this.cardAt(card.lay)?.shows : null, old.spot.width);
      await Promise.all(runs.map(run => this.track(run)));
      return;
    }
    heard();
    if (!speed) return;
    real.classList.add('in-flight');
    this.hidden.add(real);
    const air = new AirCard(this.air(), poseOf(old.spot), 0, this.side(null, look, old.look, old.spot), this.side(null, look, now, old.spot));
    this.glides.along(motion.from, index, air.el, old.spot);
    await Promise.all(air.turnOver(0, FLIP_MS * speed).map(run => this.track(run)));
    real.classList.remove('in-flight');
    this.hidden.delete(real);
    air.remove();
  }

  /** The cards of a cell are shuffled (`speed` 0: nothing is seen of it). */
  private async riffle(board: HTMLElement, {from: cellId, sound}: CardMotion, look: ResolvedAppearance, speed: number) {
    const cell = this.cell(board, cellId);
    const spread = cell ? Array.from(cell.querySelectorAll<HTMLElement>('app-cell-cards .placed')) : [];
    // (a spread-out cell is shuffled in silence, but for a sound its step names)
    const own = sound && this.sounds?.has(sound) ? sound : undefined, heard = (at = 0) => this.sounds?.play('card.shuffle', at, undefined, own);
    if (own && spread.length > 1 || !speed && spread.length < 2) heard();
    if (!speed) return;
    const duration = SHUFFLE_MS * speed;
    let animations: Animation[];
    if (spread.length > 1) {
      // A spread-out cell (a fan, a row) closes into a loose stack in its middle and opens again: one smooth
      // move for all its cards. A hand the viewer sees slides to its new order meanwhile (cell-cards), so it
      // opens already shuffled. translate and rotate are their own properties, so the layout's place and turn stay.
      const host = spread[0].parentElement!;
      const turns = spread.map(el => Number(el.getAttribute('data-rotate')) || 0);
      const middle = turns.reduce((sum, turn) => sum + turn, 0) / turns.length;
      animations = spread.map((el, index) => {
        const x = (host.clientWidth / 2 - (parseFloat(el.style.left) + el.offsetWidth / 2)) * CLOSE;
        const y = (host.clientHeight / 2 - (parseFloat(el.style.top) + el.offsetHeight / 2)) * CLOSE;
        const open = {translate: '0px 0px', rotate: '0deg', easing: 'ease-in-out'};
        const closed = {translate: `${x}px ${y}px`, rotate: `${(middle - turns[index]) * CLOSE}deg`, easing: 'ease-in-out'};
        return el.animate([open, {...closed, offset: 0.4}, {...closed, offset: 0.6}, open], {duration});
      });
    } else {
      // A pile splits in two and weaves back, drawn with a few card backs; the pile itself waits unseen
      const pile = cell && this.lying(board, cellId, 0);
      const real = cell && pileCard(cell, 0), edge = cell?.querySelector<HTMLElement>('.pile-edge'), under = cell?.querySelector<HTMLElement>('.under');
      if (!pile || !real) return;
      const count = this.table.cell(cellId)?.count ?? 2;
      const ways = weaveWays(pile.spot, Math.max(2, Math.min(WEAVE_OF, count)), seenPart(board));
      const ticks = weaveTicks(ways, speed);
      if (own) heard(ticks[0]); else this.sounds?.shuffle(ticks);
      const airs = ways.map((way, i) => {
        // (a shadow under a few of them: a dozen on one spot make a black hole)
        const air = new AirCard(this.air(), way.acts[0].start, 0, this.side(null, look, pile.up ? null : pile.look, pile.spot), null, i % 6 === 0);
        air.el.style.zIndex = `${way.over}`;
        return air;
      });
      for (const el of [real, edge, under]) {
        if (!el) continue;
        el.classList.add('in-flight');
        this.hidden.add(el);
      }
      await Promise.all(ways.map((way, i) => this.track(airs[i].play(way.acts[0], speed, way.over)[0])));
      for (const el of [real, edge, under]) {
        el?.classList.remove('in-flight');
        if (el) this.hidden.delete(el);
      }
      airs.forEach(air => air.remove());
      return;
    }
    await Promise.all(animations.map(animation => this.track(animation)));
  }

  /**
   * The browser starts each animation when it gets to it, a frame apart at times. A step's flights and the piles that
   * wait for them run on one clock: all of them start in the next frame drawn.
   */
  private startTogether() {
    const starting = this.starting;
    this.starting = [];
    requestAnimationFrame(() => starting.filter(a => this.running.has(a) && a.playState === 'running')
      .forEach(a => a.startTime = document.timeline.currentTime));
  }

  /** Waits for an animation's end; finish() ends it at once. */
  private track(animation: Animation): Promise<void> {
    this.running.add(animation);
    this.starting.push(animation);
    return animation.finished.then(() => undefined, () => undefined).finally(() => {
      this.running.delete(animation);
      this.tidy();
    });
  }

  /**
   * Waits on the clock the flights of this step run on: a pile changes in the very frame its last card takes off
   * (a timer runs a frame or two off, and the card is then nowhere, or twice).
   */
  private inStep(ms: number): Promise<void> {
    return this.track(this.air().animate([], {duration: ms}));
  }

  private sleep(ms: number): Promise<void> {
    if (this.skipping) return Promise.resolve();
    return new Promise(resolve => {
      const wake = () => {
        clearTimeout(timer);
        this.sleeps.delete(wake);
        resolve();
      };
      const timer = setTimeout(wake, ms);
      this.sleeps.add(wake);
    });
  }

  /**
   * One side of a card in the air, for a card this big: a copy of how a card looks (`copy`), else the face of `card`,
   * else a card back. A copy brings its own ground, so a card without one (0.57) stays without.
   */
  private side(card: Card | null, look: ResolvedAppearance, copy: HTMLElement | null, at: Spot): HTMLElement {
    const side = document.createElement('div');
    const face = document.createElement('div');
    // A back: the player's own pick, else the game's own when it has one, else the game's or the default one
    const ownBack = card || copy ? null : buildOwnBackElement(look.cardBackPicked);
    face.className = 'flying-card' + (card || copy || ownBack ? '' : ` back back-${look.cardBack}`);
    Object.assign(face.style, {
      position: 'absolute', inset: '0', borderRadius: '8% / 6%', overflow: 'hidden', boxSizing: 'border-box', containerType: 'inline-size',
    } as Partial<CSSStyleDeclaration>);
    if (!copy) face.style.background = '#fdfaf2';
    if (copy) {
      const same = copy.cloneNode(true) as HTMLElement;
      ownIds(same);
      Object.assign(same.style, {
        width: '100%', height: '100%', margin: '0', transform: 'none', translate: 'none', rotate: 'none', scale: 'none', transition: 'none', outline: 'none', boxShadow: 'none',
      });
      // (v0.59: a card that lies sideways flies so)
      face.classList.toggle('sideways', same.classList.contains('sideways'));
      face.appendChild(same);
    } else if (card) {
      const drawn = buildFaceElement(card, look.cardFace);
      Object.assign(drawn.style, {width: '100%', height: '100%', display: 'block'});
      face.appendChild(drawn);
      if (card.shows?.length) drawValuesOn(face, roomCardShows(), card.shows, at.width);
    } else if (ownBack) {
      face.appendChild(ownBack);
    }
    side.appendChild(face);
    return side;
  }

  /** The layer over the page that flying cards are drawn in. */
  private air(): HTMLElement {
    if (!this.layer) {
      this.stood = this.stands();
      this.layer = document.createElement('div');
      this.layer.className = 'motion-layer';
      Object.assign(this.layer.style, {position: 'fixed', inset: '0', zIndex: '1000', pointerEvents: 'none', isolation: 'isolate'} as Partial<CSSStyleDeclaration>);
      document.body.appendChild(this.layer);
    }
    return this.layer;
  }

  /** No card is in the air any more: every real one shows. */
  private clear() {
    this.hidden.forEach(el => el.classList.remove('in-flight'));
    this.hidden.clear();
    if (this.skipping) this.running.clear();
    this.sleeps.clear();
    if (this.skipping) {
      this.dark?.el.remove();
      this.dark = null;
    }
    this.tidy();
  }

  /**
   * The layer goes once nothing is drawn in it any more: a card that left on a tap may still be on its way, and what a
   * card left behind (the ring of a slam, the last sparks) ends by itself.
   */
  private tidy() {
    if (this.running.size || this.early.size || (this.playing && !this.skipping)) return;
    this.layer?.remove();
    this.layer = null;
  }

  /** Where the board stands on the page: its first cell. */
  private stands(): DOMRect | null {
    return this.table.board()?.querySelector('[data-cell-id]')?.getBoundingClientRect() ?? null;
  }

  private cell(board: HTMLElement, id: number): HTMLElement | null {
    return board.querySelector(`[data-cell-id="${id}"]`);
  }
}

/** One step of an update: what moved, and the cells as it leaves them. */
interface Step {
  number: number;
  motions: CardMotion[];
  cells: CellCards[];
  sorted: boolean;
  /** How cards that change places are shown (animations.ts, SHOWN), and what is heard then. */
  sorting: number;
  sortSound: string | null;
  /** Hands dealt from nothing. */
  opens: number[];
  /** How long its changing values get, once its cards have landed. */
  values: number;
  /** Values on its cards change, whether or not something waits for it. */
  valuesChange: boolean;
  /** The values outside the cards it changes. */
  scores: VariableValue[] | null;
}

/** A card on the board: where it lies and how it looks (null: not known, a card back). */
interface Lying {
  spot: Spot;
  look: HTMLElement | null;
  /** This player sees its face there. */
  up: boolean;
  /** It is already on its way (a tap, in front), so it doesn't lie there any more. */
  early?: EarlyCard;
}

/** A card that left its place before the server has answered (take). */
export interface EarlyCard {
  /** What is seen of it now. */
  look: HTMLElement;
  up: boolean;
  /** It is drawn no more: its real flight took it over, or the board shows it again. */
  gone: boolean;
  /** It is in the player's hand: updates leave it alone. */
  held: boolean;
  /** The server has been asked about it: an update that isn't its answer leaves it where it is. */
  waits: boolean;
  /** v0.59: it is shown in front, by a step; `turned`: its face came up for it; `moved`: it went aside. */
  front: boolean;
  turned: boolean;
  moved: boolean;
  /** What is drawn of it, and what moves it now. */
  el: HTMLElement;
  runs: Animation[];
  /** In front: `picture` is what it shows, with these values on it, that may change on it. */
  shows(picture: HTMLElement, values: ShownValue[] | null | undefined, width: number): void;
  changes(values: ShownValue[] | null | undefined, slower: number): void;
  /** This is the card on the table it stands for, by now. */
  isNow(real: HTMLElement): void;
  /** It turns over where it is, to this side (`seen`: its face). */
  turnsTo(side: HTMLElement, seen: boolean, ms: number): Animation[];
  /** It goes to this place of the page and stays there. */
  go(to: Pose, ms: number): Animation;
  /** Where it lies on the table while it is away. */
  lay: { cell: number, place: number };
  spot(): Spot;
  /** The card lies at this place of its cell by now. */
  liesAt(place: number): void;
  flyTo(cell: number, fast?: boolean): void;
  /** Its middle goes to this point of the screen. */
  follow(x: number, y: number): void;
  drop(): void;
  /** Nothing came of it: it goes back where it lies. */
  back(): Promise<void>;
}

/** A cell of the board and where it is on the page. */
interface CellBox {
  el: HTMLElement;
  box: DOMRect;
}

/** One card's way through the air. */
interface Flight {
  motion: CardMotion;
  from: number;
  to: number;
  /** It leaves a spread-out cell, from this place (0 = top). */
  spread: boolean;
  place: number;
  start: Lying;
  /** Its place in a spread-out cell it lands in (null: a pile). */
  landsAt: number | null;
  /** The card when this player sees it where it lands, and when they see it on a way that shows it. */
  face: Card | null;
  onWay: Card | null;
  /** It is the one that picks up the others. */
  picks: boolean;
  /** It goes to a pile that lies open afterwards. */
  open?: boolean;
  /** Where it ends, its way, how it lies until it sets off (null: not drawn), the real card it becomes, and the cards drawn for it (two when it goes here and comes in there). */
  end?: Spot;
  way?: Way;
  waits?: number | null;
  target?: HTMLElement | null;
  airs?: AirCard[];
  landed?: Promise<void>;
  /** In a hand dealt from nothing: its place in the full hand, and those it has until the last card is there (fillHand). */
  rest?: Spot;
  room?: MadeRoom[];
}

/** The cells next to the one a card slams down on: they feel it. */
function around({x, y, width}: Spot, cells: CellBox[]): HTMLElement[] {
  return cells.filter(({box}) => Math.hypot(box.left + box.width / 2 - x, box.top + box.height / 2 - y) < width * 3 + Math.max(box.width, box.height) / 2)
    .map(({el}) => el);
}

function isMove(m: CardMotion): boolean {
  return m.kind === CardMotionKind.Move && m.to !== null && m.to !== undefined && m.from !== m.to;
}

/** The update's steps in order: those that moved something and those that only changed what a cell shows. */
function stepsOf(motions: CardMotion[], steps: TableStepView[]): Step[] {
  const all = new Map<number, Step>();
  const at = (number: number) => {
    if (!all.has(number)) all.set(number, {number, motions: [], cells: [], sorted: false, sorting: 0, sortSound: null, opens: [], values: 0, valuesChange: false, scores: null});
    return all.get(number)!;
  };
  motions.forEach(motion => at(motion.step).motions.push(motion));
  steps.forEach(step => Object.assign(at(step.step), {
    cells: step.cells, sorted: step.sorted, sorting: step.sorting ?? 0, sortSound: step.sortSound ?? null, opens: step.opens ?? [],
    values: step.values ?? 0, valuesChange: !!step.valuesChange, scores: step.scores ?? null,
  }));
  return [...all.values()].sort((a, b) => a.number - b.number);
}

let backs = 0;

/**
 * Gives the face-down cards of a cell a name of the browser's own (Card.back), so a card that stays keeps its element
 * and slides, and the one that left is the one that goes. `left`: the places cards left (in `old`); `landed`: the
 * places cards arrived on (in `now`). The cards in between are the same ones in the same order.
 */
export function nameBacks(old: Card[] | null | undefined, now: Card[], left = new Set<number>(), landed = new Set<number>()) {
  const stayed = (old ?? []).filter((_, place) => !left.has(place));
  const here = now.filter((_, place) => !landed.has(place));
  now.forEach((card, place) => {
    if (card.id) return;
    // Counted from the bottom: where more left or arrived than was told, it was on top
    const before = landed.has(place) ? undefined : stayed[stayed.length - here.length + here.indexOf(card)];
    card.back = before && !before.id && before.back ? before.back : `back-${++backs}`;
  });
}

/**
 * A pile once the cards that leave it are gone and before those that come have landed: empty, or as much of the rest as this
 * player saw through them (v0.61). Null: nobody told what lies under them.
 */
function staysOf(old: CellCards, left: number, places: Set<number>): CellCards | null {
  if (!old.topCard) return null;
  if (left >= (old.count ?? 1)) return {...old, topCard: null, under: null, count: 0};
  const seen = old.under ? cardsOnTable(old) : [], stay = seen.filter((_, place) => !places.has(place));
  return stay.length && stay.length < seen.length ? {...old, topCard: stay[0], under: stay.length > 1 ? stay.slice(1) : null, count: old.count! - left} : null;
}

/** Where a card of a spread-out cell is seen now, also while it slides (cell-cards writes its turn in data-rotate). */
function spotOf(placed: HTMLElement): Spot {
  const r = placed.getBoundingClientRect();
  return {
    x: r.left + r.width / 2, y: r.top + r.height / 2, width: placed.offsetWidth, height: placed.offsetHeight,
    rotate: Number(placed.getAttribute('data-rotate')) || 0,
  };
}

function spotOfRect(r: DOMRect): Spot {
  return {x: r.left + r.width / 2, y: r.top + r.height / 2, width: r.width, height: r.height, rotate: 0};
}

/** Where a drawn card is, as big as it is when it doesn't lie on its side. */
function spotOfCard(card: HTMLElement): Spot {
  return {...spotOfRect(card.getBoundingClientRect()), width: card.offsetWidth, height: card.offsetHeight};
}

/** Where a pile's card lies in its cell: as big as fits, 3:4, in the middle. */
function boxSpot(cell: HTMLElement): Spot {
  const r = cell.getBoundingClientRect();
  const height = Math.min(r.height, r.width * 4 / 3);
  const width = height * 3 / 4;
  return spotOfRect(new DOMRect(r.left + (r.width - width) / 2, r.top + (r.height - height) / 2, width, height));
}
