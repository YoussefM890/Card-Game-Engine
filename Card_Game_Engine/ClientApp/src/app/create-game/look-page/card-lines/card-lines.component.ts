import {ChangeDetectorRef, Component, computed, DestroyRef, effect, ElementRef, inject, input, OnInit, output, signal, untracked, viewChild} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatSnackBar} from '@angular/material/snack-bar';
import {LineStageComponent} from '../../../_reusable-components/looks/line-stage.component';
import {ANIMATION_LINES, CHOICE_NAMES} from '../../../shared/card-moves/animations';
import {DEALT, waitOf} from '../../../shared/card-moves/line-demo';
import {speedFactor} from '../../../shared/card-moves/timing';
import {MakerFilesService} from '../../../shared/files/maker-files.service';
import {NameUsesService} from '../../../shared/services/name-uses.service';
import {findSound, NO_SOUND, SOUND_NAMES, SoundEvent, SoundService} from '../../../shared/services/sound.service';
import {ANIMATION_SPEEDS, Appearance, ThemeService} from '../../../shared/services/theme.service';
import {LineBoxComponent, OwnSounds} from './line-box.component';
import {OwnPlace} from './own-steps';

/** One sound box of a line. */
interface SoundBox {
  event: string;
  caption: string;
  label: string;
  /** What it is when nothing is chosen. */
  usual: string;
  silent?: boolean;
}

interface Line {
  id: string;
  name: string;
  /** The ways to show it, the app's own first. None: it has no animation to choose (`where`: what it comes from). */
  choices: { id: string, name: string }[];
  where?: string;
}

const APPS_WAY = "The app's way";
const LINES: Line[] = ANIMATION_LINES.map(line => ({id: line.id, name: line.name, choices: line.choices.map(id => ({id, name: CHOICE_NAMES[id]}))}));
/** What cards do too, but only a sound can be chosen for it. */
const MORE: Line[] = [
  {id: 'card.gather', name: 'A pile moves', where: 'As a moving card', choices: []},
  {id: 'card.slam', name: 'A card slams down', where: 'Above or in a step', choices: []},
  {id: 'card.burn', name: 'A card burns', where: 'In a step', choices: []},
  {id: 'card.shatter', name: 'A card shatters', where: 'In a step', choices: []},
];
/** What a choice does, in words ("": the app's way). */
const SAYS: Record<string, Record<string, string>> = {
  'card.move': {
    '': 'It slides to its place.', none: 'It is simply there.', fast: 'It slides, twice as fast.', glow: 'It is there at once and lights up for a moment.',
    glide: 'It slides at an even speed and arrives just as the timer that moves it ends.',
    slams_down: 'It comes from above and hits the table.', fades: 'It fades here and comes in there.',
  },
  'card.deal': {'': 'One after the other.', none: 'All of them are simply there.', fast: 'One after the other, close together.', at_once: 'All of them slide at the same time.'},
  'card.swap': {'': 'They pass each other.', none: 'They have simply changed places.', fast: 'They pass each other, twice as fast.'},
  'card.shuffle': {'': 'The pile splits and comes together.', none: 'Nothing is seen. The pile is shuffled all the same.', fast: 'The same, twice as fast.'},
  'card.turn': {'': 'It turns over where it lies.', none: 'It simply shows its other side.', fast: 'It turns, twice as fast.'},
  'card.sort': {'': 'They slide to their new places.', none: 'They simply lie in the new order.', fast: 'They slide, twice as fast.'},
  'card.value': {
    '': 'The number counts, then the next card moves.', none: 'The new number is simply there.', fast: 'It counts twice as fast, then the next card moves.',
    no_waiting: 'The number counts while the next card already moves.',
  },
  'card.gather': {'': 'The cards go as one pile.'}, 'card.slam': {'': 'It comes from above and hits the table.'},
  'card.burn': {'': 'It burns here and comes in there.'}, 'card.shatter': {'': 'It breaks here and comes in there.'},
};
/** Heard as a card that moves until the game has a sound for it, and those that are not heard at all until then. */
const AS_A_MOVE = ['card.deal', 'card.turn'], UNHEARD = ['card.sort', 'card.value'];
/** An animation where one sees a card set off and come down: each has a sound of its own. */
const GOES_THERE = ['', 'fast', 'slams_down'];
/** What makes a sound without any animation. */
const EVENTS: SoundEvent[] = ['turn', 'button', 'refused', 'message', 'game.end'];
/** As wide as this the small table has room beside the lines. */
const BESIDE_FROM = 900;

