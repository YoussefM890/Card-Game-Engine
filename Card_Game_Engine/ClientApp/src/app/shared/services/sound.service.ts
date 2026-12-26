import {Injectable, signal} from '@angular/core';

/*
 * Sound (v0.37). The app speaks in events ("a card lands"); a sound set says which files play for each one.
 * A set is data: assets/sounds/<set>/set.json and its files. One set ships; a theme's or a game's own set later
 * is a new set id here, no new code.
 *
 * Browser only: nothing here reaches the server, and a game plays the same with the sound off.
 */

/** What the app can say. A set needs no file for an event: that event is then silent. */
export type SoundEvent =
  | 'card.slide'    // a card takes off
  | 'card.place'    // a card lands
  | 'card.gather'   // many cards move as one stack (a trick collected, a pile moved)
  | 'card.shuffle'  // one card of a pile that is shuffled comes in (see shuffle)
  | 'turn'          // this player can act now
  | 'button'        // this player pressed one of the game's buttons
  | 'refused'       // the game said no to what this player tried
  | 'message'       // a rule's message, banner or title shows
  | 'game.end';

export const SOUND_EVENTS: SoundEvent[] = ['card.slide', 'card.place', 'card.gather', 'card.shuffle', 'turn', 'button',
  'refused', 'message', 'game.end'];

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
}

/** assets/sounds/<set>/set.json */
interface SoundSetFile {
  name: string;
  sounds: Partial<Record<SoundEvent, SoundEntry>>;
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
const MUSIC_FADE_IN = 1.5, MUSIC_FADE_OUT = 0.6;

interface Voice {
  node: AudioBufferSourceNode;
  event: SoundEvent;
  /** When it starts and when it's over, on the audio clock. */
  at: number;
  end: number;
}

@Injectable({
  providedIn: 'root'
})
export class SoundService {
  private readonly KEY = 'cge-sound';

  readonly settings = signal<SoundSettings>(this.read());
  /** null until the set was looked for; false when the app has no sound files (the settings say so). */
  readonly hasSounds = signal<boolean | null>(null);
  readonly hasMusic = signal<boolean | null>(null);

  private context: AudioContext | null = null;
  private soundGain: GainNode | null = null;
  private musicGain: GainNode | null = null;

  private set: SoundSetFile | null = null;
  private loading: Promise<void> | null = null;
  private buffers = new Map<string, AudioBuffer>();
  /** Which recording of an event plays next. */
  private next = new Map<SoundEvent, number>();
  private lastAt = new Map<SoundEvent, number>();
  private voices = new Set<Voice>();

  private music: HTMLAudioElement | null = null;
  private musicStop: ReturnType<typeof setTimeout> | null = null;
  private atTable = false;

  constructor() {
    // A browser lets a page make sound only after the person has clicked or typed on it.
    const unlock = () => {
      if (!this.wanted() || this.context?.state === 'running') return;
      this.audio()?.resume().then(() => this.syncMusic(), () => undefined);
    };
    for (const type of ['pointerdown', 'keydown', 'touchend']) document.addEventListener(type, unlock, {passive: true});
    document.addEventListener('visibilitychange', () => this.syncMusic());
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
    this.atTable = on;
    if (on) void this.prepare();
    this.syncMusic();
  }

  /** Loads the set (a few small files; the music only when it plays). Safe to call again and again. */
  prepare(): Promise<void> {
    return this.loading ??= this.load();
  }

