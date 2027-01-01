import {computed, inject, Injectable, signal} from '@angular/core';
import {SoundService} from '../shared/services/sound.service';
import {Mood} from './chapter';
import {babble, Happening, happening, RATE, VOICES} from './toon';

const ON_KEY = 'cge.sam-sound', VOICE_KEY = 'cge.sam-voice';

/** These say it instead of his voice: the line that comes with them has no tune of its own. */
const SPEAKS: readonly Happening[] = ['right', 'wrong', 'card', 'caught'];
/** The line comes this much later at most (ms: the runner's next look at the page). */
const LINE_COMES = 700;
/** Whoever has to wait longer than this for his turn isn't heard at all (ms). */
const LONGEST_WAIT = 650;
/** Plops closer than this belong together (ms), and never two at once. */
const HANDFUL = 1200, APART = 90;

/**
 * v0.63: Sam is heard. One sound at a time, with the app's volume and its switch, and a switch of his own beside him. A sound the
 * player waits for (it lands, right, wrong) comes at once and ends what is heard; his voice waits for its turn.
 */
@Injectable({providedIn: 'root'})
export class SamSoundService {
  private readonly app = inject(SoundService);

  private readonly own = signal(localStorage.getItem(ON_KEY) !== 'off');
  readonly on = computed(() => this.own() && this.app.settings().sounds && !this.app.settings().muted);
  readonly voices = VOICES.length;
  readonly voice = signal(Math.min(VOICES.length - 1, Math.max(0, Number(localStorage.getItem(VOICE_KEY)) || 0)));

  /** Until then a line has no tune (performance.now). */
  private spokenFor = 0;
  private plops = 0;
  private ploppedAt = 0;

  /** Switched on, he is heard, also when the app was silent. */
  toggle() {
    const on = !this.on();
    this.own.set(on);
    localStorage.setItem(ON_KEY, on ? 'on' : 'off');
    if (!on) return this.app.endMade();
    if (!this.app.settings().sounds || this.app.settings().muted) this.app.change({sounds: true, muted: false});
    void this.app.wake().then(() => this.play(babble(this.voice(), 'smile', 'Here I am'), null));
  }

  /** Picks a voice, and lets it be heard in this mood. */
  pick(voice: number, mood: Mood) {
    this.voice.set(voice);
    localStorage.setItem(VOICE_KEY, String(voice));
    if (!this.on()) return this.toggle();
    void this.app.wake().then(() => this.play(babble(voice, mood, 'This is how I sound now'), null));
  }

  /** A line of his begins. */
  say(words: string, mood: Mood) {
    if (performance.now() < this.spokenFor) return void (this.spokenFor = 0);
    this.play(babble(this.voice(), mood, words), LONGEST_WAIT);
  }

  happens(what: Happening) {
    const now = performance.now();
    if (what === 'plop') {
      if (now - this.ploppedAt < APART) return;
      this.plops = now - this.ploppedAt < HANDFUL ? this.plops + 1 : 0;
      this.ploppedAt = now;
    }
    const samples = happening(what, this.plops);
    if (SPEAKS.includes(what)) this.spokenFor = now + Math.max(LINE_COMES, samples.length / RATE * 1000);
    this.play(samples, what === 'sparkle' ? LONGEST_WAIT : null);
  }

  private play(samples: Float32Array<ArrayBuffer>, longestWait: number | null) {
    if (this.on()) this.app.playMade(samples, RATE, longestWait);
  }
}
