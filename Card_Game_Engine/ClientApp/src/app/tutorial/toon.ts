import type {Mood} from './chapter';

/**
 * v0.63: how Sam sounds. Short cartoon tones, worked out here: nothing recorded, no files. A line of his begins with a small
 * tune of a few syllables, never longer than about half a second; the same line always has the same one. Pure functions, so a
 * test can look at every sound (tests/toon.test.mjs).
 */
export const RATE = 24000;

/** One tone. */
interface Tone {
  hz: number;
  /** Seconds. */
  long: number;
  /** The pitch it slides to, and how (above 1: late, below: early). */
  to?: number;
  bend?: number;
  /** How loud its overtones are: the first is the tone itself. */
  over?: readonly number[];
  /** A mouth that opens so far (Hz) and closes again: it says "wah". */
  mouth?: number;
  /** It trembles, as a share of its pitch. */
  wobble?: number;
  /** It rings out this fast (seconds). */
  fade?: number;
  up?: number;
  down?: number;
  loud?: number;
}

const ROUND = [1, .12], SOFT = [1, 0, .3, 0, .12, 0, .05];
const TWO_PI = 2 * Math.PI, OVERTONES = 12;

export function tone({hz, long, to = hz, bend = 1, over = ROUND, mouth, wobble = 0, fade, up = .006, down = .03, loud = 1}: Tone): Float32Array<ArrayBuffer> {
  const samples = new Float32Array(Math.round(RATE * long));
  let turn = 0;
  for (let i = 0; i < samples.length; i++) {
    const at = i / RATE, part = at / long;
    const pitch = hz * (to / hz) ** (part ** bend) * (1 + wobble * Math.sin(TWO_PI * 11 * at));
    turn += TWO_PI * pitch / RATE;
    let value = 0;
    if (mouth) {
      const open = 320 + (mouth - 320) * Math.sin(Math.PI * part) ** 1.5;
      for (let k = 1; k <= OVERTONES && k * pitch < RATE / 3; k++) value += (Math.exp(-(((k * pitch - open) / 330) ** 2)) + .16 / k) * Math.sin(k * turn);
    } else over.forEach((share, k) => value += share && share * Math.sin((k + 1) * turn));
    samples[i] = value * loud * Math.min(1, at / up, (long - at) / down) * (fade ? Math.exp(-at / fade) : 1);
  }
  return samples;
}

/** One after the other; a number is a pause (seconds), several in a list sound together. */
function after(...parts: (number | Tone | readonly Tone[])[]): Float32Array<ArrayBuffer> {
  const placed: { at: number, samples: Float32Array }[] = [];
  let at = 0;
  for (const part of parts) {
    if (typeof part === 'number') {
      at += Math.round(part * RATE);
      continue;
    }
    const tones = (Array.isArray(part) ? part as readonly Tone[] : [part as Tone]).map(tone);
    for (const samples of tones) placed.push({at, samples});
    at += Math.max(...tones.map(samples => samples.length));
  }
  const all = new Float32Array(at);
  for (const {at, samples} of placed) samples.forEach((value, i) => all[at + i] += value);
  return all;
}

/** Brings a sound to its loudness (its loudest 50 ms), never so far that its peaks are cut. */
function fit(samples: Float32Array<ArrayBuffer>, loud: number): Float32Array<ArrayBuffer> {
  const size = RATE / 20;
  let most = .0001, peak = .0001;
  for (let at = 0; at < samples.length; at += size) {
    const part = samples.subarray(at, at + size);
    most = Math.max(most, Math.sqrt(part.reduce((sum, value) => sum + value * value, 0) / size));
  }
  for (const value of samples) peak = Math.max(peak, Math.abs(value));
  const gain = Math.min(loud / most, .9 / peak);
  return samples.map(value => value * gain);
}

const higher = (hz: number, halfTones: number) => hz * 2 ** (halfTones / 12);

// ---- What happens

/** The sounds beside his voice. */
export type Happening = 'sparkle' | 'plop' | 'right' | 'wrong' | 'card' | 'caught';

const C = 523.25, note = (halfTones: number, long: number, more: Partial<Tone> = {}): Tone => ({hz: higher(C, halfTones), long, over: SOFT, ...more});
const chord = (halfTones: readonly number[], long: number, fade: number) => halfTones.map(it => note(it, long, {fade, down: .08}));

