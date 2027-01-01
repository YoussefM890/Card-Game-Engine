/*
 * v0.61: how a game shows what its cards do (Look & sound, Animations & sounds). The server has the same lists
 * (Engine/Appearance/AnimationCatalog.cs; AnimationTests compares them) and works out what each step is shown as, so
 * a move, a turn, a shuffle or a sort arrives here with its animation (SHOWN) and the server has counted the same time.
 */
export interface AnimationLine {
  /** What the cards do, as the game file names it (appearance.animations). */
  id: string;
  name: string;
  /** What is heard with it (appearance.sounds). */
  sound: string;
  /** The ways to show it besides the app's own. */
  choices: string[];
}

export const ANIMATION_LINES: AnimationLine[] = [
  {id: 'card.move', name: 'A card moves', sound: 'card.place', choices: ['none', 'fast', 'glow', 'glide', 'slams_down', 'fades']},
  {id: 'card.deal', name: 'Cards are dealt', sound: 'card.deal', choices: ['none', 'fast', 'at_once']},
  {id: 'card.swap', name: 'Two cards swap', sound: 'card.swap', choices: ['none', 'fast']},
  {id: 'card.shuffle', name: 'Cards are shuffled', sound: 'card.shuffle', choices: ['none', 'fast']},
  {id: 'card.turn', name: 'Change Visibility: a card turns over', sound: 'card.turn', choices: ['none', 'fast']},
  {id: 'card.sort', name: 'Cards are put in order', sound: 'card.sort', choices: ['none', 'fast']},
  {id: 'card.value', name: 'A number on a card changes', sound: 'card.value', choices: ['none', 'fast', 'no_waiting']},
];

export const CHOICE_NAMES: Record<string, string> = {
  none: 'None', fast: 'Fast', glow: 'Glow', glide: 'Glide', slams_down: 'Slams down', fades: 'Fades out and in', at_once: 'All at once', no_waiting: 'Counts, no waiting',
};

/** How a step is shown (the setting Animation of a step has the first four; all at once is a deal's); 0 or left out: as usual. */
export const SHOWN = {usual: 1, fast: 2, glow: 3, none: 4, atOnce: 5, glide: 6} as const;

/** How much of its usual time it takes: a fast one half; nothing waits for a glow, a glide or for none (MoveTiming.Share). */
export const shareOf = (animation: number | null | undefined) => animation === SHOWN.fast ? .5 : animation === SHOWN.glow || animation === SHOWN.none || animation === SHOWN.glide ? 0 : 1;

/** Only what a game file may say: known lines with one of their choices (null: nothing). */
export function normalizeAnimations(value: unknown): Record<string, string> | null {
  const known = Object.entries(value && typeof value === 'object' ? value : {})
    .filter(([id, choice]) => ANIMATION_LINES.find(line => line.id === id)?.choices.includes(choice));
  return known.length ? Object.fromEntries(known) : null;
}

/**
 * Cards put in order, shown or heard as the maker chose. When that is all that happens, a cell slides its cards by itself and
 * nothing is played: only a step that is played can be faster, not shown, or heard.
 */
export function sortedAsChosen(step: {sorted: boolean; sorting?: number; sortSound?: string | null}, sounds?: Record<string, string> | null) {
  return step.sorted && !!(step.sorting || step.sortSound || sounds?.['card.sort']);
}
