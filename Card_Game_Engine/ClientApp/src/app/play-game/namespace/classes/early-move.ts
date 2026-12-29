import {CardRef} from './picking';

/** v0.56, a card on its way: the cell and the place it leaves (0 = the top), and the cell it goes to. */
export interface CardWay {
  from: number;
  place: number;
  to: number;
  /** v0.61: the game shows it fast. */
  fast?: boolean;
}

/**
 * What the server found a tap would move first (Rehearsal): on a card (or a cell, index null) for an action, on a button
 * (only actionId), or on Confirm (nothing but nulls). `drops`: what the action asks for next: the card can be dragged onto it.
 */
export interface EarlyMove {
  cell: number | null;
  index: number | null;
  actionId: number | null;
  doubleClick: boolean;
  cards: CardWay[];
  drops: { cell: number, index: number | null, shown: boolean }[];
}

/** Worked out for one update of the game (Game.update): it says nothing about another. */
export interface EarlyMoves {
  update: number;
  moves: EarlyMove[];
}

/** Cards this player can't play now, and why, in the maker's words. */
export interface Refusal {
  text: string;
  cards: CardRef[];
}