/** `times`: how many of it came right before (every plop of a handful is a little higher). */
export function happening(what: Happening, times = 0): Float32Array<ArrayBuffer> {
  switch (what) {
    // Something new leaves his hand…
    case 'sparkle': return fit(after(...[16, 21, 28].map(it => note(it, .055, {over: ROUND, fade: .04}))), .05);
    // … and lands
    case 'plop': {
      const up = Math.min(times, 7);
      return fit(after({hz: higher(430, up), to: higher(170, up), long: .075, down: .02}), .13);
    }
    // Ta-da!
    case 'right': return fit(after(note(-5, .085), .025, chord([0, 4, 7, 12], .34, .16)), .1);
    // Uh-oh. (Soft: it is no buzzer.)
    case 'wrong': return fit(after({hz: 392, to: 370, long: .12, down: .04}, .05, {hz: 311, to: 294, long: .2, down: .1}), .14);
    // A card for the collection
    case 'card': return fit(after(note(-5, .08), .03, note(-5, .08), .03, note(-5, .08), .03, chord([0, 4], .16, .3), .02, chord([-1, 2], .1, .3), .02, chord([0, 4, 7, 12], .6, .28)), .13);
    // Caught: his feet slip, and he bounces
    case 'caught': return fit(after({hz: 880, to: 196, long: .34, bend: 1.3, wobble: .03, down: .02}, .02, {hz: 150, to: 420, long: .1, loud: 1.1}, .02, {hz: 170, to: 360, long: .08, loud: .7}), .11);
  }
}

// ---- His voice

/** Half tones above his own pitch; two in a list: it slides from one to the other. */
type Tune = readonly (number | readonly [number, number])[];

/** What he sounds like in each mood: how long a syllable is (seconds), and the tunes, short ones for short lines. */
const TUNES: Record<Mood, { pace: number, tunes: readonly Tune[] }> = {
  // Happy: it goes up
  smile: {pace: .092, tunes: [[0, 5], [2, 7], [0, 4, 7], [4, 2, 7], [0, 4, 2, 7], [2, 0, 4, 9], [0, 2, 4, 2, 7], [4, 7, 4, 0, 5]]},
  // Cheeky: hihihi
  laugh: {pace: .072, tunes: [[7, 9], [9, 7, 9], [7, 5, 9], [9, 5, 9, 5], [7, 7, 5, 10], [9, 7, 9, 7, 12], [5, 9, 5, 9, 4]]},
  // Surprised: whoop!
  wow: {pace: .1, tunes: [[[0, 12]], [0, [2, 14]], [2, [0, 11]], [4, 0, [3, 15]], [0, 0, [5, 16]]]},
  // Thinking: hmm… hm?
  think: {pace: .14, tunes: [[[0, -2], [-3, 2]], [0, [-3, 1]], [2, 0, [-3, 2]], [0, -3, [-1, 4]]]},
  // Sad: it sinks
  sad: {pace: .145, tunes: [[[4, -1]], [4, [2, -3]], [3, 2, [0, -5]], [5, 3, [1, -4]]]},
};
/** A slide needs this much longer than a syllable. */
const SLIDE = 1.8;

interface Voice {
  /** His own pitch (Hz). */
  hz: number;
  loud: number;
  /** One syllable. `many`: a number that differs from one to the next. */
  says(from: number, to: number | null, long: number, many: number): (number | Tone)[];
}

/** Three to choose from. (On trial until one is picked: sam-sound.component.ts.) */
export const VOICES: readonly Voice[] = [
  // Bubbles: every syllable is a small round drop that goes up
  {hz: 330, loud: .105, says: (from, to, long) => [{hz: to ? from : from * .8, to: to ?? from * 1.22, bend: .8, long: long * .84, up: .01, down: .03}, long * .16]},
  // Wah wah: a small mouth that opens and closes
  {hz: 233, loud: .078, says: (from, to, long, many) => [{hz: from, to: to ?? from * .97, long: long * .92, mouth: [900, 1300, 750, 1100][many % 4], up: .014, down: .03}, long * .08]},
  // Squeak: high and tiny, like a toy
  {hz: 740, loud: .07, says: (from, to, long) => [{hz: to ? from : from * 1.09, to: to ?? from * .97, bend: .6, over: [1, .3, .08], wobble: to ? .025 : 0, long: long * .62, up: .004, down: .025}, long * .38]},
];

/** A number that is always the same for the same words. */
const numberOf = (words: string) => [...words].reduce((sum, letter) => Math.imul(sum ^ letter.charCodeAt(0), 16777619) >>> 0, 2166136261);

/** The start of a line, as he says it. */
export function babble(voice: number, mood: Mood, words: string): Float32Array<ArrayBuffer> {
  const {hz, loud, says} = VOICES[voice] ?? VOICES[0], {pace, tunes} = TUNES[mood], many = numberOf(words);
  const wanted = Math.min(5, 1 + Math.ceil(words.split(/\s+/).length / 3)), near = Math.min(...tunes.map(tune => Math.abs(tune.length - wanted)));
  const fitting = tunes.filter(tune => Math.abs(tune.length - wanted) === near), tune = fitting[many % fitting.length];
  const own = higher(hz, (many >>> 8) % 4 - 1.5); // (a little higher or lower from line to line)
  return fit(after(...tune.flatMap((it, i) => typeof it === 'number' ? says(higher(own, it), null, pace, (many >>> 4) + i)
    : says(higher(own, it[0]), higher(own, it[1]), pace * SLIDE, (many >>> 4) + i))), loud);
}
