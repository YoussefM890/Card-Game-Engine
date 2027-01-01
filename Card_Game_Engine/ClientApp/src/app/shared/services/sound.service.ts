import {computed, effect, inject, Injectable, signal} from '@angular/core';
import {findFile, GameFile, GameFiles} from '../files/file-rules';
import {GameFilesService} from '../files/game-files.service';
import {levels, onTime, OwnSound, readOwnSound, SoundShape, SoundStart} from '../files/own-sound';

/*
 * Sound (v0.37). The app speaks in events ("a card lands"); a sound set says which files play for each one.
 * A set is data: assets/sounds/<set>/set.json and its files. One set ships; a theme's or a game's own set later
 * is a new set id here, no new code.
 *
 * Browser only: nothing here reaches the server, and a game plays the same with the sound off.
 *
 * v0.57: a game may bring sounds and a tune of its own (its look names them, its files hold them). Everything that wants a
 * sound by its name (a rule's Play Sound, a message, an effect) asks playNamed(): the game's files first, then the app's.
 * What a card does is heard on time: the sound's moment (own-sound.ts) falls on it, not the sound's first noise. Everything
 * else (a message, a rule's sound) plays from its start.
 */

/** What the app can say. A set needs no file for an event: that event is then silent. */
export type SoundEvent =
  | 'card.slide'    // a card takes off
  | 'card.place'    // a card lands
  | 'card.slam'     // a card slams down: the moment it hits the table
  | 'card.swap'     // two cards change places: from their start to their end, once for both
  | 'card.burn'     // cards burn: from the moment the first one catches fire until nothing is left of the last one, once for all
  | 'card.shatter'  // cards shatter: the moment they break, once for those that break together
  | 'card.gather'   // many cards move as one stack (a trick collected, a pile moved)
  | 'card.shuffle'  // one card of a pile that is shuffled comes in (see shuffle)
  | 'turn'          // this player can act now
  | 'button'        // this player pressed one of the game's buttons
  | 'refused'       // the game said no to what this player tried
  | 'message'       // a rule's message, banner or title shows
  | 'game.end';

export const SOUND_EVENTS: SoundEvent[] = ['card.slide', 'card.place', 'card.slam', 'card.swap', 'card.burn', 'card.shatter',
  'card.gather', 'card.shuffle', 'turn', 'button', 'refused', 'message', 'game.end'];

/** What people read for each (the engine has the same list: Engine/Appearance/SoundCatalog.cs; a test compares them). */
export const SOUND_NAMES: Record<SoundEvent, string> = {
  'card.slide': 'A card slides',
  'card.place': 'A card lands',
  'card.slam': 'A card slams down',
  'card.swap': 'Two cards swap',
  'card.burn': 'A card burns',
  'card.shatter': 'A card shatters',
  'card.gather': 'Cards gather',
  'card.shuffle': 'Shuffle',
  'turn': 'Your turn',
  'button': 'A button is pressed',
  'refused': 'Not allowed',
  'message': 'A message shows',
  'game.end': 'The game ends',
};

/**
 * v0.61: what cards do that the app has no sound of its own for; a game may put one on it all the same (Look & sound,
 * Animations & sounds). Left out: cards that are dealt or turned over are heard as one that slides, the others not at all.
 * The engine has the same list (SoundCatalog.Moments).
 */
export type CardMoment = 'card.deal' | 'card.turn' | 'card.sort' | 'card.value';
export const CARD_MOMENTS: Record<CardMoment, string> = {
  'card.deal': 'Cards are dealt',
  'card.turn': 'Change Visibility: a card turns over',
  'card.sort': 'Cards are put in order',
  'card.value': 'A number on a card changes',
};

/** What is heard instead where the set has no sound for an event yet (what cards do at a table: card-moves/sounds.ts). */
const USUAL: Partial<Record<string, SoundEvent>> = {'card.slam': 'card.place', 'card.swap': 'card.slide'};

/**
 * Sounds of the app a game names: in its rules, messages, effects and moves, or for one of the events. Each is
 * assets/sounds/extra/<name>.wav (made for CGE), fetched when a game first asks for it, so they cost a table that doesn't use
 * them nothing. Of some there are several, numbered. A game keeps the name (fire_1): one that is here stays, a new one gets
 * the next number.
 */
