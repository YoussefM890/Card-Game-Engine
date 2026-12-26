import {Component, computed, effect, ElementRef, inject, input, OnDestroy, signal, untracked, viewChild} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {AirCard} from '../../../shared/card-moves/air-card';
import {Move, MovingCard, planStep} from '../../../shared/card-moves/moves';
import {Spot, widestOf} from '../../../shared/card-moves/path';
import {heardOf} from '../../../shared/card-moves/sounds';
import {GameFile} from '../../../shared/files/file-rules';
import {MakerFilesService} from '../../../shared/files/maker-files.service';
import {OwnSound, pictureOf} from '../../../shared/files/own-sound';
import {SoundService} from '../../../shared/services/sound.service';

/** How long the card rests between two flights. */
const REST_MS = 1100;
/** Bars in the sound's picture. */
const BARS = 160;

/**
 * v0.57: where in a sound its moment is (GameFile.moment). The sound as a picture with a line to drag, beside a card that
 * lands (or takes off) again and again and is heard exactly as at a table. Left alone, the app finds the moment.
 */
@Component({
  selector: 'app-moment-pick',
  imports: [MatIcon],
  templateUrl: './moment-pick.component.html',
  styleUrl: './moment-pick.component.scss',
})
export class MomentPickComponent implements OnDestroy {
  readonly given = input.required<GameFile & { id: string }>({alias: 'file'});
  /** The sound is there for cards that set off or are shuffled, not for one that lands. */
  readonly takesOff = input(false);
  /** The sound is there only for what lasts (a fire, a swap): left alone, it is heard from its start. */
  readonly goesOn = input(false);

  /** (the page makes a new list each time it is drawn: only what really changed counts) */
  private file = computed(() => this.given(), {equal: (a, b) =>
    a.id === b.id && a.hash === b.hash && a.src === b.src && a.moment === b.moment && a.volume === b.volume});
  private bytes = computed(() => ({hash: this.file().hash, src: this.file().src}), {equal: (a, b) => a.hash === b.hash && a.src === b.src});

  private maker = inject(MakerFilesService);
  private sounds = inject(SoundService);
  private table = viewChild<ElementRef<HTMLElement>>('table');
  private flying: AirCard | null = null;

  readonly bars = BARS;
  readonly sound = signal<OwnSound | null | undefined>(undefined);
  readonly shown = computed(() => {
    const sound = this.sound();
    return sound ? pictureOf(sound.buffer, BARS).map((loud, i) => ({x: i, height: Math.max(2, loud * 96)})) : [];
  });
  readonly seconds = computed(() => this.sound()?.buffer.duration ?? 1);
  /** Where the line is while it is dragged; the game changes when it is let go. */
  private dragged = signal<number | null>(null);
  readonly found = computed(() => (this.goesOn() ? this.sound()?.from : this.sound()?.moment) ?? 0);
  readonly moment = computed(() => Math.min(this.seconds(), this.dragged() ?? this.file().moment ?? this.found()));
  readonly byHand = computed(() => (this.dragged() ?? this.file().moment) != null);
  /** How far the line is from the left, in percent. */
  readonly place = computed(() => this.moment() / this.seconds() * 100);

  private asked = signal<'lands' | 'leaves' | null>(null);
  readonly what = computed(() => this.asked() ?? (this.takesOff() ? 'leaves' : 'lands'));
  readonly running = signal(true);
  private next: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    effect(() => {
      const file: GameFile = {kind: 'sound', ...this.bytes()};
      untracked(() => void this.sounds.soundOf(file).then(sound => this.sound.set(sound)));
    });
    effect(() => {
      const moves = this.running() && !!this.sound() && !!this.table();
      untracked(() => moves ? this.turn() : this.stop());
    });
  }

  ngOnDestroy() {
    this.stop();
  }

  /** "0.48 s" */
  readonly words = computed(() => `${this.moment().toFixed(2)} s`);

  drag(slider: HTMLInputElement) {
    this.dragged.set(Number(slider.value));
  }

  keep(slider: HTMLInputElement) {
    this.put(Number(slider.value));
  }

  nudge(seconds: number) {
    this.put(Math.min(this.seconds(), Math.max(0, this.moment() + seconds)));
  }

  /** Back to where the app hears it. */
  find() {
    this.put(null);
  }

  pick(what: 'lands' | 'leaves') {
    this.asked.set(what);
    this.running.set(true);
  }

  private put(moment: number | null) {
    this.dragged.set(null);
    this.maker.change(this.file().id, {moment: moment === null ? undefined : Math.round(moment * 1000) / 1000});
    this.running.set(true);
  }

  /** One flight, and the next one after a rest. */
  private turn() {
    this.stop();
    const table = this.table()?.nativeElement;
    if (!table) return;
    // The way a card flies at the table, and heard when it is heard there
    const card: MovingCard = {from: this.placeOf(table, 'from'), to: this.placeOf(table, 'to'), lies: true, lands: true, offPile: false, look: {}};
    const moves: Move[] = [{from: 1, to: 2, part: 0, swap: false, spread: false, ownPlaces: false, cards: [card]}];
    const ways = planStep(moves, {x: 0, y: 0, width: table.clientWidth, height: table.clientHeight}), way = ways.get(card)!;
    const side = document.createElement('div');
    side.className = 'flying';
    this.flying = new AirCard(table, way.acts[0].start, widestOf(way.acts[0].start, way.acts[0].legs), side);
    this.flying.play(way.acts[0], 1, way.over);
    const file = {...this.file(), moment: this.moment()};
    const heard = heardOf(moves, ways, 1).find(one => one.sound === (this.what() === 'lands' ? 'card.place' : 'card.slide'));
    this.sounds.rehearse(file.id, {[file.id]: file}, heard?.at ?? 0);
    this.next = setTimeout(() => this.turn(), way.lands + REST_MS);
  }

  private placeOf(table: HTMLElement, name: string): Spot {
    const spot = table.querySelector<HTMLElement>(`.${name}`)!;
    return {x: spot.offsetLeft + spot.offsetWidth / 2, y: spot.offsetTop + spot.offsetHeight / 2, width: spot.offsetWidth, height: spot.offsetHeight, rotate: 0};
  }

  private stop() {
    if (this.next) clearTimeout(this.next);
    this.next = null;
    this.flying?.remove();
    this.flying = null;
  }
}