/**
 * v0.61: the first part of Look & sound's page Animations & sounds: what the cards of this game do, each with its animation
 * and its sound, tried together on a small table; and the sounds nothing is seen of. A line nobody touched is the app's, as
 * in every game before; a step with a look of its own keeps it, and the line says how many there are.
 */
@Component({
  selector: 'app-card-lines',
  imports: [LineBoxComponent, LineStageComponent, MatIcon, MatMenu, MatMenuItem, MatMenuTrigger],
  templateUrl: './card-lines.component.html',
  styleUrl: './card-lines.component.scss',
})
export class CardLinesComponent implements OnInit {
  readonly look = input.required<Appearance>();
  readonly sounds = input.required<OwnSounds>();
  /** The steps with their own look or sound, by line. */
  readonly own = input<Record<string, OwnPlace[]>>({});
  readonly changed = output<Appearance>();

  readonly maker = inject(MakerFilesService);
  readonly sound = inject(SoundService);
  readonly uses = inject(NameUsesService);
  private readonly theme = inject(ThemeService);
  private readonly snackbar = inject(MatSnackBar);
  private readonly changes = inject(ChangeDetectorRef);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly stage = viewChild(LineStageComponent);

  readonly speeds = ANIMATION_SPEEDS;
  readonly events = EVENTS.map(id => ({id, name: SOUND_NAMES[id]}));
  readonly lines = LINES;
  readonly more = MORE;
  /** The line the small table shows. */
  readonly at = signal('card.move');
  private readonly width = signal(BESIDE_FROM);
  /** The small table stands beside the lines; else under the one that is tried. */
  readonly beside = computed(() => this.width() >= BESIDE_FROM);
  private readonly opened = signal<boolean | null>(null);
  /** "4 more" is open: by hand, or because something in it was changed. */
  readonly unfolded = computed(() => this.opened() ?? MORE.some(line => !!this.look().sounds?.[line.id]));

  constructor() {
    const size = new ResizeObserver(() => this.width.set(this.host.clientWidth));
    size.observe(this.host);
    inject(DestroyRef).onDestroy(() => size.disconnect());
    // The page opens with the first line played, unheard; when the small table changes its place or its width (a phone is
    // turned) it shows how the cards lie
    let first = !this.theme.still;
    effect(() => {
      this.width();
      untracked(() => this.draw(first, false));
      first = false;
    });
  }

  ngOnInit() {
    this.width.set(this.host.clientWidth);
    void this.sound.prepare();
  }

  get speed(): string {
    return ThemeService.resolveFor(this.look()).animationSpeed;
  }

  setSpeed(id: string) {
    this.set({animationSpeed: id === 'normal' ? null : id});
    this.show(this.at());
  }

  /** The animation chosen for a line; "": the app's way. */
  animation(line: string): string {
    return this.look().animations?.[line] ?? '';
  }

  /** What is heard for an event, as the list's value; "": the app's own sound. */
  heard(event: string): string {
    const name = this.look().sounds?.[event];
    return !name ? '' : findSound(this.maker.files, name)?.id ?? name;
  }

  /** The sound boxes of a line: a card that moves has two while one sees it set off and come down. */
  boxes(line: Line): SoundBox[] {
    if (line.id !== 'card.move') return this.alone[line.id] ??= [{
      event: line.id, caption: 'Sound', label: `Sound for: ${line.name}`, silent: UNHEARD.includes(line.id),
      usual: UNHEARD.includes(line.id) ? 'No sound' : AS_A_MOVE.includes(line.id) ? 'As a moving card' : "The app's sound",
    }];
    const animation = this.animation(line.id);
    return this.ofMove[animation] ??= !GOES_THERE.includes(animation)
      ? [{event: 'card.place', caption: 'Sound', label: 'Sound for: A card moves', usual: animation === 'fades' ? 'The app has none' : "The app's sound", silent: animation === 'fades'}]
      : [
        {event: 'card.slide', caption: 'Sets off', label: 'Sound for: A card sets off', usual: "The app's sound"},
        {event: animation === 'slams_down' ? 'card.slam' : 'card.place', caption: 'Lands', label: 'Sound for: A card lands', usual: "The app's sound"},
      ];
  }

  private readonly alone: Record<string, SoundBox[]> = {};
  private readonly ofMove: Record<string, SoundBox[]> = {};

  setAnimation(line: string, choice: string) {
    this.set({animations: put(this.look().animations, line, choice)});
    this.show(line);
  }

  setSound(line: string, event: string, name: string) {
    this.set({sounds: put(this.look().sounds, event, name)});
    this.show(line);
  }

  setEvent(event: string, name: string) {
    this.set({sounds: put(this.look().sounds, event, name)});
    if (name && name !== NO_SOUND) void this.sound.listen(name, this.maker.files);
  }