export const EXTRA_SOUNDS: Record<string, string> = {
  coin: 'Coin', bell: 'Bell', drum: 'Drum', drumroll: 'Drum roll', hit: 'Hit', magic: 'Magic', whoosh: 'Whoosh', splash: 'Splash',
  tick: 'Tick', win: 'Win', lose: 'Lose',
  fire_1: 'Fire 1', fire_2: 'Fire 2', fire_3: 'Fire 3', fire_4: 'Fire 4', fire_5: 'Fire 5',
  glass_1: 'Glass 1', glass_2: 'Glass 2', glass_3: 'Glass 3',
  slam_1: 'Slam 1', slam_2: 'Slam 2', slam_3: 'Slam 3', slam_4: 'Slam 4',
  swap_1: 'Swap 1', swap_2: 'Swap 2', swap_3: 'Swap 3',
};

/** The app's sounds as a list shows them: those for any moment, the numbered ones each under what they are, then those it plays by itself. */
export interface SoundGroup {
  name: string;
  /** Their names are short: two of them fit beside each other. */
  short: boolean;
  sounds: { id: string, name: string }[];
}

export const SOUND_GROUPS: SoundGroup[] = (() => {
  const groups = new Map<string, SoundGroup>();
  const put = (group: string, short: boolean, id: string, name: string) => {
    if (!groups.has(group)) groups.set(group, {name: group, short, sounds: []});
    groups.get(group)!.sounds.push({id, name});
  };
  for (const [id, name] of Object.entries(EXTRA_SOUNDS)) put(/^(.+) \d+$/.exec(name)?.[1] ?? 'For any moment', true, id, name);
  for (const [id, name] of Object.entries(SOUND_NAMES)) put('What the app plays by itself', false, id, name);
  return [...groups.values()];
})();

/** The word for no sound at all. */
export const NO_SOUND = 'none';

/** The app has a sound of this name. */
export const isAppSound = (name: string): boolean => name in SOUND_NAMES || name in EXTRA_SOUNDS;

/** The game's own file a sound's name means, if it means one: "coin" is the app's, also when a file is called Coin. */
export const findSound = (files: GameFiles | null | undefined, name: string | null | undefined) => findFile(files, name, isAppSound);

const extraFile = (name: string) => `assets/sounds/extra/${name}.wav`;

/** What a game says about its sound (part of its look). */
export interface GameSoundLook {
  sounds?: Record<string, string> | null;
  music?: string | null;
}

/** A player's own choices, kept on this browser. */
export interface SoundSettings {
  /** Everything silent for now (the speaker button); the choices below are kept. */
  muted: boolean;
  sounds: boolean;
  /** 0 to 1. */
  volume: number;
  music: boolean;
  musicVolume: number;
}

const DEFAULTS: SoundSettings = {muted: false, sounds: true, volume: 0.6, music: false, musicVolume: 0.4};

/** One event's sounds in set.json. */
interface SoundEntry {
  /** One or more recordings of the same thing, played in turn. */
  files: string[];
  /** How loud next to the set's other sounds (1 when left out). */
  volume?: number;
  /** How far the pitch may wander each time, as a share (0.05 when left out; 0 for a sound that must not change). */
  pitch?: number;
  /** How much softer it may be at times, as a share (0.24 when left out). */
  softer?: number;
  /** No two of them closer than this, in seconds (MIN_GAP when left out). */
  gap?: number;
  /**
   * The moment of a recording (seconds from its start) where the one found by itself isn't right, by its file: the knock of
   * a landing, the hit of a slam, the crash of a break. What lasts (a fire, a swap) begins at its start when left out.
   */
  moments?: Record<string, number>;
  /**
   * For what lasts: the recording is made for cards that take so many milliseconds. Where they are quicker or slower (a
   * player's own speed) it plays as much faster or slower, and it ends by itself. Left out, it fades out when that time is
   * over (so it should be longer than that).
   */
  madeFor?: number;
}

/** assets/sounds/<set>/set.json */
interface SoundSetFile {
  name: string;
  sounds: Record<string, SoundEntry>;
  music?: { file: string, volume?: number } | null;
}

/** The set every table uses. */
const SET = 'table';
/**
 * A 52-card deal patters: no more sounds than this at the same moment, no more than MAX_OF_ONE of one event (the
 * cards taking off must leave room for the cards landing), and no two of one event closer than MIN_GAP seconds.
 */
const MAX_VOICES = 12;
const MAX_OF_ONE = 6;
const MIN_GAP = 0.04;
/** The app's shuffle is one tick a card: asked for by its name (Play Sound), it is heard as a pile of this many (ms). */
const RIFFLE = Array.from({length: 12}, (_, card) => card * 36);
const MUSIC_FADE_IN = 1.5, MUSIC_FADE_OUT = 0.6;

