/**
 * v0.63: the rule that shuffles the deck, as the Deck page adds it where the checker found that nothing does (its fix "shuffle").
 * Pure: tests/not-shuffled.test.mjs.
 */
const GAME_START = 0, SHUFFLE_DECK = 3, AT_POSITIONS = 5;

/** "When the game starts, shuffle the deck", at the cell the deck starts in. */
export function shuffleRule(deckCell: number) {
  return {
    description: 'Shuffle the deck',
    triggers: [{id: GAME_START, parameters: []}],
    actions: [{id: SHUFFLE_DECK, parameters: [{id: AT_POSITIONS, value: String(deckCell)}]}],
  };
}

/**
 * Where it goes among the rules: in front of the first one that starts with the game, since that one may deal. Without one, at
 * the end: no rule gets another number for nothing (a finding marked as safe names its rule by number).
 */
export function placeOfShuffle(rules: { triggers?: { id: number | string }[] | null }[]): number {
  const first = rules.findIndex(rule => rule.triggers?.some(trigger => trigger.id !== '' && Number(trigger.id) === GAME_START));
  return first < 0 ? rules.length : first;
}
