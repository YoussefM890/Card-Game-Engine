import {Injectable, NgZone, computed, inject, signal} from '@angular/core';
import {Game} from "../namespace/classes/game";
import {ClockView, LAST_SOUND, TimerView, USUAL_LAST, heldAt, leftOf} from "../../shared/table-value/timers";
import {NO_SOUND, SoundService} from "../../shared/services/sound.service";

/** A started timer with what the game says of it, and when its time was told (this device's clock). */
export interface TableClock {
  key: string;
  view: TimerView;
  clock: ClockView;
  since: number;
}

/** So often (ms) the clocks are drawn while one runs; with less motion once a second is enough. */
const TICK = 100;

/**
 * v0.60: the timers of the game on this screen. The server keeps the time and says what is left whenever something changes;
 * between two of its messages each clock counts on by this device's own clock (which goes on while a phone sleeps, so a
 * phone that wakes up shows the right time at once). Nothing is decided here: a clock that shows 0 waits for the server.
 */
@Injectable({providedIn: 'root'})
export class TableClocksService {
  private readonly zone = inject(NgZone);
  private readonly sound = inject(SoundService);
  private readonly game = signal<Game | null>(null);

  /** The started ones this screen was told of (one that is shown nowhere: only when it limits this player's question, or has a sound for them). */
  readonly all = computed<TableClock[]>(() => {
    const game = this.game();
    if (!game?.started || game.ended) return [];
    return (game.clocks ?? []).flatMap(clock => {
      const view = game.timers?.find(t => t.timer.id === clock.id);
      return view ? [{key: `${clock.id}/${view.timer.each ? clock.player : ''}`, view, clock, since: game.receivedAt ?? Date.now()}] : [];
    });
  });

  /** The players who have a plate on the table (seat-plates says it): the others' clocks are shown in the turn bar. */
  readonly plates = signal<number[]>([], {equal: (a, b) => a.length === b.length && a.every((id, i) => id === b[i])});

  readonly inBar = computed(() => {
    const limit = this.limit()?.key;
    return this.all().filter(c => c.key !== limit && (c.view.place === 'turn bar' ||
      (c.view.place === 'player' && c.clock.player !== null && !this.plates().includes(c.clock.player))));
  });
  /** (One that limits the question is on the question's card, which stands there.) */
  readonly inMiddle = computed(() => this.all().filter(c => c.view.place === 'middle' && c.key !== this.limit()?.key));
  readonly onCells = computed(() => this.all().filter(c => c.view.place === 'cell' && c.view.timer.cell != null));

  /** The clocks shown at a player. */
  of(player: number): TableClock[] {
    return this.all().filter(c => c.view.place === 'player' && c.clock.player === player);
  }

  /** Who a clock runs for, when it isn't this viewer's own ("" then, and when it runs for nobody). */
  whose({clock}: TableClock): string {
    const game = this.game();
    if (clock.player === null || clock.forMe || !game) return '';
    return game.userAssignments?.find(a => a.playerId === clock.player)?.userName ?? game.players?.find(p => p.id === clock.player)?.role ?? '';
  }

  /** This player is asked (else the question on screen waits for others). */
  private readonly asked = computed(() => !!this.game()?.question?.field);

  /** The one that limits the question on screen: the game's, or the own one of who is asked (seen by the others while only that one runs). */
  readonly limit = computed<TableClock | null>(() => {
    const id = this.game()?.question?.timerId;
    const all = id == null ? [] : this.all().filter(c => c.clock.id === id);
    const own = this.asked() ? all.find(c => c.clock.forMe) : undefined;
    if (own || all.length === 1) return own ?? all[0];
    const running = all.filter(c => c.clock.runs);
    return running.length === 1 ? running[0] : null;
  });

  /** What to do once this player's time for the question on screen is up (play screen: send what they picked). */
  whenAnswerIsDue: (() => void) | null = null;
  private dueFor: number | null = null;

  private readonly faces = new Set<(now: number) => void>();
  private ticking: ReturnType<typeof setInterval> | null = null;
  /** The second each clock last ticked at. */
  private heard = new Map<string, number>();

  constructor() {
    if (typeof document !== 'undefined') document.addEventListener('visibilitychange', () => this.draw());
  }

  /** The play screen shows this game now (null: it was left). */
  show(game: Game | null) {
    this.game.set(game);
    if (!game?.question) this.dueFor = null;
    const running = this.all().some(c => c.clock.runs && c.clock.startsIn !== null);
    if (running && !this.ticking) this.zone.runOutsideAngular(() => this.ticking = setInterval(() => this.tick(), TICK));
    if (!running && this.ticking) {
      clearInterval(this.ticking);
      this.ticking = null;
    }
    this.heard = new Map([...this.heard].filter(([key]) => this.all().some(c => c.key === key)));
    this.draw();
  }

  /**
   * Cards move or an effect plays now, and what the server said with it is shown only after it: time stands from its first
   * moment, so the clocks shown stand too (else they would count on and then jump back). A question that has its answer is
   * gone already: a turn clock that limited it goes back to its place, one that ran only for it goes with it.
   */
  hold(next: Game) {
    const game = this.game(), now = Date.now();
    if (!game?.clocks?.length) return;
    const question = game.question?.number === next.question?.number ? game.question : null;
    const over = question ? null : game.question?.timerId;
    const clocks = game.clocks.filter(c => c.id !== over || next.clocks?.some(n => n.id === c.id && n.player === c.player));
    this.show({...game, question, clocks: clocks.map(c => heldAt(c, game.receivedAt ?? now, now)), receivedAt: now});
  }

  /** A clock face draws itself whenever the time moves; call the result when it goes away. */
  watch(face: (now: number) => void): () => void {
    this.faces.add(face);
    this.zone.runOutsideAngular(() => face(Date.now()));
    return () => this.faces.delete(face);
  }

  private draw() {
    const now = Date.now();
    this.zone.runOutsideAngular(() => this.faces.forEach(face => face(now)));
  }

  private tick() {
    this.draw();
    const now = Date.now();
    for (const c of this.all()) if (c.clock.forMe && c.clock.runs) this.hear(c, leftOf(c.clock, c.since, now));
    const limit = this.limit(), number = this.game()?.question?.number ?? null;
    if (!limit || !this.asked() || leftOf(limit.clock, limit.since, now) > 0) this.dueFor = null; // (asked again after Step back, or in another room)
    else if (number !== this.dueFor) {
      this.dueFor = number;
      this.zone.run(() => this.whenAnswerIsDue?.());
    }
  }

  /** One of its last seconds began: its player hears it. */
  private hear({key, view: {timer}}: TableClock, left: number) {
    const second = Math.ceil(left / 1000);
    if (this.heard.get(key) === second) return;
    const first = !this.heard.has(key);
    this.heard.set(key, second);
    if (first || second < 1 || second > (timer.last ?? USUAL_LAST) || document.visibilityState === 'hidden') return;
    const sound = timer.lastSound || LAST_SOUND;
    if (sound !== NO_SOUND) this.sound.playNamed(sound);
  }
}
