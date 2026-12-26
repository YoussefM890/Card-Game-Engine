/*
 * A game's own files (v0.57): "files" in the game JSON, by id. The game says what each file is, never its bytes; the
 * bytes are found by the file's hash (file-store.ts in this browser, the room's while it is open, "fileData" in a
 * downloaded game file). The server has the same numbers and checks (Engine/Files/GameFiles.cs; a test compares them).
 */

export type GameFileKind = 'picture' | 'sound' | 'music';

export interface GameFile {
  /** What people read. The id stays when it changes, so nothing that names the file breaks. */
  name?: string;
  kind: GameFileKind;
  type?: string;
  size?: number;
  /** SHA-256 of the bytes. Neither this nor src: a place that waits for its file (an AI can name one, not make one). */
  hash?: string;
  /** A file the app itself has (a Library game's). */
  src?: string;
  seconds?: number;
  /** 0 to 100; left out: 100. */
  volume?: number;
  /** A sound's moment, in seconds from the file's start: what a card lands on. Left out: found by itself (own-sound.ts). */
  moment?: number;
}

export type GameFiles = Record<string, GameFile>;

export const FILE_LIMITS: Record<GameFileKind, { bytes: number, seconds?: number }> = {
  picture: {bytes: 700_000},
  sound: {bytes: 1_000_000, seconds: 15},
  music: {bytes: 5_000_000},
};
export const MAX_FILES = 40;
export const MAX_TOTAL = 12_000_000;

/** What each kind may be: what every phone and browser CGE runs on shows or plays. */
export const FILE_TYPES: Record<GameFileKind, string[]> = {
  picture: ['image/webp', 'image/png', 'image/jpeg'],
  sound: ['audio/mpeg', 'audio/mp4', 'audio/wav', 'audio/aac'],
  music: ['audio/mpeg', 'audio/mp4', 'audio/wav', 'audio/aac'],
};

const ID = /^[a-z0-9][a-z0-9_\-]{0,47}$/;
const HASH = /^[0-9a-f]{64}$/;
const SRC = /^assets\/game-files\/[a-z0-9_\-]+(\/[a-z0-9_\-]+)*\.(webp|png|jpg|mp3|m4a|wav|aac)$/;

export const isHash = (value: unknown): value is string => typeof value === 'string' && HASH.test(value);

/** What the file is, told from its first bytes (a name or a type may say anything). */
export function fileTypeOf(bytes: Uint8Array): string | null {
  const text = (from: number, to: number) => String.fromCharCode(...bytes.subarray(from, to));
  if (bytes.length < 12) return null;
  if (bytes[0] === 0x89 && text(1, 4) === 'PNG') return 'image/png';
  if (bytes[0] === 0xff && bytes[1] === 0xd8 && bytes[2] === 0xff) return 'image/jpeg';
  if (text(0, 4) === 'RIFF') return text(8, 12) === 'WEBP' ? 'image/webp' : text(8, 12) === 'WAVE' ? 'audio/wav' : null;
  if (text(4, 8) === 'ftyp') return 'audio/mp4';
  if (text(0, 3) === 'ID3') return 'audio/mpeg';
  if (bytes[0] === 0xff && (bytes[1] & 0xe0) === 0xe0) {
    if ((bytes[1] & 0x06) === 0x02) return 'audio/mpeg';
    if ((bytes[1] & 0x06) === 0 && (bytes[1] & 0xf0) === 0xf0) return 'audio/aac';
  }
  return null;
}

/** Only what CGE knows of an imported "files" block; null when none is left. */
export function normalizeFiles(value: any): GameFiles | null {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
  const out: GameFiles = {};
  for (const [id, file] of Object.entries<any>(value)) {
    if (!ID.test(id) || !file || !(file.kind in FILE_LIMITS) || Object.keys(out).length >= MAX_FILES) continue;
    const kept: GameFile = {name: typeof file.name === 'string' && file.name.trim() ? file.name.trim().slice(0, 60) : id, kind: file.kind};
    if (typeof file.src === 'string' && SRC.test(file.src)) kept.src = file.src;
    else if (isHash(file.hash) && file.size > 0 && file.size <= FILE_LIMITS[kept.kind].bytes) {
      kept.hash = file.hash;
      kept.size = Math.round(file.size);
    }
    if (typeof file.type === 'string') kept.type = file.type.slice(0, 40);
    if (Number.isFinite(file.seconds) && file.seconds > 0) kept.seconds = Math.round(file.seconds * 10) / 10;
    if (Number.isFinite(file.volume) && file.volume < 100) kept.volume = Math.max(0, Math.round(file.volume));
    if (kept.kind === 'sound' && Number.isFinite(file.moment) && file.moment >= 0) kept.moment = Math.round(Math.min(file.moment, FILE_LIMITS.sound.seconds!) * 1000) / 1000;
    out[id] = kept;
  }
  return Object.keys(out).length ? out : null;
}

