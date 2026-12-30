// The keys of a keyboard (v0.62) by the names a game has for them: the backend's KeyNames.

/** What the browser calls a key that a game calls something else. */
const NAMES: Record<string, string> = {
  ' ': 'Space', Spacebar: 'Space', Enter: 'Enter', ArrowUp: 'Up', ArrowDown: 'Down', ArrowLeft: 'Left', ArrowRight: 'Right',
};

const ARROWS: Record<string, string> = {Up: '↑', Down: '↓', Left: '←', Right: '→'};

/** Why a key can't be a game's: the play screen has it. */
const TAKEN: Record<string, string> = {F: 'F makes the table full screen', Esc: 'Esc stops picking and leaves full screen'};

/** Every key a game can have. */
export const GAME_KEYS: readonly string[] = ['Space', 'Enter', 'Up', 'Down', 'Left', 'Right', ...'ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890'].filter(key => !TAKEN[key]);

/**
 * The name of a key: the letter printed on it. On a keyboard that writes another alphabet, or digits only with Shift, it is the one
 * that stands there on others. Null: not a key a game can have.
 */
export function keyName(event: { key: string, code: string }): string | null {
  if (NAMES[event.key]) return NAMES[event.key];
  if (/^[a-z0-9]$/i.test(event.key)) return event.key.toUpperCase();
  const [, letter, digit] = /^(?:Key([A-Z])|(?:Digit|Numpad)([0-9]))$/.exec(event.code) ?? [];
  return letter ?? digit ?? null;
}

/** A key as a file has it ("space", " ", "ArrowUp", "k"), by its name in a game; one that is none stays as written. */
export function writtenKey(text: unknown): string {
  const key = text === ' ' ? ' ' : String(text ?? '').trim();
  const same = (other: string) => other.toLowerCase() === key.toLowerCase();
  return keyName({key, code: ''}) ?? Object.entries(NAMES).find(([browser, name]) => same(browser) || same(name) || ARROWS[name] === key)?.[1] ?? key;
}

/** What stands on the key: an arrow, "Space", "K". */
export function keyCap(name: string): string {
  return ARROWS[name] ?? name;
}

/** Why this key can't be a game's (null: it can). */
export function keyRefusal(event: { key: string, code: string }): string | null {
  const name = event.key === 'Escape' ? 'Esc' : keyName(event);
  if (!name) return 'A game can have Space, Enter, the arrows, a letter or a digit.';
  return TAKEN[name] ? `${TAKEN[name]}: choose another key.` : null;
}
