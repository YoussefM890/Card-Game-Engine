import {computed, inject, Injectable, signal, untracked, WritableSignal} from '@angular/core';
import {ConfigService} from '../services/config.service';
import {fileHashesOf, GameFile, GameFiles, normalizeFiles} from './file-rules';
import {keepFile, storedFile} from './file-store';

/** What the server says of the files of the game at the table ("ReceiveFiles"). */
interface RoomFiles {
  roomId: string;
  files: GameFiles;
  /** The hashes whose bytes the room has. */
  ready: string[];
  /** v0.62: the hashes of those the server's Library has: they are fetched there, nobody sends them to the room. */
  library: string[];
}

const listed = (value: unknown): string[] => Array.isArray(value) ? value : [];

/**
 * The game's own files where they are used (v0.57): the address of one, whoever has it. The maker's browser has the bytes
 * itself; a Library game's files are the app's; everyone else fetches them from the room once the host's browser has
 * sent them, which happens here too.
 */
@Injectable({providedIn: 'root'})
export class GameFilesService {
  private config = inject(ConfigService);

  /** The files of the game at the table. */
  private room = signal<RoomFiles | null>(null);
  readonly atTable = computed(() => this.room()?.files ?? null);

  /** The bytes this browser has, as addresses of its own (null: it hasn't got them; undefined: not looked yet). */
  private own = new Map<string, WritableSignal<string | null | undefined>>();
  /** Files of Library games opened here: known before the room says so. */
  private library = signal<ReadonlySet<string>>(new Set());
  private sending = false;
  /** The server spoke while a file was on its way: look at everything again. */
  private again = false;
  /** Whether the player here is the host of the room (only the host's browser sends). */
  private host = false;
  /** Told once when the host's files could not be sent (the server has no room for them). */
  private tell: ((problem: string) => void) | null = null;
  private secret = '';

  /**
   * Where a file can be shown or played from; null while nobody has it. Read in a template, a computed or an effect it
   * comes again by itself once the file is there.
   */
  url(file: GameFile | null | undefined): string | null {
    if (!file) return null;
    if (file.src) return file.src;
    if (!file.hash) return null;
    const own = this.ownUrl(file.hash);
    if (own) return own;
    const room = this.room();
    // (undefined: still looking in this browser, which costs nobody anything)
    if (own === null && (room?.library.includes(file.hash) || this.library().has(file.hash))) return `${this.config.baseUrl}/api/library/files/${file.hash}`;
    return own === null && room?.ready.includes(file.hash) ? `${this.config.baseUrl}/api/room-files/${room.roomId}/${file.hash}` : null;
  }

  /** These are files of a game in the Library: everybody can fetch them there. */
  inLibrary(hashes: string[]) {
    if (hashes.some(hash => !this.library().has(hash))) this.library.update(known => new Set([...known, ...hashes]));
  }

  /** Keeps a file the maker added (or brought along with a game). */
  async keep(hash: string, blob: Blob) {
    await keepFile(hash, blob);
    this.found(hash, blob);
  }

  /** Bytes came to this browser some other way (an import): look again for the ones that weren't here. */
  lookAgain() {
    for (const [hash, url] of this.own) if (url() === null) void storedFile(hash).then(blob => blob && this.found(hash, blob));
  }

  private found(hash: string, blob: Blob) {
    const url = this.own.get(hash) ?? signal<string | null | undefined>(undefined);
    this.own.set(hash, url);
    if (!untracked(url)) url.set(URL.createObjectURL(blob));
  }

  private ownUrl(hash: string): string | null | undefined {
    let url = this.own.get(hash);
    if (!url) {
      url = signal<string | null | undefined>(undefined);
      this.own.set(hash, url);
      void storedFile(hash).then(blob => blob ? this.found(hash, blob) : url!.set(null));
    }
    return url();
  }

  /** The server's word on the table's files: as the game arrives, and again after each file the host sent. */
  receive(room: any, host: boolean, secret: string, tell: (problem: string) => void) {
    const files = normalizeFiles(room?.files);
    this.room.set(files ? {roomId: String(room.roomId), files, ready: listed(room.ready), library: listed(room.library)} : null);
    [this.secret, this.tell, this.host, this.again] = [secret, tell, host, true];
    if (host) void this.send();
  }

  /** The host's browser sends what the room hasn't got, smallest first: sounds are there before a tune is. */
  private async send() {
    if (this.sending) return;
    this.sending = true;
    const tries = new Map<string, number>();
    try {
      for (let room = this.room(); room && this.host; room = this.room()) {
        // (also another room: what the last one refused may be right here)
        if (this.again) tries.clear();
        this.again = false;
        const next = Object.values(room.files).filter(f => f.hash && !room!.ready.includes(f.hash) && !room!.library.includes(f.hash) && (tries.get(f.hash) ?? 0) < 3)
          .sort((a, b) => (a.size ?? 0) - (b.size ?? 0))[0];
        if (!next) return;
        const blob = await storedFile(next.hash!);
        tries.set(next.hash!, blob ? (tries.get(next.hash!) ?? 0) + 1 : 3);
        if (!blob) continue;
        const answer = await fetch(`${this.config.baseUrl}/api/room-files/${room.roomId}/${next.hash}`, {
          method: 'PUT', body: blob, headers: {'X-Player': this.secret, 'Content-Type': 'application/octet-stream'},
        }).catch(() => null);
        if (answer?.status === 507) {
          this.tell?.("The server has no room for the game's own pictures and sounds right now, so the others play without them.");
          return;
        }
        if (!answer) await new Promise(resolve => setTimeout(resolve, 2000)); // the connection is gone for a moment
        else if (!answer.ok) tries.set(next.hash!, 3); // the server said no: asking again gives the same answer
        if (answer?.ok) {
          const now = this.room();
          if (now?.roomId === room.roomId && !now.ready.includes(next.hash!)) this.room.set({...now, ready: [...now.ready, next.hash!]});
        }
      }
    } finally {
      this.sending = false;
    }
  }

  /** Whether this browser has every file of a game's own (a game whose files were cleared plays without them). */
  async missing(game: any): Promise<number> {
    const found = await Promise.all(fileHashesOf(game).map(storedFile));
    return found.filter(blob => !blob).length;
  }
}
