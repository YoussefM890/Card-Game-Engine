import {FILE_LIMITS, FILE_TYPES, fileSizeText, fileTypeOf, GameFile, GameFileKind, secondsText} from './file-rules';
import {hashOf} from './file-hash';

/** A file ready to be the game's: what the game says about it, and its bytes. */
export interface PreparedFile {
  file: GameFile;
  blob: Blob;
}

/** Longest side of a table picture: sharp on a big screen, and a photo fits in the limit. */
const LONGEST_SIDE = 1920;

/** What a file picker offers for each kind. */
export const FILE_ACCEPT: Record<GameFileKind, string> = {
  picture: 'image/*',
  sound: 'audio/*,.mp3,.m4a,.wav,.ogg,.flac',
  music: '.mp3,.m4a,.wav,.aac,audio/mpeg,audio/mp4,audio/wav,audio/aac',
};

/**
 * Makes a file the maker picked fit (a photo smaller, a sound something every phone plays) and works out its hash.
 * Throws an Error whose message is for the maker: what is wrong and what to do.
 */
export async function prepareFile(given: File, kind: GameFileKind): Promise<PreparedFile> {
  const name = given.name.replace(/\.[^.]+$/, '').replace(/[_\-]+/g, ' ').trim().slice(0, 60) || kind;
  const made = kind === 'picture' ? await picture(given) : kind === 'sound' ? await sound(given) : await tune(given);
  const hash = await hashOf(new Uint8Array(await made.blob.arrayBuffer()));
  const file: GameFile = {name: name[0].toUpperCase() + name.slice(1), kind, type: made.blob.type, size: made.blob.size, hash};
  if (made.seconds) file.seconds = Math.max(0.1, Math.round(made.seconds * 10) / 10);
  return {file, blob: made.blob};
}

async function picture(given: File): Promise<{ blob: Blob, seconds?: number }> {
  const url = URL.createObjectURL(given);
  try {
    const image = new Image();
    image.src = url;
    await image.decode().catch(() => {
      throw new Error(`"${given.name}" can't be opened as a picture. A JPG, PNG or WebP works.`);
    });
    const [width, height] = [image.naturalWidth || LONGEST_SIDE, image.naturalHeight || LONGEST_SIDE];
    const type = fileTypeOf(new Uint8Array(await given.slice(0, 32).arrayBuffer()));
    if (type && FILE_TYPES.picture.includes(type) && given.size <= FILE_LIMITS.picture.bytes && Math.max(width, height) <= LONGEST_SIDE)
      return {blob: given.slice(0, given.size, type)};
    const canvas = document.createElement('canvas');
    for (let longest = Math.min(LONGEST_SIDE, Math.max(width, height)); longest >= 480; longest = Math.round(longest * 0.75)) {
      const scale = longest / Math.max(width, height);
      canvas.width = Math.max(1, Math.round(width * scale));
      canvas.height = Math.max(1, Math.round(height * scale));
      canvas.getContext('2d')!.drawImage(image, 0, 0, canvas.width, canvas.height);
      for (const quality of [0.86, 0.74, 0.6]) {
        // (Safari writes no WebP and answers with a PNG: then JPG)
        for (const wanted of ['image/webp', 'image/jpeg']) {
          const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, wanted, quality));
          if (blob?.type === wanted && blob.size <= FILE_LIMITS.picture.bytes) return {blob};
          if (blob?.type === wanted) break;
        }
      }
    }
    throw new Error(`"${given.name}" could not be made small enough.`);
  } finally {
    URL.revokeObjectURL(url);
  }
}

const isWav = (type: string | null) => type === 'audio/wav';

