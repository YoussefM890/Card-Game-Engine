import {inject, Injectable, signal} from '@angular/core';
import {hashOf} from '../files/file-hash';
import {storedFile} from '../files/file-store';
import {ReturnGame, ReturnPlan} from '../functions/return-words';
import {saveFile} from '../functions/save-file';
import {LibraryService} from './library.service';
import {OwnerError, OwnerService} from './owner.service';

/** One saved state of a Library game. */
export interface LibraryVersion {
  number: number;
  at: string;
  /** The app's own files brought it, or the owner saved it. */
  source: 'App' | 'Owner';
  app: string;
  note: string | null;
  title: string;
  description: string;
  tags: string[];
  players: number;
  playersMax: number | null;
  teams: number;
  pictures: string[];
}

/** A Library game as its owner sees it: with all its versions, the newest first. */
export interface OwnedGame {
  id: string;
  everyone: boolean;
  added: string;
  /** A version the app brought while the owner has one of their own: which one it shall be is still open. */
  offered: number | null;
  current: number;
  versions: LibraryVersion[];
}

export interface LibraryDraft {
  /** The game it updates, and the version that was the current one on the page; without them it is a new game. */
  id?: string;
  basedOn?: number;
  title: string;
  description: string;
  tags: string[];
  note: string;
  everyone: boolean;
  game: any;
  madeWith?: string;
  /** New pictures; null: those of the version it is based on stay. */
  pictures: Blob[] | null;
}

/** When the owner downloaded everything last, how many games were changed since, and whether it is time to do it again. */
export interface Downloads {
  last: string | null;
  changed: number;
  remind: boolean;
}

export const currentOf = (game: OwnedGame): LibraryVersion => game.versions.find(v => v.number === game.current)!;

/** v0.62: what the owner does with the Library. Each change is there for everyone at once. */
@Injectable({providedIn: 'root'})
export class OwnerLibraryService {
  private owner = inject(OwnerService);
  private library = inject(LibraryService);

  readonly games = signal<OwnedGame[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  /** Why the Library can't be changed on this server; null: it can. */
  readonly closed = signal<string | null>(null);
  readonly notice = signal<string | null>(null);
  readonly lastCopy = signal<string | null>(null);
  readonly wrongTries = signal(0);
  readonly downloads = signal<Downloads>({last: null, changed: 0, remind: false});
  /** This version of the app ("0.62"). */
  readonly app = signal('');
  /** What is wrong with a game that doesn't work any more, by its id; null until the server has looked. */
  readonly problems = signal<Record<string, string> | null>(null);

  async load(): Promise<void> {
    try {
      const all = await this.owner.call('GET', 'library');
      this.games.set([...all.games as OwnedGame[]].sort((a, b) => currentOf(a).title.localeCompare(currentOf(b).title)));
      this.closed.set(all.closed);
      this.notice.set(all.notice);
      this.lastCopy.set(all.lastCopy);
      this.wrongTries.set(all.wrongTries);
      this.downloads.set(all.downloads);
      this.app.set(all.app);
      this.loadError.set(null);
      // (the server looks at every game once: that takes a moment and holds nothing up)
      this.owner.call('GET', 'library/problems').then(found => this.problems.set(found), () => {});
    } catch (problem: any) {
      this.loadError.set(problem?.message ?? String(problem));
    } finally {
      this.loading.set(false);
    }
  }

  /** After a change: this list and the one on the first page. */
  private async changed() {
    await Promise.all([this.load(), this.library.reload()]);
  }

  /** The game of any version, as it was saved. */
  gameJson(id: string, number: number): Promise<any> {
    return this.owner.call('GET', `library/games/${id}/${number}`);
  }

  /** Puts a game in, or a new version of one. The files the server hasn't got are sent when it asks for them. */
  async save(draft: LibraryDraft): Promise<OwnedGame> {
    const here = new Map<string, Blob>();
    for (const picture of draft.pictures ?? []) here.set(await hashOf(new Uint8Array(await picture.arrayBuffer())), picture);
    const before = this.games().find(g => g.id === draft.id)?.versions.find(v => v.number === draft.basedOn);
    const body = {...draft, pictures: draft.pictures ? [...here.keys()] : before?.pictures ?? []};
    for (let round = 0; ; round++) {
      try {
        const saved = await this.owner.call<OwnedGame>('POST', 'library/games', body);
        await this.changed();
        return saved;
      } catch (problem) {
        const missing: string[] | undefined = problem instanceof OwnerError && problem.status === 409 ? problem.body?.missing : undefined;
        if (!missing || round > 1) throw problem;
        for (const hash of missing) {
          const blob = here.get(hash) ?? await storedFile(hash);
          if (!blob) throw new Error(`This browser hasn't got ${fileName(draft.game, hash)}. Add it again on the page Look & sound.`);
          await this.owner.call('PUT', `library/files/${hash}`, blob);
        }
      }
    }
  }

  async show(game: OwnedGame, everyone: boolean) {
    await this.owner.call('POST', `library/games/${game.id}/show`, {everyone});
    await this.changed();
  }

  async use(game: OwnedGame, number: number) {
    await this.owner.call('POST', `library/games/${game.id}/use`, {number, basedOn: game.current});
    await this.changed();
  }

  async keepMine(game: OwnedGame) {
    await this.owner.call('POST', `library/games/${game.id}/keep-mine`);
    await this.changed();
  }

  async remove(game: OwnedGame) {
    await this.owner.call('DELETE', `library/games/${game.id}`);
    await this.changed();
  }

  /** One file with every game, all its versions, pictures and sounds. */
  async downloadEverything() {
    const mark = this.owner.me()?.mark?.toLowerCase().replace(/[^a-z0-9]+/g, '-');
    saveFile(await this.owner.file('library/everything'), `${mark ? mark + '-' : ''}library-${new Date().toLocaleDateString('sv')}.zip`);
    // (the server knows it is gone out a moment after the last byte)
    setTimeout(() => void this.load(), 1500);
  }

  /** Sends such a file and learns what putting it back would do. Nothing is changed yet. */
  lookAtEverything(file: Blob): Promise<ReturnPlan> {
    return this.owner.call('POST', 'library/everything', file);
  }

  async putEverythingBack(key: string, games: ReturnGame[]) {
    await this.owner.call('POST', 'library/everything/put-back', {key, games: Object.fromEntries(games.map(g => [g.id, g.basedOn]))});
    await this.changed();
  }

  async noticeRead() {
    await this.owner.call('POST', 'library/notice-read');
    this.notice.set(null);
  }
}

/** What a file is called in the game ("the file "Thunder""). */
function fileName(game: any, hash: string): string {
  const lists = [game?.files, ...(game?.variants ?? []).map((v: any) => v?.changes?.files)];
  const file: any = lists.flatMap(list => Object.values(list ?? {})).find((f: any) => f?.hash === hash);
  return file?.name ? `the file "${file.name}"` : 'one of the pictures';
}
