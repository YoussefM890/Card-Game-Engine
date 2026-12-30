// The keys of a game (v0.62): which presses on the keyboard are a player's, and by what name. What a key does is the server's to say.

import {keyName} from '../../shared/functions/keys';

/** Boxes that take the key themselves: what is typed, and what the arrows go through. */
const TYPES = 'input:not([type=checkbox]):not([type=radio]):not([type=button]), textarea, select, [contenteditable]:not([contenteditable=false]), ' +
  '[role=combobox], [role=listbox], [role=slider], [role=menu], .cdk-overlay-container';
const PRESSED = 'button, a[href], [role=button], [role=tab], [role=menuitem], summary, input';

export interface KeyTable {
  /** Every key the game has for this player, also of actions that can't be used now. */
  keys(): readonly string[];
  /** Nothing is played now: no game, a question or a dialog is open. */
  shut(): boolean;
  press(key: string): void;
}

/** Listens for the game's keys. A key held down is one press; two quick presses are two. */
export class GameKeys {
  /** The keys that are down now, by where they stand. */
  private readonly down = new Set<string>();
  /** The player goes through the page with Tab: Space and Enter press what they stand on. */
  private walks = false;
  private readonly stop = new AbortController();

  constructor(private readonly table: KeyTable, page: Document = document, view: Window = window) {
    const options = {signal: this.stop.signal};
    page.addEventListener('keydown', event => this.pressed(event), options);
    page.addEventListener('keyup', event => this.released(event), options);
    page.addEventListener('pointerdown', () => this.walks = false, {...options, capture: true});
    page.addEventListener('change', event => this.chosen(event), options);
    view.addEventListener('blur', () => this.down.clear(), options); // (its keyup goes to another window)
  }

  destroy() {
    this.stop.abort();
  }

  private pressed(event: KeyboardEvent) {
    if (event.key === 'Tab') this.walks = true;
    if (event.defaultPrevented || event.ctrlKey || event.altKey || event.metaKey || event.isComposing) return;
    const key = keyName(event), at = event.target as Element | null;
    if (!key || !this.table.keys().includes(key) || at?.closest?.(TYPES) || this.table.shut()) return;
    if (this.walks && (key === 'Space' || key === 'Enter') && at?.closest?.(PRESSED)) return;
    event.preventDefault(); // it neither scrolls the page nor presses the button clicked last
    if (event.repeat || this.down.has(event.code)) return;
    this.down.add(event.code);
    this.table.press(key);
  }

  private released(event: KeyboardEvent) {
    if (this.down.delete(event.code)) event.preventDefault();
  }

  /** A list or a slider of the page that was set with the mouse gives the keys back to the game. */
  private chosen(event: Event) {
    const box = event.target as HTMLElement | null;
    if (!this.walks && this.table.keys().length && box?.matches?.('select, input[type=range]')) box.blur();
  }
}
