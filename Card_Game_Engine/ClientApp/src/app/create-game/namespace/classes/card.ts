export class Card {
  /** The card's Rank and Suit: option ids of the game's card variables (1-14 and 1-5 are the standard ones). */
  value: number;
  suit: number;
  /** The card's own name ("Crimson 7"). Left out = made from its rank and suit. */
  name?: string;
  /**
   * The card's picture: "std:value:suit", "pic:id" or "none". Left out = the standard picture of its value and
   * suit when both are standard, else none (it shows its name).
   */
  face?: string;
  /** Card variable values typed by hand for this copy of the card: variable id → value. */
  values?: Record<number, string>;

  constructor(value: number, suit: number) {
    this.value = value;
    this.suit = suit;
  }
}

