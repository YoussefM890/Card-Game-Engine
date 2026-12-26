import {inject, Injectable, signal} from '@angular/core';
import {MatSnackBar} from '@angular/material/snack-bar';
import {SignalRService} from '../services/signalr.service';
import {findSound, isAppSound, NO_SOUND} from '../services/sound.service';
import {isAppTable} from '../services/theme.service';
import {MyGamesService} from '../services/my-games.service';
import {fileId, fileSizeText, filesSize, freeFileId, GameFile, GameFileKind, GameFiles, hasFile, MAX_FILES, MAX_TOTAL} from './file-rules';
import {GameFilesService} from './game-files.service';
import {namesPicked, PICKED_SETTINGS} from '../functions/picked-value';
import {FILE_ACCEPT, prepareFile} from './prepare-file';

/** The files of the game being built (v0.57): the one place that adds, changes and removes them. */
@Injectable({providedIn: 'root'})
export class MakerFilesService {
  private signalr = inject(SignalRService);
  private kept = inject(GameFilesService);
  private myGames = inject(MyGamesService);
  private snackbar = inject(MatSnackBar);
  /** While a file is being read and made to fit. */
  readonly busy = signal(false);

  get files(): GameFiles {
    return this.signalr.createGameForm?.get('files')?.value ?? {};
  }

  of(kind: GameFileKind): (GameFile & { id: string })[] {
    return Object.entries(this.files).filter(([, file]) => file.kind === kind).map(([id, file]) => ({...file, id}));
  }

  url(file: GameFile | null | undefined): string | null {
    return this.kept.url(file);
  }

  /**
   * Asks for a file and makes it the game's; resolves to its id, or null when none was picked or it can't be used (the
   * maker is told why). With an id: the file of that place, which keeps its name (a tune is called as its file).
   */
  async add(kind: GameFileKind, id?: string, name?: string): Promise<string | null> {
    const given = await pickFile(FILE_ACCEPT[kind]);
    if (!given) return null;
    this.busy.set(true);
    try {
      const {file, blob} = await prepareFile(given, kind);
      const {files} = this;
      const there = id ? files[id] : undefined;
      if (!there && Object.keys(files).length >= MAX_FILES) throw new Error(`A game holds ${MAX_FILES} files of its own at most. Remove one first.`);
      const others = id ? Object.fromEntries(Object.entries(files).filter(([key]) => key !== id)) : files;
      const place = id ?? freeFileId(files, name ?? file.name!, one => one === NO_SOUND || isAppSound(one) || isAppTable(one));
      const after: GameFiles = {...files, [place]: {...file, name: (kind !== 'music' && there?.name) || (name ?? file.name), ...(there?.volume != null && {volume: there.volume})}};
      if (filesSize(after) > MAX_TOTAL) {
        throw new Error(`The game's files together may have ${fileSizeText(MAX_TOTAL)}; the others have ${fileSizeText(filesSize(others))} and this one ${fileSizeText(file.size!)}.`);
      }
      try {
        await this.kept.keep(file.hash!, blob);
      } catch {
        throw new Error('This browser has no room to keep the file (or it is a private window).');
      }
      this.set(after);
      return place;
    } catch (problem) {
      this.snackbar.open(problem instanceof Error ? problem.message : 'This file could not be added.', 'Close', {duration: 10000});
      return null;
    } finally {
      this.busy.set(false);
    }
  }

  change(id: string, change: Partial<GameFile>) {
    const file = this.files[id];
    if (file) this.set({...this.files, [id]: {...file, ...change}});
  }

  /** `putBack`: what else Undo has to put back (the look that showed or played it). */
  remove(id: string, putBack?: () => void) {
    const game = this.myGames.opened;
    const {[id]: gone, ...rest} = this.files;
    if (!gone) return;
    this.set(rest);
    this.snackbar.open(`"${gone.name ?? id}" removed.`, 'Undo', {duration: 6000}).onAction().subscribe(() => {
      if (this.myGames.opened !== game) return; // another game is open by now
      this.set({...this.files, [id]: gone});
      putBack?.();
    });
  }

  private set(files: GameFiles) {
    const control = this.signalr.createGameForm.get('files')!;
    control.setValue(Object.keys(files).length ? files : null);
    control.markAsDirty();
  }

  /** A sound nothing plays yet: neither one of the game's nor one of the app's. */
  private unknown(name: string): boolean {
    return name !== NO_SOUND && !isAppSound(name) && !findSound(this.files, name) && !!fileId(name);
  }

  /** The sounds the game's steps name (both sides of an if( ) too), with how many steps name each. */
  namedSounds(): Map<string, number> {
    const names = new Map<string, number>();
    const look = (part: any) => {
      if (!part || typeof part !== 'object') return;
      if (Array.isArray(part)) return part.forEach(look);
      if (Array.isArray(part.actions)) {
        for (const action of part.actions) {
          for (const parameter of action?.parameters ?? []) {
            if (parameter?.id !== PICKED_SETTINGS.sound) continue;
            for (const name of new Set(namesPicked(parameter.value))) names.set(name, (names.get(name) ?? 0) + 1);
          }
        }
      }
      Object.values(part).forEach(look);
    };
    const form = this.signalr.createGameForm?.getRawValue() ?? {};
    look([form.rules, form.functions, form.manualTriggers]);
    // v0.59: and the game's own effects
    for (const effect of Object.values<any>(form.effects ?? {}))
      for (const name of new Set(namesPicked(effect.sound))) names.set(name, (names.get(name) ?? 0) + 1);
    // v0.60: what a timer's last seconds sound like
    for (const timer of form.timers ?? []) if (timer?.lastSound) names.set(timer.lastSound, (names.get(timer.lastSound) ?? 0) + 1);
    return names;
  }

  /** Sounds a step or the look names that nothing plays yet: written by the AI, or their file was removed. */
  missingSounds(named = this.namedSounds()): string[] {
    const waiting = this.of('sound').filter(file => !hasFile(file)).map(file => file.id);
    const events: string[] = Object.values(this.signalr.createGameForm?.get('appearance')?.value?.sounds ?? {});
    return [...new Set([...waiting, ...[...named.keys(), ...events].filter(name => this.unknown(name))])];
  }
}

/** The browser's own "choose a file"; null when it was closed without one. */
function pickFile(accept: string): Promise<File | null> {
  return new Promise(resolve => {
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = accept;
    input.onchange = () => resolve(input.files?.[0] ?? null);
    input.addEventListener('cancel', () => resolve(null));
    input.click();
  });
}
