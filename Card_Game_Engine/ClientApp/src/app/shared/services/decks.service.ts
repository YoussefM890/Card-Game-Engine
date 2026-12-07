import {Injectable, signal} from '@angular/core';
import {Deck, deckFileName, normalizeDeck} from "../../create-game/namespace/classes/decks";

/** A deck shipped with the app (assets/decks/index.json lists them, one file each). */
export interface ReadyMadeDeck {
  id: string;
  deck: Deck;
}

/** One deck in My decks (this browser only). */
export interface MyDeckEntry {
  id: string;
  name: string;
  savedAt: number;
  deck: Deck;
}

const BASE = 'assets/decks/';
/** A database of its own, so adding it never asks the browser to upgrade the one My games is kept in. */
const DB_NAME = 'cge-decks';
const STORE = 'myDecks';

/**
 * The decks the Deck page offers: the ready-made ones (files of the app) and My decks, which the player saves
 * from a game's cards and keeps in this browser's IndexedDB (decks hold pictures: far more than localStorage
 * takes). Nothing is removed by itself: a deck is saved on purpose.
 */
@Injectable({providedIn: 'root'})
export class DecksService {
  readonly readyMade = signal<ReadyMadeDeck[]>([]);
  readonly loadError = signal<string | null>(null);
  /** My decks, newest first. */
  readonly mine = signal<MyDeckEntry[]>([]);

  private loaded?: Promise<void>;
  private db?: Promise<IDBDatabase>;

  constructor() {
    this.refresh();
  }

  /** Reads the ready-made decks (once). */
  load(): Promise<void> {
    this.loaded ??= fetch(BASE + 'index.json', {cache: 'no-cache'})
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: { id: string, file: string }[]) => Promise.all(list.map(async entry => {
        const response = await fetch(BASE + entry.file, {cache: 'no-cache'});
        if (!response.ok) throw new Error(`${entry.file}: ${response.status} ${response.statusText}`);
        return {id: entry.id, deck: normalizeDeck(await response.json(), entry.id)};
      })))
      .then(decks => {
        this.readyMade.set(decks);
        this.loadError.set(null);
      })
      .catch(e => {
        this.loaded = undefined;
        this.loadError.set(`The ready-made decks could not be read (${e?.message ?? e}).`);
      });
    return this.loaded;
  }

  /** Keeps a deck in My decks. One of the same name is replaced. Throws when the browser can't store it. */
  async save(deck: Deck): Promise<MyDeckEntry> {
    const existing = (await this.all()).find(e => e.name.trim().toLowerCase() === deck.name.trim().toLowerCase());
    const entry: MyDeckEntry = {id: existing?.id ?? newId(), name: deck.name, savedAt: Date.now(), deck};
    const db = await this.open();
    await done(db.transaction(STORE, 'readwrite').objectStore(STORE).put(entry));
    await this.refresh();
    return entry;
  }

  /** Whether My decks has a deck of this name (saving would replace it). */
  has(name: string): boolean {
    return this.mine().some(e => e.name.trim().toLowerCase() === name.trim().toLowerCase());
  }

  async rename(id: string, name: string) {
    const clean = name.trim();
    const entry = this.mine().find(e => e.id === id);
    if (!clean || !entry) return;
    const db = await this.open();
    await done(db.transaction(STORE, 'readwrite').objectStore(STORE)
      .put({...entry, name: clean, deck: {...entry.deck, name: clean}}));
    await this.refresh();
  }

  async remove(id: string) {
    const db = await this.open();
    await done(db.transaction(STORE, 'readwrite').objectStore(STORE).delete(id));
    await this.refresh();
  }

  /** The deck as a file, to keep it outside the browser or give it to someone (Upload reads it back). */
  download(deck: Deck) {
    const url = URL.createObjectURL(new Blob([JSON.stringify(deck)], {type: 'application/json'}));
    const link = document.createElement('a');
    link.href = url;
    link.download = deckFileName(deck);
    link.click();
    URL.revokeObjectURL(url);
  }

  /** Reads a deck file, or a game file (its cards are the deck). Throws an Error that says what is wrong with it. */
  async read(file: File): Promise<Deck> {
    let value: unknown;
    try {
      value = JSON.parse(await file.text());
    } catch {
      throw new Error("isn't a readable deck file");
    }
    return normalizeDeck(value, file.name.replace(/(\.deck)?\.json$/i, '') || 'Deck');
  }

  private async all(): Promise<MyDeckEntry[]> {
    try {
      const db = await this.open();
      return await done<MyDeckEntry[]>(db.transaction(STORE).objectStore(STORE).getAll());
    } catch {
      return []; // storage unavailable (private mode in some browsers): My decks just stays empty
    }
  }

  private async refresh() {
    const all = await this.all();
    all.sort((a, b) => b.savedAt - a.savedAt);
    this.mine.set(all);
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
