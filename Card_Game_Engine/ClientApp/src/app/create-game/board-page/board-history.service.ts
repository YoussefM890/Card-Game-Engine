import {Injectable, inject} from '@angular/core';
import {FormGroup} from '@angular/forms';
import {GameVariantsService} from '../../shared/services/game-variants.service';
import {JsonToForm} from '../../shared/functions/global';
import {gameLoaded} from '../import-rules/game-json';
import {GridItem} from '../namespace/classes/grid-item';

/** What the Board page changes itself; a move changes the rest of the game too (every place that names a cell). */
const BOARD_KEYS = ['grid', 'width', 'height', 'startingPosition'];
/** Parts of a game that never name a cell: undoing a move leaves them as they are now. */
const APART_KEYS = ['name', 'description', 'howToPlay', 'appearance', 'pictures', 'files', 'board', 'safeChecks', 'modules', 'allowUndo', 'playersChooseSeats', 'baseName', 'variantsLabel', 'cardColumns'];

interface Snap {
  board: string;
  /** The rest of the game, for a step that changed it. */
  rest: string | null;
  places: Record<number, number> | null;
}

interface Step {
  label: string;
  /** Changes with the same key (typing a name, one stroke of a brush) are one step. */
  key: string | null;
  before: Snap;
  after: Snap;
}

/** Undo and redo on the Board page (v0.54). It lives as long as that board is in the builder, whatever page is open. */
@Injectable({providedIn: 'root'})
export class BoardHistoryService {
  private variants = inject(GameVariantsService);
  private done: Step[] = [];
  private undone: Step[] = [];

  constructor() {
    // Another game, or another way to play it (a move or a rename loads the same game: no sign)
    gameLoaded.subscribe(() => {
      this.done = [];
      this.undone = [];
    });
  }

  /** How the game is now, to give to `record` after a change. `whole`: the change reaches the rest of the game. */
  look(form: FormGroup, whole = false): Snap {
    return {board: boardText(form), rest: whole ? restText(form) : null, places: this.variants.placesNow()};
  }

  record(form: FormGroup, label: string, before: Snap, key: string | null = null) {
    const after = this.look(form, before.rest !== null);
    if (after.board === before.board && after.rest === before.rest) return;
    this.undone = [];
    const last = this.done[this.done.length - 1];
    if (key && last?.key === key) [last.after, last.label] = [after, label];
    else this.done.push({label, key, before, after});
    if (this.done.length > 60) this.done.shift();
  }

  /** What Undo would take back (null: nothing), and why it can't, if so. */
  next(form: FormGroup, back: boolean): { label: string, refused: string | null } | null {
    const step = (back ? this.done : this.undone).at(-1);
    if (!step) return null;
    const now = back ? step.after : step.before;
    // The board was changed somewhere else since (the AI, another board): these steps are not about it any more
    if (now.board !== boardText(form)) return null;
    const refused = now.rest !== null && now.rest !== restText(form)
      ? 'The rules were changed after that, so the arrows can\'t follow: move the cells by hand.' : null;
    return {label: step.label, refused};
  }

  /** Takes the last step back (or does it again). Returns its label, or null when there was nothing to do. */
  go(form: FormGroup, back: boolean): string | null {
    const next = this.next(form, back);
    if (!next || next.refused) return null;
    const step = (back ? this.done : this.undone).pop()!;
    (back ? this.undone : this.done).push(step);
    const to = back ? step.before : step.after;
    const board = JSON.parse(to.board);
    if (to.rest === null) {
      form.setControl('grid', JsonToForm(board.grid));
      for (const key of ['width', 'height', 'startingPosition']) form.get(key)!.setValue(board[key]);
    } else {
      const apart = Object.fromEntries(APART_KEYS.filter(k => k in form.value).map(k => [k, form.value[k]]));
      this.variants.restore(form, {...JSON.parse(to.rest), ...apart, ...board}, to.places);
    }
    return step.label;
  }
}

function boardText(form: FormGroup): string {
  const {grid, width, height, startingPosition} = form.value;
  const cells: Record<string, any> = {};
  for (const key of Object.keys(grid ?? {}).map(Number).sort((a, b) => a - b)) {
    const cell = grid[key] as GridItem;
    if (cell) cells[key] = Object.fromEntries(Object.entries({...cell, id: key})
      .filter(([, v]) => v !== null && v !== undefined && v !== false && v !== '').sort(([a], [b]) => a < b ? -1 : 1));
  }
  return JSON.stringify({grid: cells, width, height, startingPosition: startingPosition ?? 0});
}

function restText(form: FormGroup): string {
  return JSON.stringify(Object.fromEntries(Object.entries(form.value).filter(([k]) => !BOARD_KEYS.includes(k) && !APART_KEYS.includes(k))));
}