/** How a sound is heard. */
interface Hearing {
  /** Its moment falls on the time it is asked for; else it begins then. */
  exact?: boolean;
  /** Its moment is its start, unless its maker put it elsewhere. */
  begins?: boolean;
  /** It is over after so many milliseconds. */
  lasts?: number;
  /** Also with sounds switched off (the builder's play buttons). */
  always?: boolean;
  /** Heard at each of these times (ms after the first). */
  times?: number[];
}

/**
 * How a sound picked by its name is heard in the place of an event's own. What a card does is on time. A fire's begins with
 * the fire and is over with it; of two cards that swap it begins as they set off and ends by itself (they are quick).
 */
const howHeard = (event: SoundEvent | CardMoment, lasts?: number): Hearing => event === 'card.swap' ? {exact: true, begins: true}
  : {exact: event.startsWith('card.'), begins: lasts !== undefined, lasts};

interface Voice {
  node: AudioBufferSourceNode;
  /** The event or the sound's name: how many of one may sound at once. */
  event: string;
  /** When it starts, when its moment is and when it's over, on the audio clock. */
  at: number;
  moment: number;
  end: number;
  gain: GainNode;
  /** It is heard as long as something is seen (a fire). */
  lasts: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class SoundService {
  private readonly KEY = 'cge-sound';
  /** v0.57: what this player answered about each game's own tune (by its file). */
  private readonly TUNES_KEY = 'cge-tunes';
  private files = inject(GameFilesService);

  readonly settings = signal<SoundSettings>(this.read());
  /** null until the set was looked for; false when the app has no sound files (the settings say so). */
  readonly hasSounds = signal<boolean | null>(null);
  readonly hasMusic = signal<boolean | null>(null);

  private context: AudioContext | null = null;
  private soundGain: GainNode | null = null;
  private musicGain: GainNode | null = null;

  private set: SoundSetFile | null = null;
  /** The events the set has a sound for; null until it is here. */
  private shipped = signal<Set<string> | null>(null);
  private loading: Promise<void> | null = null;
  private recordings = new Map<string, { buffer: AudioBuffer, shape: SoundShape }>();
  /** Which recording of an event plays next. */
  private next = new Map<string, number>();
  private lastAt = new Map<string, number>();
  private voices = new Set<Voice>();
  private made: Voice | null = null;

  private music: HTMLAudioElement | null = null;
  private musicUrl = '';
  private musicStop: ReturnType<typeof setTimeout> | null = null;
  private atTable = signal(false);

  /** v0.57: what the game at the table says about its sound. */
  private look = signal<GameSoundLook | null>(null);
  /** The game's own sounds by address, once read (null: they can't be). */
  private own = new Map<string, OwnSound | null | Promise<OwnSound | null>>();
  private tunes = signal<Record<string, boolean>>(this.readTunes());

  /** The game's own tune at this table, once it is here to play. */
  readonly tune = computed(() => {
    const file = findFile(this.files.atTable(), this.look()?.music)?.file;
    const url = file && file.kind !== 'picture' ? this.files.url(file) : null;
    return file && url ? {key: file.hash ?? file.src!, name: file.name ?? '', url, volume: (file.volume ?? 100) / 100} : null;
  });
  /** Whether music plays for this player here: what they answered about this game's tune, else their Music switch. */
  readonly musicOn = computed(() => this.tunes()[this.tune()?.key ?? ''] ?? this.settings().music);
  /** The game has a tune of its own and this player was never asked: "Play it?" (not while the app is muted). */
  readonly askMusic = computed(() => this.atTable() && !!this.tune() && !this.musicOn() && this.tunes()[this.tune()!.key] === undefined && !this.settings().muted);

  /** Tunes this visit's player was already asked about, whatever they answered: the lobby asks, the table only who never saw it. */
  private readonly ASKED_KEY = 'cge-tunes-asked';
  private asked = signal<string[]>(this.readAsked());
  /** Somebody who came to a running game: the table offers the tune, for a moment and where nothing lies (game-messages). */
  readonly offerMusic = computed(() => this.askMusic() && !this.asked().includes(this.tune()!.key));
  readonly playsMusic = computed(() => this.musicOn() && !this.settings().muted);

  constructor() {
    // A browser lets a page make sound only after the person has clicked or typed on it.
    const unlock = () => {
      if (!this.wanted()) return;
      if (this.context?.state === 'running') {
        // A tune that came later: an iPhone starts music only in a tap
        if (this.musicOn() && this.music?.paused) this.syncMusic();
        return;
      }
      this.audio()?.resume().then(() => this.syncMusic(), () => undefined);
    };
    for (const type of ['pointerdown', 'keydown', 'touchend']) document.addEventListener(type, unlock, {passive: true});
    document.addEventListener('visibilitychange', () => this.syncMusic());
    // v0.57: the game's own sounds are read as they arrive, so the first one is heard on time
    effect(() => {
      if (!this.atTable() || !this.settings().sounds || this.settings().muted) return;
      for (const file of Object.values(this.files.atTable() ?? {})) {
        const url = file.kind === 'sound' ? this.files.url(file) : null;
        if (url) void this.readOwn(url);
      }
      for (const name of Object.values(this.look()?.sounds ?? {})) if (name in EXTRA_SOUNDS) void this.readOwn(extraFile(name));
    });
    effect(() => {
      this.tune();
      this.musicOn();
      this.look();
      this.syncMusic();
    });
  }

  /** v0.57: how the game at the table sounds (its look), or null when none is shown. */
  game(look: GameSoundLook | null | undefined) {
    this.look.set(look ?? null);
  }

  /** v0.57: Music on or off, from its switch or the question about a game's own tune (which it then also answers). */
  playMusic(on: boolean, onlyHere = false) {
    const tune = this.tune();
    if (tune) {
      this.tunes.update(known => ({...known, [tune.key]: on}));
      try {
        localStorage.setItem(this.TUNES_KEY, JSON.stringify(this.tunes()));
      } catch {
        // A full or closed store: the answer lasts until the page is left.
      }
    }
    if (!onlyHere || !tune) this.change({music: on});
    else if (on) this.change({muted: false});
    // Asked with a click or a tap, so the browser lets the page make sound now
    if (on) this.audio()?.resume().then(() => this.syncMusic(), () => undefined);
  }

  /** The player saw the question about this game's tune: the table doesn't bring it up again while this tab is open. */
  musicAsked() {
    const key = this.tune()?.key;
    if (!key || this.asked().includes(key)) return;
    this.asked.update(known => [...known, key]);
    try {
      sessionStorage.setItem(this.ASKED_KEY, JSON.stringify(this.asked()));
    } catch {
      // A closed store: it holds until the page is left.
    }
  }

  /** Changes some of the player's choices. */
  change(change: Partial<SoundSettings>) {
    const clamp = (value: number) => Math.min(1, Math.max(0, Number(value) || 0));
    const next = {...this.settings(), ...change};
    // Switching a sound on is asking to hear it
    if (change.muted === undefined && (change.sounds || change.music)) next.muted = false;
    next.volume = clamp(next.volume);
    next.musicVolume = clamp(next.musicVolume);
    this.settings.set(next);
    try {
      localStorage.setItem(this.KEY, JSON.stringify(next));
    } catch {
      // A full or closed store: the choice lasts until the page is left.
    }
    if (this.soundGain) this.soundGain.gain.value = next.volume;
    if (!next.sounds || next.muted) this.hush(true);
    if (this.wanted()) void this.prepare();
    this.syncMusic();
  }

  /** A table is on screen (music plays only there) or was left. */
  table(on: boolean) {
    this.atTable.set(on);
    if (on) void this.prepare();
    this.syncMusic();
  }

  /** Loads the set (a few small files; the music only when it plays). Safe to call again and again. */
  prepare(): Promise<void> {
    return this.loading ??= this.load();
  }

  /**
   * Plays an event's sound, now or after a delay (ms). Nothing happens while sounds are off, the set has none
   * for it, or the browser hasn't let the page make sound yet. `lasts`: it is heard so long (ms), then it is over.
   * `named`: the sound a step names is heard instead, at the same moment. (One of CARD_MOMENTS is silent unless the game has
   * a sound for it.)
   */
  play(event: SoundEvent | CardMoment, delayMs = 0, lasts?: number, named?: string) {
    const how = howHeard(event, lasts);
    if (named && this.start(named, delayMs, this.files.atTable(), how) || this.chosen(event, delayMs, how)) return;
    this.start(event, delayMs, null, {exact: how.exact, lasts});
  }

  /**
   * There is a sound of this name, the app's or the game's own. For an event: also the one the game chose for it (or it wants
   * silence there).
   */
  has(name: string): boolean {
    const app = (one: string) => !!this.shipped()?.has(one), is = (one: string) => {
      const {url} = this.fileOf(one, this.files.atTable());
      return one === NO_SOUND || (url ? this.own.get(url) !== null : app(one));
    };
    const chosen = this.look()?.sounds?.[name];
    return is(name) || !!chosen && is(chosen);
  }

  /** The app has no sound for this event (the builder doesn't offer to play it). */
  isSilent(name: string): boolean {
    return name in SOUND_NAMES && !USUAL[name] && !!this.shipped() && !this.shipped()!.has(name);
  }

  /**
   * A pile is shuffled, its cards come in at these times (ms from now, in order): a short tick for each of them. A sound the
   * game chose for it is heard once, on time with the first card.
   */
  shuffle(times: number[]) {
    if (times.length && !this.chosen('card.shuffle', times[0], {exact: true})) this.start('card.shuffle', 0, null, {exact: true, times});
  }

  /** The game's own choice for an event is heard (or it chose silence); false: the app's, also while the game's isn't here. */
  private chosen(event: SoundEvent | CardMoment, delayMs: number, how: Hearing): boolean {
    const chosen = this.look()?.sounds?.[event];
    return !!chosen && (chosen !== event || !!this.files.atTable()?.[chosen]) && this.start(chosen, delayMs, this.files.atTable(), how);
  }

  /**
   * v0.57: plays a sound by its name: one of the game's own files or one of the app's. The one place for whatever asks for
   * a sound by name. Says whether there is one (also while sounds are off). `exact`: its moment falls on that time (what a
   * card does); else it is heard from its start.
   */
  playNamed(name: string, delayMs = 0, exact = false): boolean {
    return this.start(name, delayMs, this.files.atTable(), {exact});
  }

  /** The page may make sound from now on, when this is asked for in a click or a tap. */
  async wake(): Promise<void> {
    await this.audio()?.resume();
  }

  /**
   * v0.63: a sound the page worked out itself (Sam's voice: tutorial/toon.ts), with the app's volume and its switch. Of these
   * only one is heard at a time: it ends the one before, or waits for its turn, up to so many milliseconds (else it isn't
   * heard at all).
   */
  playMade(samples: Float32Array<ArrayBuffer>, rate: number, longestWait: number | null = null) {
    const context = this.context;
    if (!this.settings().sounds || this.settings().muted || context?.state !== 'running') return;
    if (longestWait === null) this.endMade();
    const now = context.currentTime, at = Math.max(now, this.made?.end ?? 0);
    if (at - now > (longestWait ?? 0) / 1000) return;
    const buffer = context.createBuffer(1, samples.length, rate);
    buffer.copyToChannel(samples, 0);
    this.made = this.voice('made', buffer, {at, from: 0, moment: at, cut: false}, 1, 1);
  }

  endMade() {
    const made = this.made, now = this.context?.currentTime ?? 0;
    this.made = null;
    if (!made || made.end <= now) return;
    if (made.at > now) return made.node.stop();
    made.gain.gain.setTargetAtTime(0, now, 0.008);
    made.node.stop(now + 0.05);
  }

  /** v0.57: the builder's play button: heard also with sounds switched off, because it was asked for. */
  async listen(name: string, files: GameFiles | null | undefined) {
    this.hush(true);
    await Promise.all([this.prepare(), this.audio()?.resume()]);
    const {url} = this.fileOf(name, files);
    if (url) await this.readOwn(url);
    this.start(name, 0, files, {always: true});
  }

  /** The builder's small tables: a sound of the game exactly as a card on the table makes it (`event`: what the card does). */
  rehearse(name: string, files: GameFiles | null | undefined, delayMs: number, event: SoundEvent | CardMoment = 'card.place', lasts?: number) {
    void this.audio()?.resume().then(() => this.start(name, delayMs, files, {...howHeard(event, lasts), always: true}));
  }

  /**
   * v0.61: the same for what the app plays by itself: heard as at a table of a game with these sounds and files, also with
   * sounds off (`named` and `lasts`: see play; `times`: a pile that is shuffled, see shuffle).
   */
  rehearseEvent(event: SoundEvent | CardMoment, delayMs: number, {named, sounds, files, lasts, times}: {
    named?: string, sounds?: Record<string, string> | null, files?: GameFiles | null, lasts?: number, times?: number[]
  }) {
    const how = {...howHeard(event, lasts), always: true}, chosen = sounds?.[event];
    void this.audio()?.resume().then(() => {
      if (named && this.start(named, delayMs, files, how)) return;
      if (chosen && this.start(chosen, times?.[0] ?? delayMs, files, times ? {exact: true, always: true} : how)) return;
      this.start(event, delayMs, null, {exact: how.exact || !!times, lasts, times, always: true});
    });
  }

  /** These sounds can be heard on time from now on. */
  async ready(names: string[], files: GameFiles | null | undefined) {
    const urls = names.map(name => this.fileOf(name, files).url).filter(url => url !== null);
    await Promise.all([this.prepare(), ...urls.map(url => this.readOwn(url))]);
  }

  /** A sound of the game, read (null: its file isn't here or can't be played). */
  soundOf(file: GameFile | null | undefined): Promise<OwnSound | null> {
    const url = file ? this.files.url(file) : null;
    return url ? this.readOwn(url) : Promise.resolve(null);
  }

  /** The file a sound's name means and where it is (no `url`: it is one of the set's, or not here). */
  private fileOf(name: string, files: GameFiles | null | undefined): { own?: GameFile, url: string | null } {
    const own = findSound(files, name)?.file;
    return {own, url: own?.kind === 'sound' ? this.files.url(own) : !own && name in EXTRA_SOUNDS ? extraFile(name) : null};
  }

  /** Says whether there is a sound of this name (none: silence, which is one too). */
  private start(name: string, delayMs: number, files: GameFiles | null | undefined, how: Hearing): boolean {
    if (name === NO_SOUND) return true;
    const {always = false, times = name === 'card.shuffle' ? RIFFLE : [0]} = how, {own, url} = this.fileOf(name, files);
    if (!url && !(name in SOUND_NAMES)) return false;
    if (!always && (!this.settings().sounds || this.settings().muted)) return true;
    if (url) {
      const ready = this.own.get(url);
      if (ready === null) return false;
      if (!ready || ready instanceof Promise) {
        // Not read yet: heard as soon as it is, unless its moment has long passed
        const asked = performance.now();
        void this.readOwn(url).then(sound => {
          const late = performance.now() - asked;
          if (sound && late < delayMs + 700) this.sound(name, sound, Math.max(0, delayMs - late), own, how);
        });
        return true;
      }
      this.sound(name, ready, delayMs, own, how);
      return true;
    }
    if (!this.set) {
      void this.prepare();
      return true;
    }
    const event = this.shipped()?.has(name) ? name : USUAL[name] ?? name;
    for (const at of times) this.fromSet(event, this.set.sounds[event], delayMs + at, how);
    return true;
  }

  private readOwn(url: string): Promise<OwnSound | null> {
    const known = this.own.get(url);
    if (known !== undefined) return Promise.resolve(known);
    const reading = readOwnSound(url).then(sound => {
      this.own.set(url, sound);
      return sound;
    }, problem => {
      // Not a sound this browser reads: that stays so. It didn't come (the connection): it is asked for again next time
      if (problem?.name === 'EncodingError') this.own.set(url, null);
      else this.own.delete(url);
      return null;
    });
    this.own.set(url, reading);
    return reading;
  }

  /** When a sound may start (on the audio clock); null: not now (no sound allowed yet, or too much at once). */
  private moment(name: string, delayMs: number, gap = MIN_GAP): number | null {
    const context = this.context;
    if (!context || context.state !== 'running' || !this.soundGain) return null;
    const at = context.currentTime + Math.max(0, delayMs) / 1000;
    const last = this.lastAt.get(name);
    if (last !== undefined && Math.abs(at - last) < gap - 0.002) return null;
    // What will be sounding at that moment (sounds asked for ahead of time count when they play, not before)
    const then = [...this.voices].filter(voice => voice.at <= at && voice.end > at);
    return then.length >= MAX_VOICES || then.filter(voice => voice.event === name).length >= MAX_OF_ONE ? null : at;
  }

  private sound(name: string, sound: OwnSound, delayMs: number, file: GameFile | undefined, how: Hearing) {
    const at = this.moment(name, delayMs);
    if (at === null) return;
    this.lastAt.set(name, at);
    const moment = Math.max(sound.from, Math.min(file?.moment ?? (how.begins ? sound.from : sound.moment), sound.buffer.duration));
    // (the app's own are mixed already: a slam is meant to be louder than a coin)
    const gain = file ? sound.gain * (file.volume ?? 100) / 100 : Math.max(1, sound.gain);
    this.voice(name, sound.buffer, this.startOf({from: sound.from, moment}, at, 1, how.exact), gain, 1, how.lasts);
  }

  /** Where and when to start a sound that is to be heard `at` a time. */
  private startOf(sound: { from: number, moment: number }, at: number, rate: number, exact = false): SoundStart {
    const context = this.context!;
    if (!exact) return {at, from: sound.from, moment: at, cut: false};
    // (what the computer itself needs until it is heard, where the browser knows it)
    return onTime(sound, at - Math.min(0.2, context.outputLatency || 0), context.currentTime, rate);
  }

  private voice(event: string, buffer: AudioBuffer, start: SoundStart, volume: number, rate: number, lasts?: number): Voice {
    const context = this.context!, {at, from, moment} = start;
    const node = context.createBufferSource();
    node.buffer = buffer;
    node.playbackRate.value = rate;
    const gain = context.createGain();
    gain.gain.value = volume;
    if (start.cut) {
      gain.gain.setValueAtTime(0, at);
      gain.gain.linearRampToValueAtTime(volume, at + 0.012);
    }
    node.connect(gain).connect(this.soundGain!);
    node.start(at, from);
    let end = at + (buffer.duration - from) / rate;
    const over = moment + (lasts ?? Infinity) / 1000;
    if (end > over + 0.01) {
      // What one sees is over before the recording is: it dies away
      gain.gain.setValueAtTime(volume, Math.max(at + 0.012, over - Math.min(0.25, lasts! / 4000)));
      gain.gain.linearRampToValueAtTime(0, over);
      node.stop(end = over);
    }
    const voice: Voice = {node, event, at, moment, end, gain, lasts: lasts !== undefined};
    this.voices.add(voice);
    node.onended = () => {
      this.voices.delete(voice);
      gain.disconnect();
    };
    return voice;
  }

  private fromSet(event: string, entry: SoundEntry | undefined, delayMs: number, {exact, lasts}: Hearing) {
    const at = entry?.files?.length ? this.moment(event, delayMs, entry.gap) : null;
    if (at === null || !entry) return;
    const turn = this.next.get(event) ?? 0;
    this.next.set(event, (turn + 1) % entry.files.length);
    const file = entry.files[turn % entry.files.length], recording = this.recordings.get(file);
    if (!recording) return;
    this.lastAt.set(event, at);

    // Never twice the same: a little higher or lower, a little louder or softer
    const wander = entry.pitch ?? 0.05;
    const fits = lasts && entry.madeFor ? Math.min(2, Math.max(0.5, entry.madeFor / lasts)) : 1;
    const rate = fits * (1 + (Math.random() * 2 - 1) * wander);
    // (these recordings begin where their files begin)
    const start = this.startOf({from: 0, moment: entry.moments?.[file] ?? (lasts ? 0 : recording.shape.moment)}, at, rate, exact);
    this.voice(event, recording.buffer, start, (entry.volume ?? 1) * (wander ? 1.12 - Math.random() * (entry.softer ?? 0.24) : 1), rate, entry.madeFor ? undefined : lasts);
  }

  /**
   * Drops the sounds whose moment hasn't come yet (the cards were landed at once), and what is heard as long as it is seen dies
   * away; with `all`, the playing ones too.
   */
  hush(all = false) {
    const now = this.context?.currentTime ?? 0;
    for (const voice of [...this.voices]) {
      const plays = voice.moment <= now + 0.03;
      if (!all && plays && !voice.lasts) continue;
      try {
        if (!all && plays) {
          voice.gain.gain.cancelScheduledValues(now);
          voice.gain.gain.setTargetAtTime(0, now, 0.04);
          voice.node.stop(now + 0.2);
          continue;
        }
        voice.node.stop();
      } catch {
        // Already over.
      }
      this.voices.delete(voice);
    }
  }

  private wanted(): boolean {
    return !this.settings().muted && (this.settings().sounds || this.musicOn());
  }

  /** The page's audio output, made the first time it's needed. */
  private audio(): AudioContext | null {
    if (this.context) return this.context;
    const Context: typeof AudioContext | undefined = window.AudioContext ?? (window as any).webkitAudioContext;
    if (!Context) return null;
    this.context = new Context();
    // Woken by a tap, by the browser itself, or after a phone call: the music goes on then
    this.context.onstatechange = () => this.syncMusic();
    this.soundGain = this.context.createGain();
    this.soundGain.gain.value = this.settings().volume;
    // Many cards at once must not crackle: only the peaks are held down
    const limiter = this.context.createDynamicsCompressor();
    limiter.threshold.value = -6;
    limiter.knee.value = 6;
    limiter.ratio.value = 12;
    limiter.attack.value = 0.003;
    limiter.release.value = 0.1;
    this.soundGain.connect(limiter).connect(this.context.destination);
    this.musicGain = this.context.createGain();
    this.musicGain.gain.value = 0;
    this.musicGain.connect(this.context.destination);
    return this.context;
  }

  private async load(): Promise<void> {
    const folder = `assets/sounds/${SET}/`;
    let set: SoundSetFile;
    try {
      const answer = await fetch(folder + 'set.json');
      if (!answer.ok) throw new Error(String(answer.status));
      set = await answer.json();
    } catch {
      // No sounds in this build: everything stays silent.
      this.hasSounds.set(false);
      this.hasMusic.set(false);
      return;
    }
    // Read with a context that makes no sound: the real one may only be made once the person has clicked
    const Offline: typeof OfflineAudioContext | undefined = window.OfflineAudioContext ?? (window as any).webkitOfflineAudioContext;
    const reader: BaseAudioContext | null = Offline ? new Offline(2, 1, 44100) : this.audio();
    const files = [...new Set(Object.values(set.sounds ?? {}).flatMap(entry => entry?.files ?? []))];
    await Promise.all(files.map(async file => {
      try {
        const answer = await fetch(folder + file);
        if (!answer.ok) throw new Error(String(answer.status));
        if (!reader) return;
        const buffer = await reader.decodeAudioData(await answer.arrayBuffer());
        this.recordings.set(file, {buffer, shape: levels(buffer)});
      } catch {
        // A missing or unreadable file: that sound is skipped, the others play.
      }
    }));
    this.set = {name: set.name, sounds: set.sounds ?? {}, music: set.music ?? null};
    this.shipped.set(new Set(Object.entries(this.set.sounds).filter(([, entry]) => entry?.files?.some(file => this.recordings.has(file))).map(([event]) => event)));
    this.hasSounds.set(this.recordings.size > 0);
    this.hasMusic.set(!!set.music?.file);
    this.syncMusic();
  }

  /** Music plays while the player wants it, a table is shown and the page is in front; it fades in and out. */
  private syncMusic() {
    const own = this.tune();
    // (a tune of the game's that isn't here yet: quiet until it is, not the app's tune first)
    const appTune = !this.look()?.music || !findFile(this.files.atTable(), this.look()!.music) && this.look()!.music !== NO_SOUND;
    const track = own ? {url: own.url, volume: own.volume * 0.6}
      : appTune && this.set?.music?.file ? {url: `assets/sounds/${SET}/${this.set.music.file}`, volume: this.set.music.volume ?? 1} : null;
    const context = this.context;
    if (!context || !this.musicGain) return;
    const on = this.musicOn() && !this.settings().muted && this.atTable() && !document.hidden && !!track && context.state === 'running';
    const level = this.musicGain.gain;
    level.cancelScheduledValues(context.currentTime);
    level.setValueAtTime(level.value, context.currentTime);
    if (this.musicStop) clearTimeout(this.musicStop);
    this.musicStop = null;

    if (on) {
      if (this.music && this.musicUrl !== track!.url) {
        // Another tune: this one is let go of at once
        this.music.pause();
        this.music = null;
        level.setValueAtTime(0, context.currentTime);
      }
      if (!this.music) {
        // Loaded only now: the track is no part of the page's first load
        this.music = new Audio();
        this.music.crossOrigin = 'anonymous';
        this.music.src = this.musicUrl = track!.url;
        this.music.loop = true;
        context.createMediaElementSource(this.music).connect(this.musicGain);
      }
      level.linearRampToValueAtTime(this.settings().musicVolume * track!.volume, context.currentTime + MUSIC_FADE_IN);
      this.music.play().catch(() => undefined);
    } else if (this.music && !this.music.paused) {
      level.linearRampToValueAtTime(0, context.currentTime + MUSIC_FADE_OUT);
      const music = this.music;
      this.musicStop = setTimeout(() => music.pause(), MUSIC_FADE_OUT * 1000 + 50);
    }
  }

  private readAsked(): string[] {
    try {
      const stored = JSON.parse(sessionStorage.getItem(this.ASKED_KEY) ?? 'null');
      return Array.isArray(stored) ? stored : [];
    } catch {
      return [];
    }
  }

  private readTunes(): Record<string, boolean> {
    try {
      const stored = JSON.parse(localStorage.getItem(this.TUNES_KEY) ?? 'null');
      return stored && typeof stored === 'object' ? stored : {};
    } catch {
      return {};
    }
  }

  private read(): SoundSettings {
    try {
      const stored = JSON.parse(localStorage.getItem(this.KEY) ?? 'null');
      if (stored && typeof stored === 'object') {
        return {
          muted: stored.muted === true,
          sounds: typeof stored.sounds === 'boolean' ? stored.sounds : DEFAULTS.sounds,
          volume: typeof stored.volume === 'number' ? Math.min(1, Math.max(0, stored.volume)) : DEFAULTS.volume,
          music: typeof stored.music === 'boolean' ? stored.music : DEFAULTS.music,
          musicVolume: typeof stored.musicVolume === 'number' ? Math.min(1, Math.max(0, stored.musicVolume)) : DEFAULTS.musicVolume,
        };
      }
    } catch {
      // A broken value falls back to the defaults.
    }
    return {...DEFAULTS};
  }
}
