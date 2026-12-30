import {Injectable, inject, signal} from '@angular/core';
import {keepFromLibrary} from '../files/file-data';
import {fileHashesOf} from '../files/file-rules';
import {GameFilesService} from '../files/game-files.service';
import {ConfigService} from "./config.service";
import {OwnerService} from './owner.service';

/** A ready-made game as the server lists it (v0.62: out of its database, see Services/Library/LibraryStore.cs). */
export interface LibraryGame {
  id: string;
  title: string;
  description: string;
  players: number;
  /** The most players, when the game's variants seat more than the game itself ("2 to 4 players"). */
  playersMax?: number;
  teams: number;
  /** Kinds of game: trick-taking, shedding, capture, matching, banking, ... */
  tags: string[];
  /** The hashes of its pictures. */
  pictures: string[];
  added?: string;
  /** v0.61: the version of the app it was last changed in ("0.60"). */
  updated?: string;
  /** Which of its versions it is. */
  version: number;
  /** Only the owner sees it (and only they are ever sent it). */
  onlyMe?: boolean;
}

/**
 * The library of ready-made games. Players play them as they are or start their own game from one. The owner of the app
 * changes it while it runs (OwnerLibraryService), so the list is read again whenever the first page opens.
 */
@Injectable({providedIn: 'root'})
export class LibraryService {
  private config = inject(ConfigService);
  private owner = inject(OwnerService);
  private files = inject(GameFilesService);

  readonly games = signal<LibraryGame[]>([]);
  readonly loadError = signal<string | null>(null);
  /** True until the list has been read (or failed to be). */
  readonly loading = signal(true);
  /** v0.61: what is wrong with each game that doesn't work with this version of the app, by its id; null until the server has checked them. */
  readonly problems = signal<Record<string, string> | null>(null);
  private loaded?: Promise<void>;

  load(): Promise<void> {
    if (!this.loaded) this.loading.set(true);
    return this.loaded ??= this.read();
  }

  private async read() {
    try {
      const [all] = await Promise.all([this.list('library'), this.owner.load()]);
      const hidden = this.owner.signedIn() ? await this.list('owner/library/hidden').catch(() => []) : [];
      this.games.set([...all, ...hidden].sort((a, b) => a.title.localeCompare(b.title)));
      this.loadError.set(null);
      fetch(`${this.config.baseUrl}/api/${this.owner.signedIn() ? 'owner/library' : 'library'}/problems`)
        .then(r => r.ok ? r.json() : null)
        .then(problems => this.problems.set(problems))
        .catch(() => this.problems.set(null));
    } catch (e: any) {
      this.loaded = undefined;
      this.loadError.set(`The library could not be read (${e?.message ?? e}).`);
    } finally {
      this.loading.set(false);
    }
  }

  private async list(path: string): Promise<LibraryGame[]> {
    const answer = await fetch(`${this.config.baseUrl}/api/${path}`, {cache: 'no-cache'});
    if (!answer.ok) throw new Error(`${answer.status} ${answer.statusText}`.trim());
    return (await answer.json()).map((game: any) => ({...game, playersMax: game.playersMax ?? undefined, onlyMe: !!game.onlyMe}));
  }

  /** Reads the library again: it may have changed since. The games shown stay until the new list is there. */
  reload(): Promise<void> {
    return this.loaded = this.read();
  }

  pictureUrls(game: { pictures?: string[] }): string[] {
    return (game.pictures ?? []).map(hash => `${this.config.baseUrl}/api/library/files/${hash}`);
  }

  /** The game itself, with the Library's description when it has none of its own. `play`: it is played as it is, not changed. */
  async gameJson(game: LibraryGame, play: boolean): Promise<any> {
    const address = game.onlyMe ? `owner/library/games/${game.id}/${game.version}` : `library/games/${game.id}`;
    const response = await fetch(`${this.config.baseUrl}/api/${address}`);
    if (response.status === 404) {
      void this.reload();
      throw new Error("it isn't in the Library any more");
    }
    if (!response.ok) throw new Error(`${response.status} ${response.statusText}`.trim());
    const json = await response.json();
    // The Library's description goes with the game, so the AI still knows what it is after the game is renamed
    if (json && typeof json === 'object' && !json.description) json.description = game.description;
    await this.bringFiles(json, {all: !play, first: !!game.onlyMe});
    return json;
  }

  /**
   * The game's own pictures and sounds. Everyone fetches them from the Library when they are needed; who changes the game gets
   * them into this browser (`all`), so the copy is complete. Those of a game only the owner has are nowhere to be fetched for
   * others: they have to be here before it is played (`first`), and go to the room from here.
   */
  async bringFiles(game: any, {all, first}: { all: boolean, first: boolean }) {
    if (!first) this.files.inLibrary(fileHashesOf(game));
    if (!all && !first) return;
    const here = keepFromLibrary(game).then(() => this.files.lookAgain());
    if (first) await here;
  }
}