  /** A choice plays by itself, unless this person wants nothing to move (then only when they ask for it). */
  private show(line: string) {
    // (what was chosen comes back as this page's look first)
    setTimeout(() => this.tryIt(line, !this.theme.still));
  }

  /**
   * Shows a line on the small table. Where the table opens under its line, the line stays where the finger is (the table may
   * close above it), unless the table would end below the screen: then just as far up as it needs.
   */
  tryIt(line: string, plays = true) {
    const row = this.host.querySelector<HTMLElement>(`[data-line="${line}"]`), was = row?.getBoundingClientRect().top ?? 0;
    this.at.set(line);
    this.changes.detectChanges();
    const moved = (row?.getBoundingClientRect().top ?? 0) - was;
    if (Math.abs(moved) > 1) scrollerOf(this.host).scrollBy({top: moved, behavior: 'instant'});
    row?.querySelector('.under')?.scrollIntoView({block: 'nearest', behavior: 'instant'});
    this.draw(plays);
  }

  private draw(plays: boolean, heard = plays) {
    setTimeout(() => void this.stage()?.play({
      line: this.at(), choice: this.animation(this.at()) || null, sounds: this.look().sounds, slower: speedFactor(this.speed),
    }, heard, plays));
  }

  /** "A card moves: Glow" */
  get title(): string {
    const id = this.at(), line = [...LINES, ...MORE].find(one => one.id === id)!, choice = this.animation(id);
    return line.choices.length ? `${line.name}: ${choice ? CHOICE_NAMES[choice] : APPS_WAY}` : line.name;
  }

  /** What one sees, and how long the game waits for it: the game's own times. */
  get says(): string {
    const id = this.at(), choice = this.animation(id), {ms, each} = waitOf(id, choice || null), seconds = ms * speedFactor(this.speed) / 1000;
    const wait = !ms ? 'Nothing waits for it.' : `The game waits ${seconds < 1 ? seconds.toFixed(1) : +seconds.toFixed(1)}\u00a0s${each ? ' for each' : id === 'card.deal' ? ` for all ${DEALT} together` : ''}.`;
    return `${SAYS[id][choice] ?? SAYS[id]['']} ${wait}`;
  }

  readonly appsWay = APPS_WAY;

  ownWords(line: string): string {
    const count = this.own()[line]?.length ?? 0, what = line === 'card.value' ? ['value', 'values'] : ['step', 'steps'];
    return !count ? '' : count === 1 ? `1 ${what[0]} has its own` : `${count} ${what[1]} have their own`;
  }

  toggleMore() {
    this.opened.set(!this.unfolded());
  }

  // ---- All of them at once (with a way back) ----

  allApps() {
    const {sounds} = this.look(), others = Object.entries(sounds ?? {}).filter(([event]) => !event.startsWith('card.'));
    this.setAll({animations: null, animationSpeed: null, sounds: Object.fromEntries(others)}, "All animations and card sounds are the app's again.");
  }

  allNone() {
    this.setAll({animations: Object.fromEntries(LINES.map(line => [line.id, 'none']))}, 'Every animation is set to None.');
  }

  allQuiet() {
    // (what isn't heard anyway stays so without a word in the game file)
    const quiet = ['card.slide', ...LINES.map(line => line.id === 'card.move' ? 'card.place' : line.id), ...MORE.map(line => line.id)].filter(event => !UNHEARD.includes(event));
    const {sounds} = this.look(), others = Object.entries(sounds ?? {}).filter(([event]) => !event.startsWith('card.'));
    this.setAll({sounds: Object.fromEntries([...others, ...quiet.map(event => [event, NO_SOUND])])}, 'Cards make no sound any more.');
  }

  private setAll(change: Appearance, says: string) {
    const {animations = null, sounds = null, animationSpeed = null} = this.look();
    this.set(change);
    this.snackbar.open(says, 'Undo', {duration: 6000}).onAction().subscribe(() => this.set({animations, sounds, animationSpeed}));
  }

  private set(change: Appearance) {
    this.changed.emit(change);
  }
}

/** A choice put in, or taken out when it is the app's own. */
function put(all: Record<string, string> | null | undefined, key: string, value: string): Record<string, string> {
  const {[key]: _, ...others} = all ?? {};
  return value ? {...others, [key]: value} : others;
}

/** What scrolls the page this is on. */
function scrollerOf(element: HTMLElement): Element {
  for (let one = element.parentElement; one; one = one.parentElement)
    if (one.scrollHeight > one.clientHeight && /auto|scroll/.test(getComputedStyle(one).overflowY)) return one;
  return document.scrollingElement ?? document.documentElement;
}