/** The id a name gives ("Victory march!": victory_march, one plain word, so a formula and code can say it). */
export const fileId = (name: string): string =>
  (name ?? '').trim().toLowerCase().replace(/[^a-z0-9]+/g, '_').slice(0, 48).replace(/^_+|_+$/g, '');

/** An id nothing has yet, from a name; `taken`: a name that means something of the app's (a table, a sound). */
export function freeFileId(files: GameFiles | null | undefined, name: string, taken: (id: string) => boolean = () => false): string {
  const base = fileId(name).slice(0, 44).replace(/_+$/, '') || 'file';
  let id = base;
  for (let n = 2; files?.[id] || taken(id); n++) id = `${base}_${n}`;
  return id;
}

/**
 * The file a rule or the look names, by its id or its name. `ofTheApp`: the app has something of that name too (its sound
 * "coin", its table "walnut"), which then means the app's: a file is only meant by its very id.
 */
export function findFile(files: GameFiles | null | undefined, name: string | null | undefined, ofTheApp: (name: string) => boolean = () => false): { id: string, file: GameFile } | null {
  const wanted = (name ?? '').trim();
  if (!files || !wanted) return null;
  if (files[wanted]) return {id: wanted, file: files[wanted]};
  if (wanted === 'none' || ofTheApp(wanted)) return null;
  const id = fileId(wanted);
  if (!id) return null;
  if (files[id]) return {id, file: files[id]};
  // An id written with - (victory-march) is the same one
  const all = Object.entries(files);
  const byName = all.find(([key]) => fileId(key) === id) ?? all.find(([, file]) => fileId(file.name ?? '') === id);
  return byName ? {id: byName[0], file: byName[1]} : null;
}

export const hasFile = (file: GameFile | null | undefined): boolean => !!(file?.hash || file?.src);

/** The bytes of all of them together; the same file under two ids counts once. */
export const filesSize = (files: GameFiles | null | undefined): number =>
  [...new Map(Object.values(files ?? {}).filter(f => f.hash).map(f => [f.hash, f.size ?? 0])).values()].reduce((sum, size) => sum + size, 0);

/** Every file a game names, its other ways to play included: what must not be thrown away, and what a download holds. */
export function fileHashesOf(game: any): string[] {
  const lists = [game?.files, ...(Array.isArray(game?.variants) ? game.variants.map((v: any) => v?.changes?.files) : [])];
  return [...new Set(lists.flatMap(list => Object.values<any>(list && typeof list === 'object' ? list : {}).map(f => f?.hash)).filter(isHash))];
}

/** 4,812,000: "4.8 MB"; 48,000: "48 KB". */
export const fileSizeText = (bytes: number): string =>
  bytes >= 950_000 ? `${(bytes / 1_000_000).toFixed(1).replace(/\.0$/, '')} MB` : `${Math.max(1, Math.round(bytes / 1000))} KB`;

/** 74.2: "1:14"; 3.4: "3.4 s". */
export const secondsText = (seconds: number | undefined): string => !seconds ? '' : seconds < 20
  ? `${seconds.toFixed(1).replace(/\.0$/, '')} s`
  : `${Math.floor(Math.round(seconds) / 60)}:${String(Math.round(seconds) % 60).padStart(2, '0')}`;

/**
 * The files after an AI changed the game: the ones there stay exactly as they are (an AI is never shown a file and can't
 * make one), and a name it added is a place that waits for its file.
 */
export function mergeFiles(was: GameFiles | null | undefined, now: any): GameFiles | null {
  const added = Object.entries(normalizeFiles(now) ?? {}).map(([id, {name, kind}]) => [id, {name, kind}] as const);
  const all: GameFiles = {...Object.fromEntries(added), ...(was ?? {})};
  return Object.keys(all).length ? all : null;
}
