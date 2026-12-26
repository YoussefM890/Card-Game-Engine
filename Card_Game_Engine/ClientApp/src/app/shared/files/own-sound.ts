/*
 * A sound file made ready to be heard at the right time and loudness. Every sound has its moment: the knock of a card, the
 * crash of a wave. It is found here, and a maker can put it elsewhere (GameFile.moment). A card lands exactly on it.
 */

export interface SoundShape {
  /** Seconds of silence skipped at the start. */
  from: number;
  /** What brings it to the app's loudness. */
  gain: number;
  /** Seconds from the file's start to its moment, as found. */
  moment: number;
}

export interface OwnSound extends SoundShape {
  buffer: AudioBuffer;
}

/** The loudest 50 ms of the app's own sounds, on average (their files are about this loud before their volume). */
const APP_LOUDNESS = 0.2;
/** The moment is where a sound first gets this loud, next to its loudest. */
const MOMENT_LOUDNESS = 0.5;
/** A moment later than this (seconds) is not found: such a sound begins on time, whatever comes in it. */
const LATEST_FOUND = 1.5;
/** When there is no time to hear a sound from its start, at least this much before its moment is heard. */
const LEAD_IN = 0.03;

export async function readOwnSound(url: string): Promise<OwnSound> {
  const answer = await fetch(url);
  if (!answer.ok) throw new Error(String(answer.status));
  const Offline: typeof OfflineAudioContext = window.OfflineAudioContext ?? (window as any).webkitOfflineAudioContext;
  const buffer = await new Offline(2, 1, 44100).decodeAudioData(await answer.arrayBuffer());
  return {buffer, ...levels(buffer)};
}

/** How loud a sound is in each stretch of so many seconds. */
function loudness(samples: Float32Array, rate: number, seconds: number): number[] {
  const size = Math.max(1, Math.round(rate * seconds)), result: number[] = [];
  for (let at = 0; at < samples.length; at += size) {
    let sum = 0;
    const end = Math.min(samples.length, at + size);
    for (let i = at; i < end; i++) sum += samples[i] * samples[i];
    result.push(Math.sqrt(sum / size));
  }
  return result;
}

export function levels(buffer: Pick<AudioBuffer, 'sampleRate' | 'getChannelData'>): SoundShape {
  const samples = buffer.getChannelData(0), rate = buffer.sampleRate;
  let peak = 0;
  for (const value of samples) peak = Math.max(peak, Math.abs(value));
  if (peak < 0.0005) return {from: 0, gain: 1, moment: 0}; // silence
  let first = 0;
  while (Math.abs(samples[first]) < peak * 0.02) first++;
  const from = Math.max(0, first / rate - 0.004);

  // The first loud place, smoothed so a single click doesn't count
  const STEP = 0.005, parts = loudness(samples, rate, STEP);
  const smooth = parts.map((part, i) => (part + (parts[i - 1] ?? 0) + (parts[i + 1] ?? 0)) / 3);
  const enough = Math.max(...smooth) * MOMENT_LOUDNESS;
  const found = Math.max(from, smooth.findIndex(part => part >= enough) * STEP);

  // never so loud that the peaks are cut off
  const gain = Math.min(6, 1 / peak, APP_LOUDNESS / Math.max(...loudness(samples, rate, 0.05), 0.0001));
  return {from, gain, moment: found > LATEST_FOUND ? from : found};
}

/** When to start a sound, and where in it. */
export interface SoundStart {
  /** On the audio clock. */
  at: number;
  /** Seconds into the file. */
  from: number;
  /** When its moment is heard, on the audio clock (for a sound that only has to begin on time: when it starts). */
  moment: number;
  /** Something was skipped: it must not begin with a click. */
  cut: boolean;
}

/**
 * Starts a sound so that its moment is heard exactly `at`: as much earlier as its moment is into it. When there isn't that
 * much time left (a card takes off right now), the start of the sound is skipped instead.
 */
export function onTime(sound: { from: number, moment: number }, at: number, now: number, rate = 1): SoundStart {
  const lead = Math.max(0, sound.moment - sound.from), wanted = at - lead / rate;
  const start = Math.max(now, wanted);
  const skipped = Math.min(Math.max(0, (start - wanted) * rate), Math.max(0, lead - LEAD_IN));
  return {at: start, from: sound.from + skipped, moment: start + (lead - skipped) / rate, cut: skipped > 0};
}

/** The sound as a picture: how loud each of so many equal parts of it is, 0 to 1. */
export function pictureOf(buffer: Pick<AudioBuffer, 'getChannelData'>, parts: number): number[] {
  const samples = buffer.getChannelData(0), size = Math.max(1, samples.length / parts);
  const tops = Array.from({length: parts}, (_, i) => {
    let top = 0;
    for (let k = Math.floor(i * size); k < Math.min(samples.length, (i + 1) * size); k++) top = Math.max(top, Math.abs(samples[k]));
    return top;
  });
  const most = Math.max(...tops, 0.0001);
  return tops.map(top => top / most);
}