  /**
   * Plays an event's sound, now or after a delay (ms). Nothing happens while sounds are off, the set has none
   * for it, or the browser hasn't let the page make sound yet.
   */
  play(event: SoundEvent, delayMs = 0) {
    if (!this.settings().sounds || this.settings().muted) return;
    if (!this.set) {
      void this.prepare();
      return;
    }
    const entry = this.set.sounds[event];
    const context = this.context;
    if (!entry?.files?.length || !context || context.state !== 'running' || !this.soundGain) return;

    const at = context.currentTime + Math.max(0, delayMs) / 1000;
    const last = this.lastAt.get(event);
    if (last !== undefined && Math.abs(at - last) < (entry.gap ?? MIN_GAP) - 0.002) return;
    // What will be sounding at that moment (sounds asked for ahead of time count when they play, not before)
    const then = [...this.voices].filter(voice => voice.at <= at && voice.end > at);
    if (then.length >= MAX_VOICES || then.filter(voice => voice.event === event).length >= MAX_OF_ONE) return;

    const turn = this.next.get(event) ?? 0;
    this.next.set(event, (turn + 1) % entry.files.length);
    const buffer = this.buffers.get(entry.files[turn % entry.files.length]);
    if (!buffer) return;
    this.lastAt.set(event, at);

    // Never twice the same: a little higher or lower, a little louder or softer
    const wander = entry.pitch ?? 0.05;
    const node = context.createBufferSource();
    node.buffer = buffer;
    node.playbackRate.value = 1 + (Math.random() * 2 - 1) * wander;
    const gain = context.createGain();
    gain.gain.value = (entry.volume ?? 1) * (wander ? 1.12 - Math.random() * (entry.softer ?? 0.24) : 1);
    node.connect(gain).connect(this.soundGain);
    const voice: Voice = {node, event, at, end: at + buffer.duration / node.playbackRate.value};
    this.voices.add(voice);
    node.onended = () => {
      this.voices.delete(voice);
      gain.disconnect();
    };
    node.start(at);
  }

  /** v0.56: a pile is shuffled, its cards come in at these times (ms from now): a short tick for each of them. */
  shuffle(times: number[]) {
    times.forEach(at => this.play('card.shuffle', at));
  }

  /** Drops the sounds that haven't started yet (the cards were landed at once); with `all`, the playing ones too. */
  hush(all = false) {
    const now = this.context?.currentTime ?? 0;
    for (const voice of [...this.voices]) {
      if (!all && voice.at <= now + 0.01) continue;
      try {
        voice.node.stop();
      } catch {
        // Already over.
      }
      this.voices.delete(voice);
    }
  }

  private wanted(): boolean {
    return !this.settings().muted && (this.settings().sounds || this.settings().music);
  }

  /** The page's audio output, made the first time it's needed. */
  private audio(): AudioContext | null {
    if (this.context) return this.context;
    const Context: typeof AudioContext | undefined = window.AudioContext ?? (window as any).webkitAudioContext;
    if (!Context) return null;
    this.context = new Context();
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
    const files = [...new Set(SOUND_EVENTS.flatMap(event => set.sounds?.[event]?.files ?? []))];
    await Promise.all(files.map(async file => {
      try {
        const answer = await fetch(folder + file);
        if (!answer.ok) throw new Error(String(answer.status));
        if (reader) this.buffers.set(file, await reader.decodeAudioData(await answer.arrayBuffer()));
      } catch {
        // A missing or unreadable file: that sound is skipped, the others play.
      }
    }));
    this.set = {name: set.name, sounds: set.sounds ?? {}, music: set.music ?? null};
    this.hasSounds.set(this.buffers.size > 0);
    this.hasMusic.set(!!set.music?.file);
    this.syncMusic();
  }

  /** Music plays while the player wants it, a table is shown and the page is in front; it fades in and out. */
  private syncMusic() {
    const track = this.set?.music;
    const context = this.context;
    if (!context || !this.musicGain) return;
    const on = this.settings().music && !this.settings().muted && this.atTable && !document.hidden && !!track?.file && context.state === 'running';
    const level = this.musicGain.gain;
    level.cancelScheduledValues(context.currentTime);
    level.setValueAtTime(level.value, context.currentTime);
    if (this.musicStop) clearTimeout(this.musicStop);
    this.musicStop = null;

    if (on) {
      if (!this.music) {
        // Loaded only now: the track is no part of the page's first load
        this.music = new Audio(`assets/sounds/${SET}/${track!.file}`);
        this.music.loop = true;
        context.createMediaElementSource(this.music).connect(this.musicGain);
      }
      level.linearRampToValueAtTime(this.settings().musicVolume * (track!.volume ?? 1), context.currentTime + MUSIC_FADE_IN);
      this.music.play().catch(() => undefined);
    } else if (this.music && !this.music.paused) {
      level.linearRampToValueAtTime(0, context.currentTime + MUSIC_FADE_OUT);
      const music = this.music;
      this.musicStop = setTimeout(() => music.pause(), MUSIC_FADE_OUT * 1000 + 50);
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
