import {Injectable, signal} from '@angular/core';
import {SimulationReport} from "../../../shared/services/simulate.service";

/** One run of Simulate, with what it was asked for. */
export interface SimulateRun {
  id: number;
  at: Date;
  report: SimulationReport;
  /** Who played: the level's name ("Medium"). */
  bots: string;
  maxMoves: number;
  /** The game's options as they were picked ("Rounds 2, Goal Level 8"). */
  options: string;
  /** The game's name and its way to play ("3 players"; the game itself: empty). */
  game: string;
  way: string;
  /** The game as it was played (see `playedPrint`), to tell when it was changed since. */
  print: string;
}

/** Runs kept: more would only fill the memory. */
const MOST = 30;

/** Parts of a game that no bot plays differently for: how it looks, its texts, its tests and its other ways to play. */
const NOT_PLAYED = new Set(['name', 'description', 'howToPlay', 'appearance', 'pictures', 'files', 'effects', 'cardShows', 'tests', 'variants',
  'variantsLabel', 'baseName', 'allowUndo', 'playersChooseSeats', 'safeChecks', 'botPress', 'board']);

/** What of a game the bots play, as one text: two games with the same text play the same. */
export function playedPrint(game: any): string {
  // (a field left at nothing and one that isn't there are the same; the order of fields means nothing)
  const plain = (value: any): any => {
    if (Array.isArray(value)) return value.map(plain);
    if (value == null || typeof value !== 'object') return value;
    return Object.fromEntries(Object.keys(value).sort().map(key => [key, plain(value[key])])
      .filter(([, v]) => v != null && v !== '' && v !== false && !(Array.isArray(v) && !v.length)));
  };
  return JSON.stringify(plain(Object.fromEntries(Object.entries(game ?? {}).filter(([key]) => !NOT_PLAYED.has(key)))));
}

/**
 * v0.58: the runs of Simulate on the Test page, newest first, so they can be compared (Easy and Medium, before and after a
 * change). Kept while the app is open in this tab; not part of the game.
 */
@Injectable({providedIn: 'root'})
export class SimulateRunsService {
  private next = 1;
  readonly runs = signal<SimulateRun[]>([]);
  /** The run whose report is open. */
  readonly openId = signal<number | null>(null);

  add(run: Omit<SimulateRun, 'id'>) {
    const id = this.next++;
    this.runs.update(runs => [{...run, id}, ...runs].slice(0, MOST));
    this.openId.set(id);
  }

  /** Takes a run away; when its report was open, the newest of the others opens. */
  remove(id: number) {
    this.runs.update(runs => runs.filter(r => r.id !== id));
    if (this.openId() === id) this.openId.set(this.runs()[0]?.id ?? null);
  }
}
