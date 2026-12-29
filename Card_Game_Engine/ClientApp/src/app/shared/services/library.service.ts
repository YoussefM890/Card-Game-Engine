import {Injectable, inject, signal} from '@angular/core';
import {ConfigService} from "./config.service";

/** A ready-made game shipped with the app (assets/library/index.json). */
export interface LibraryGame {
  id: string;
  file: string;
  title: string;
  description: string;
  players: number;
  /** The most players, when the game's variants seat more than the game itself ("2 to 4 players"). */
  playersMax?: number;
  teams: number;
  /** Kinds of game: trick-taking, shedding, capture, matching, banking, ... */
  tags: string[];
  /** Picture paths inside assets/library. */
  pictures: string[];
  added?: string;
  /** v0.61: the version of the app it was last changed in ("0.60"). */
  updated?: string;
}

const BASE = 'assets/library/';

/**
 * The library of ready-made games. Players play them as they are or start their own game from one. The PO adds
 * games from the builder ("Add to Library", development server only), which writes into the app's source.
 */
@Injectable({providedIn: 'root'})
export class LibraryService {
  private config = inject(ConfigService);

  readonly games = signal<LibraryGame[]>([]);
  readonly loadError = signal<string | null>(null);
  /** True until the list has been read (or failed to be). */
  readonly loading = signal(true);
  /** Whether this server can add games to the library (the development server only). */
  readonly canAdd = signal(false);
  /** v0.61: what is wrong with each game that doesn't work with this version of the app, by its id; null until the server has checked them. */
  readonly problems = signal<Record<string, string> | null>(null);
  private loaded?: Promise<void>;

  load(): Promise<void> {
    if (!this.loaded) this.loading.set(true);
    this.loaded ??= fetch(BASE + 'index.json', {cache: 'no-cache'})
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: LibraryGame[]) => {
        this.games.set([...list].sort((a, b) => a.title.localeCompare(b.title)));
        this.loadError.set(null);
        this.loading.set(false);
      })
      .catch(e => {
        this.loaded = undefined;
        this.loadError.set(`The library could not be read (${e?.message ?? e}).`);
        this.loading.set(false);
      });
    fetch(`${this.config.baseUrl}/api/library/problems`)
      .then(r => r.ok ? r.json() : null)
      .then(problems => this.problems.set(problems))
      .catch(() => this.problems.set(null));
    fetch(`${this.config.baseUrl}/api/library/can-add`)
      .then(r => r.ok ? r.json() : {canAdd: false})
      .then(r => this.canAdd.set(!!r.canAdd))
      .catch(() => this.canAdd.set(false));
    return this.loaded;
  }

  /** Reads the library again (after adding a game). */
  reload(): Promise<void> {
    this.loaded = undefined;
    return this.load();
  }

  pictureUrls(game: LibraryGame): string[] {
    return (game.pictures ?? []).map(p => BASE + p);
  }

  /** The game's file, with the Library's description when the file has none of its own. */
  async gameJson(game: LibraryGame): Promise<any> {
    const response = await fetch(BASE + game.file);
    if (!response.ok) throw new Error(`${response.status} ${response.statusText}`);
    const json = await response.json();
    // The Library's description goes with the game, so the AI still knows what it is after the game is renamed
    if (json && typeof json === 'object' && !json.description) json.description = game.description;
    return json;
  }

  /** Every tag used in the library, for the filter. */
  allTags(): string[] {
    return [...new Set(this.games().flatMap(g => g.tags ?? []))].sort();
  }

  /** Adds (or replaces) a game in the library's source folder; the server refuses games with checker errors. */
  async add(request: {title: string, description: string, tags: string[], game: any, pictures: string[], fileData?: Record<string, string>}): Promise<{
    id: string,
    replaced: boolean
  }> {
    const response = await fetch(`${this.config.baseUrl}/api/library`, {
      method: 'POST',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify(request),
    });
    const body = await response.json().catch(() => ({}));
    if (!response.ok) throw new Error(body?.error ?? `${response.status} ${response.statusText}`);
    await this.reload();
    return body;
  }
}
