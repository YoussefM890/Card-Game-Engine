import {fileHashesOf, fileTypeOf, isHash} from './file-rules';
import {hashOf} from './file-hash';
import {keepFile, storedFile} from './file-store';

/*
 * A game file on disk carries its own files with it: "fileData" holds their bytes by hash (base64). Only there: the
 * builder, My games and the table never hold it.
 */

/** The game with its files' bytes, for downloading. Missing: the ones this browser hasn't got. */
export async function withFileData(game: any): Promise<{ game: any, missing: number }> {
  const hashes = fileHashesOf(game);
  if (!hashes.length) return {game, missing: 0};
  const fileData: Record<string, string> = {};
  for (const hash of hashes) {
    const blob = await storedFile(hash);
    if (blob) fileData[hash] = await base64(blob);
  }
  return {game: {...game, fileData}, missing: hashes.length - Object.keys(fileData).length};
}

/**
 * Takes the bytes out of a game that was read from a file and keeps them in this browser. Bytes that are not what their
 * hash says are left out, and so are files the game doesn't name.
 */
export async function takeFileData(game: any): Promise<{ game: any, problem: string | null }> {
  if (!game || typeof game !== 'object' || !('fileData' in game)) return {game, problem: null};
  const {fileData, ...rest} = game;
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
    problem: full ? "This browser has no room for the game's pictures and sounds, so it plays without them."
      : lost ? `${lost} of the game's own ${lost === 1 ? 'files is' : 'files are'} damaged in this file and ${lost === 1 ? 'was' : 'were'} left out.` : null,
  };
}

export const base64 = (blob: Blob): Promise<string> => new Promise((resolve, reject) => {
  const reader = new FileReader();
  reader.onload = () => resolve(String(reader.result).split(',')[1] ?? '');
  reader.onerror = () => reject(reader.error);
  reader.readAsDataURL(blob);
});
