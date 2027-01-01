import {Finding, ME, State} from '../chapter';
import {USABLE_SAYS} from '../sam-says';
import {buttonOf, buttons, HIS, ME_AND_SAM, MINE, PLACE_OF} from './high-card';
import {Case, valueOf, wordsIn, wrongIn} from './formula';
import {Words} from './wishes';

/** v0.63: Sam looks over the Usable of a button: it should work only while its player has no card on the table. */

/** Every way the two places can be. */
const TABLES: readonly Case[] = [0, 1, 2].flatMap(mine => [0, 1, 2].map(his => ({cards: {[MINE]: mine, [HIS]: his, 0: 50 - mine - his}})));
const isFree = (cell: number) => (it: Case) => it.cards![cell] === 0;

/** The button works only while nothing lies on its player's place, however it is written. */
export const isUsableRight = (game: any, player: number) => !mistake(game, player);

/** What is wrong with it: null when it is right. */
function mistake(game: any, player: number): Words & { key: string } | null {
  const text = String(buttonOf(game, player)?.availableWhen ?? ''), says = USABLE_SAYS[player], cell = placeOfPlayer(player);
  const wrong = wrongIn(text, TABLES, isFree(cell));
  if (!wrong) return null;
  const key = 'why' in wrong ? wrong.why.why === 'word' ? 'word' : wrong.why.why
    : !wrongIn(text, TABLES, isFree(cell === MINE ? HIS : MINE)) ? 'other'
      : !wrongIn(text, TABLES, it => !isFree(cell)(it)) || !wrongIn(text, TABLES, it => it.cards![cell] === 1) ? 'backwards' : 'wrong';
  const words = says[key], fill = (it: string) => it.replace('{word}', () => 'why' in wrong ? wrong.why.word : '');
  return {key, say: fill(words.say), hint: words.hint, more: says['more'].hint};
}

/** The button works now for this player, as the cards lie on the table. (What Sam can't read he takes for a yes: he tries it.) */
export function isAwake(now: State, id: number, player = ME): boolean {
  const text = String(buttons(now.game).find(b => Number(b.id) === id)?.availableWhen ?? '');
  try {
    return !text.trim() || valueOf(text, wordsIn({place: PLACE_OF[player], cards: Object.fromEntries(Object.keys(now.game.grid ?? {}).map(cell => [cell, now.table.cards(+cell)]))})) !== false;
  } catch {
    return true;
  }
}

const placeOfPlayer = (player: number) => player === ME_AND_SAM[0] ? MINE : HIS;

/** The box of this player's button. */
export const usableOf = (player: number) => (now: State) => ['buttons.usable:' + buttons(now.draft).indexOf(buttonOf(now.draft, player))];

/** What isn't right yet with the button of this player. */
export function checkUsable(now: State, player: number): Finding[] {
  const {key, ...words} = mistake(now.draft, player) ?? {key: ''};
  return key ? [{key: `${player}:${key}`, line: 0, ...(words as Words), light: [{at: usableOf(player)(now)}]}] : [];
}
