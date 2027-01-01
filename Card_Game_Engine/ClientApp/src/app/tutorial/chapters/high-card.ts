import {ME, MIA, SAM, State} from '../chapter';

/** v0.63: the tutorial's game, High Card, as the chapters look at it. */

/** Its cells on the 3 x 3 board: the deck in the corner, the player's place at the bottom, Sam's at the top. */
export const DECK = 0, MINE = 7, HIS = 1;
/** Mia's place, in the variant for three; and the place of each player. */
export const HERS = 3, PLACE_OF: Readonly<Record<number, number>> = {[ME]: MINE, [SAM]: HIS, [MIA]: HERS};
/** Nobody ever lies here: from the end of chapter 2 on they are not used. */
export const EMPTY: readonly number[] = [2, 3, 4, 5, 6, 8];
export const ME_AND_SAM = [ME, SAM];

/** What Sam calls the two buttons (and their rules). */
export const PLAY = 'Play a card', SAM_PLAYS = 'Sam plays', SHUFFLES = 'Shuffle the deck';

export const list = (value: any): any[] => Array.isArray(value) ? value : [];

/** Who sees the cards of a cell. */
export function seenBy(game: any, cell: number): 'everyone' | 'nobody' | readonly number[] {
  const it = game.grid?.[cell];
  if (it?.visibility === 3) return 'nobody';
  return it?.visibility === 4 ? list(it.visibleTo) : 'everyone';
}

export const isUnused = (game: any, cell: number): boolean => !!game.grid?.[cell]?.unused;

export const onlySeenBy = (game: any, cell: number, player: number) => {
  const who = seenBy(game, cell);
  return Array.isArray(who) && who.length === 1 && who[0] === player;
};

export const buttons = (game: any): any[] => list(game.manualTriggers);

/** The button only this player has. */
export const buttonOf = (game: any, player: number): any => buttons(game).find(b => isFor(b, player));

export const isFor = (button: any, player: number) => {
  const who = list(button?.visibleTo);
  return who.length === 1 && Number(who[0]) === player;
};

/** The button this player presses: his own, or one he shares with others (without names it is everybody's). */
export const buttonFor = (game: any, player: number): any => buttonOf(game, player) ?? buttons(game).find(b => !list(b.visibleTo).length || list(b.visibleTo).map(Number).includes(player));

/** The place of the player's button at the table, by the name it got. */
export const playButton = (now: State) => 'table.button:' + (buttonFor(now.game, ME)?.name ?? PLAY);

// ---- The table, as the steps of every chapter look at it

export const started = (now: State) => now.table.started;
export const bothSit = (now: State) => now.table.sam?.seat === SAM || now.table.seat === SAM;
export const myCard = (now: State) => now.table.cards(MINE) > 0, hisCard = (now: State) => now.table.cards(HIS) > 0, herCard = (now: State) => now.table.cards(HERS) > 0;
/** Sam presses his button as long as he has no card. */
export const samPlays = (now: State) => hisCard(now) ? null : buttonOf(now.game, SAM)?.id ?? null;
export const lookAt = (...cells: number[]) => [{at: cells.map(cell => 'table.cell:' + cell), look: true}];

export const perspective = (game: any, player: number): number => list(game.players).find(p => p.id === player)?.perspective;
export const BOTTOM = 1, TOP = 2;