async function sound(given: File): Promise<{ blob: Blob, seconds: number }> {
  const {bytes, seconds: most} = FILE_LIMITS.sound;
  const buffer = await decode(given);
  if (buffer.duration > most! + 0.4) {
    throw new Error(`"${given.name}" lasts ${secondsText(buffer.duration)}; a sound may last ${most} seconds. Cut it shorter, or add it as the game's music.`);
  }
  const type = fileTypeOf(new Uint8Array(await given.slice(0, 32).arrayBuffer()));
  if (type && FILE_TYPES.sound.includes(type) && given.size <= (isWav(type) ? bytes / 2 : bytes)) {
    return {blob: given.slice(0, given.size, type), seconds: buffer.duration};
  }
  // A kind some phones can't play (OGG, FLAC), or too big: written again as one channel every browser reads
  const rate = [44100, 32000, 22050].find(r => 44 + Math.ceil(buffer.duration * r) * 2 <= bytes) ?? 22050;
  return {blob: wav(await oneChannel(buffer, rate), rate), seconds: buffer.duration};
}

async function tune(given: File): Promise<{ blob: Blob, seconds: number }> {
  const type = fileTypeOf(new Uint8Array(await given.slice(0, 32).arrayBuffer()));
  if (!type || !FILE_TYPES.music.includes(type)) {
    throw new Error(`"${given.name}" is not a kind of music file every phone plays. Save it as MP3 or M4A and add that.`);
  }
  const {bytes} = FILE_LIMITS.music;
  if (given.size > bytes) {
    throw new Error(`"${given.name}" has ${fileSizeText(given.size)}; a tune may have ${fileSizeText(bytes)}. Saved as MP3 at 128 kbit/s, about 5 minutes fit.`);
  }
  const blob = given.slice(0, given.size, type);
  return {blob, seconds: await lengthOf(blob, given.name)};
}

/** How long a tune is, read by the browser's own player (a whole tune decoded would take 100 MB). */
function lengthOf(blob: Blob, name: string): Promise<number> {
  const url = URL.createObjectURL(blob);
  return new Promise<number>((resolve, reject) => {
    const audio = new Audio();
    audio.preload = 'metadata';
    audio.onloadedmetadata = () => resolve(Number.isFinite(audio.duration) ? audio.duration : 0);
    audio.onerror = () => reject(new Error(`"${name}" can't be played. Save it as MP3 or M4A and add that.`));
    audio.src = url;
  }).finally(() => URL.revokeObjectURL(url));
}

const Offline = (): typeof OfflineAudioContext => window.OfflineAudioContext ?? (window as any).webkitOfflineAudioContext;

async function decode(given: File): Promise<AudioBuffer> {
  try {
    return await new (Offline())(1, 1, 44100).decodeAudioData(await given.arrayBuffer());
  } catch {
    throw new Error(`"${given.name}" can't be opened as a sound. An MP3, M4A or WAV works.`);
  }
}

async function oneChannel(buffer: AudioBuffer, rate: number): Promise<Float32Array> {
  const offline = new (Offline())(1, Math.max(1, Math.ceil(buffer.duration * rate)), rate);
  const node = offline.createBufferSource();
  node.buffer = buffer;
  node.connect(offline.destination);
  node.start();
  return (await offline.startRendering()).getChannelData(0);
}

/** One channel of 16 bits as a WAV file. */
export function wav(samples: Float32Array, rate: number): Blob {
  const view = new DataView(new ArrayBuffer(44 + samples.length * 2));
  const text = (at: number, value: string) => [...value].forEach((c, i) => view.setUint8(at + i, c.charCodeAt(0)));
  text(0, 'RIFF');
  view.setUint32(4, 36 + samples.length * 2, true);
  text(8, 'WAVEfmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true);
  view.setUint16(22, 1, true);
  view.setUint32(24, rate, true);
  view.setUint32(28, rate * 2, true);
  view.setUint16(32, 2, true);
  view.setUint16(34, 16, true);
  text(36, 'data');
  view.setUint32(40, samples.length * 2, true);
  samples.forEach((value, i) => view.setInt16(44 + i * 2, Math.max(-1, Math.min(1, value)) * 0x7fff, true));
  return new Blob([view.buffer], {type: 'audio/wav'});
}
