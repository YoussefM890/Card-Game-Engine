import {playerRange} from "../functions/player-range";
import {Injectable, signal} from '@angular/core';
import {withFileData} from '../files/file-data';
import {clearUnusedFiles} from '../files/file-store';

/** Where a saved game came from. */
export type MyGameSource = 'built' | 'ai' | 'import' | 'library';

/** One game in My games (this browser only). */
export interface MyGameEntry {
  id: string;
  name: string;
  /** The game as Save & play sent it (the builder's form value). */
  game: any;
  savedAt: number;
  pinned: boolean;
  source: MyGameSource;
  players: number;
  /** The most players, when the game's variants seat more than the game itself. */
  playersMax?: number;
  teams: number;
  /** Screenshots of the table taken while playing (first deal, mid-game, end), newest set only. */
  pictures: Blob[];
}

/** How many unpinned games are kept; the oldest goes when another arrives. Pinned games are never removed. */
export const MY_GAMES_KEPT = 20;

const DB_NAME = 'cge';
const CURRENT_KEY = 'cge.myGames.current';
const CURRENT_SOURCE_KEY = 'cge.myGames.currentSource';
const STORE = 'myGames';

/**
 * My games: every game the player saves (Save & play), kept in this browser's IndexedDB (which holds far more
 * than localStorage's ~5 MB, and Blobs for the pictures). One entry per game: the builder remembers which entry
 * it is editing, so saving again updates it; a new AI game, an import or a library copy starts a new entry.
 */
@Injectable({providedIn: 'root'})
export class MyGamesService {
  /** All entries, pinned first, then newest first. */
  readonly games = signal<MyGameEntry[]>([]);

  /** The entry the builder is editing (null: the next Save & play creates one). Kept across a reload of the tab. */
  /** How often the builder was given another game: what was begun in the last one (an Undo) must not reach into this one. */
  opened = 0;
  private currentId: string | null = sessionStorage.getItem(CURRENT_KEY);
  private currentSource: MyGameSource = (sessionStorage.getItem(CURRENT_SOURCE_KEY) as MyGameSource) ?? 'built';
  private db?: Promise<IDBDatabase>;

  constructor() {
    this.refresh();
  }

  /** The builder now holds a game that isn't in My games yet (new, from the AI, an import or the library). */
  startNew(source: MyGameSource) {
    this.opened++;
    this.setCurrent(null);
    this.currentSource = source;
    sessionStorage.setItem(CURRENT_SOURCE_KEY, source);
  }

  /** The builder now edits this saved game (Edit or Play from My games). */
  continueEntry(id: string) {
    this.opened++;
    this.setCurrent(id);
  }

  private setCurrent(id: string | null) {
    this.currentId = id;
    if (id) sessionStorage.setItem(CURRENT_KEY, id); else sessionStorage.removeItem(CURRENT_KEY);
  }

  get currentEntryId(): string | null {
    return this.currentId;
  }

  /** Save & play: updates the game the builder is editing, or adds it as a new entry. Returns its id. */
  async saveFromBuilder(game: any): Promise<string> {
    const existing = this.currentId ? await this.get(this.currentId) : undefined;
    const entry: MyGameEntry = {
      id: existing?.id ?? newId(),
      name: (game?.name ?? '').trim() || 'Untitled game',
      game: structuredClone(game),
      savedAt: Date.now(),
      pinned: existing?.pinned ?? false,
      source: existing?.source ?? this.currentSource,
      players: playerRange(game).min,
      playersMax: playerRange(game).max > playerRange(game).min ? playerRange(game).max : undefined,
      teams: game?.teams?.length ?? 0,
      pictures: existing?.pictures ?? [],
    };
    await this.put(entry);
    this.setCurrent(entry.id);
    await this.trim();
    await this.refresh();
    return entry.id;
  }

  async setPinned(id: string, pinned: boolean) {
    await this.update(id, e => e.pinned = pinned);
    await this.trim();
  }

  async rename(id: string, name: string) {
    const clean = name.trim();
    if (!clean) return;
    await this.update(id, e => {
      e.name = clean;
      e.game = {...e.game, name: clean};
    });
  }

  /** Replaces the game's pictures (a new play replaces the last play's set). */
  async setPictures(id: string, pictures: Blob[]) {
    await this.update(id, e => e.pictures = pictures);
  }

  async remove(id: string) {
    const db = await this.open();
    await done(db.transaction(STORE, 'readwrite').objectStore(STORE).delete(id));
    if (this.currentId === id) this.setCurrent(null);
    await this.refresh();
  }

  async get(id: string): Promise<MyGameEntry | undefined> {
    const db = await this.open();
    return done(db.transaction(STORE).objectStore(STORE).get(id));
  }

  /**
   * The game as a JSON file, for keeping it outside the browser (Import reads it back), its own pictures, sounds and
   * music included. Returns how many of those this browser hasn't got.
   */
  download(entry: MyGameEntry): Promise<number> {
    return downloadGame(entry.game, entry.name);
  }

  private async update(id: string, change: (entry: MyGameEntry) => void) {
    const entry = await this.get(id);
    if (!entry) return;
    change(entry);
    await this.put(entry);
    await this.refresh();
  }

  private async put(entry: MyGameEntry) {
    const db = await this.open();
    await done(db.transaction(STORE, 'readwrite').objectStore(STORE).put(entry));
  }

  /** Keeps the newest MY_GAMES_KEPT unpinned games. */
  private async trim() {
    const all = await this.all();
    const unpinned = all.filter(e => !e.pinned).sort((a, b) => b.savedAt - a.savedAt);
    for (const old of unpinned.slice(MY_GAMES_KEPT)) await this.remove(old.id);
    void clearUnusedFiles((await this.all()).map(entry => entry.game));
  }

  private async all(): Promise<MyGameEntry[]> {
    try {
      const db = await this.open();
      return await done<MyGameEntry[]>(db.transaction(STORE).objectStore(STORE).getAll());
    } catch {
      return []; // storage unavailable (private mode in some browsers): My games just stays empty
    }
  }

  async refresh() {
    const all = await this.all();
    all.sort((a, b) => Number(b.pinned) - Number(a.pinned) || b.savedAt - a.savedAt);
    this.games.set(all);
  }

  private open(): Promise<IDBDatabase> {
    this.db ??= new Promise((resolve, reject) => {
      const request = indexedDB.open(DB_NAME, 1);
      request.onupgradeneeded = () => request.result.createObjectStore(STORE, {keyPath: 'id'});
      request.onsuccess = () => resolve(request.result);
      request.onerror = () => {
        this.db = undefined;
        reject(request.error);
      };
    });
    return this.db;
  }
}

/** Writes a game to a file with the bytes of its own files in it (v0.57). Returns how many of them are missing here. */
export async function downloadGame(game: any, name: string): Promise<number> {
  const {game: full, missing} = await withFileData(game);
  const url = URL.createObjectURL(new Blob([JSON.stringify(full, null, 2)], {type: 'application/json'}));
  const link = document.createElement('a');
  link.href = url;
  link.download = `${name.replace(/[^\w\- ]+/g, '').trim() || 'game'}.json`;
  link.click();
  URL.revokeObjectURL(url);
  return missing;
}

function newId(): string {
  return Array.from(crypto.getRandomValues(new Uint8Array(8)), b => b.toString(16).padStart(2, '0')).join('');
}

/** An IndexedDB request as a promise. */
function done<T>(request: IDBRequest<T>): Promise<T> {
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}
