import {fileHashesOf, fileTypeOf, isHash} from './file-rules';
import {hashOf} from './file-hash';
import {keepFile, storedFile} from './file-store';

/*
 * A game file on disk carries its own files with it: "fileData" holds their bytes by hash (base64). v0.62: it also says which
 * version of the app made it ("madeWith"), and what the Library says of the game when it comes from there ("inLibrary").
 * Only there: the builder, My games and the table never hold any of it.
 */

/** What the Library says of a game, as its file carries it. */
export interface InLibrary {
  id: string;
  title: string;
  description: string;
  tags: string[];
  /** Base64. */
  pictures: string[];
}

/** What a game file says beside the game. */
export interface BesideTheGame {
  madeWith?: string;
  inLibrary?: InLibrary;
}

export const saysMoreThanTheGame = (text: string): boolean => /"(fileData|madeWith|inLibrary)"/.test(text);

/** A file of a Library game, from the server (v0.62); null when it isn't one, or can't be fetched. */
async function libraryFile(hash: string): Promise<Blob | null> {
  const answer = await fetch(`/api/library/files/${hash}`).catch(() => null);
  return answer?.ok ? answer.blob().catch(() => null) : null;
}

/** Takes the files of a Library game into this browser, so a game made from it is complete whatever happens to the Library. */
export async function keepFromLibrary(game: any): Promise<void> {
  await Promise.all(fileHashesOf(game).map(async hash => {
    if (await storedFile(hash)) return;
    const blob = await libraryFile(hash);
    // (no room in this browser: they are still fetched from the Library)
    if (blob) await keepFile(hash, blob).catch(() => {});
  }));
}

/** The game with its files' bytes, for downloading. Missing: the ones this browser hasn't got. */
export async function withFileData(game: any, beside: BesideTheGame = {}): Promise<{ game: any, missing: number }> {
  const hashes = fileHashesOf(game);
  if (!hashes.length) return {game: {...game, ...beside}, missing: 0};
  const fileData: Record<string, string> = {};
  for (const hash of hashes) {
    const blob = await storedFile(hash) ?? await libraryFile(hash);
    if (blob) fileData[hash] = await base64(blob);
  }
  return {game: {...game, ...beside, fileData}, missing: hashes.length - Object.keys(fileData).length};
}

/**
 * Takes the bytes out of a game that was read from a file and keeps them in this browser. Bytes that are not what their
 * hash says are left out, and so are files the game doesn't name.
 */
export async function takeFileData(game: any): Promise<{ game: any, problem: string | null, beside: BesideTheGame }> {
  if (!game || typeof game !== 'object') return {game, problem: null, beside: {}};
  const {fileData, madeWith, inLibrary, ...rest} = game;
  const beside = {madeWith: typeof madeWith === 'string' ? madeWith : undefined, inLibrary: readInLibrary(inLibrary)};
  const named = new Set(fileHashesOf(rest));
  let lost = 0;
  let full = false;
  for (const [hash, text] of Object.entries(fileData && typeof fileData === 'object' ? fileData : {})) {
    if (!isHash(hash) || !named.has(hash) || typeof text !== 'string') continue;
    try {
      const bytes = Uint8Array.from(atob(text), c => c.charCodeAt(0));
      const type = fileTypeOf(bytes);
      if (!type || await hashOf(bytes) !== hash) {
        lost++;
        continue;
      }
      await keepFile(hash, new Blob([bytes], {type})).catch(() => full = true);
    } catch {
      lost++;
    }
  }
  return {
    game: rest,
    beside,
    problem: full ? "This browser has no room for the game's pictures and sounds, so it plays without them."
      : lost ? `${lost} of the game's own ${lost === 1 ? 'files is' : 'files are'} damaged in this file and ${lost === 1 ? 'was' : 'were'} left out.` : null,
  };
}

function readInLibrary(given: any): InLibrary | undefined {
  if (!given || typeof given !== 'object') return undefined;
  const text = (value: unknown) => typeof value === 'string' ? value : '';
  const texts = (value: unknown) => Array.isArray(value) ? value.filter(v => typeof v === 'string') : [];
  return {id: text(given.id), title: text(given.title), description: text(given.description), tags: texts(given.tags), pictures: texts(given.pictures)};
}

/** Pictures out of a game file (what is none is left out). */
export function picturesOf(kept: string[]): Blob[] {
  return kept.flatMap(text => {
    try {
      const bytes = Uint8Array.from(atob(text), c => c.charCodeAt(0));
      const type = fileTypeOf(bytes);
      return type?.startsWith('image/') ? [new Blob([bytes], {type})] : [];
    } catch {
      return [];
    }
  });
}

export const base64 = (blob: Blob): Promise<string> => new Promise((resolve, reject) => {
  const reader = new FileReader();
  reader.onload = () => resolve(String(reader.result).split(',')[1] ?? '');
  reader.onerror = () => reject(reader.error);
  reader.readAsDataURL(blob);
});
