export class Card {
  /** The card's Rank and Suit: option ids of the game's card variables (1-14 and 1-5 are the standard ones). */
  value: number;
  suit: number;
  /** The card's own name ("Crimson 7"). Left out = made from its rank and suit. */
  name?: string;
  /**
   * The card's picture: "std:value:suit", "pic:id" or "none". Left out = the standard picture of its value and
   * suit when both are standard, else none (it shows its name, see showName).
   */
  face?: string;
  /** v0.57: what is behind what this card shows: "none" (nothing), "card" (the usual card) or a color. Left out = as the game says. */
  behind?: string;
  /** v0.57: whether its name is written on it when it shows neither a picture nor a rank and suit. Left out = as the game says. */
  showName?: boolean;
  /** Card variable values typed by hand for this copy of the card: variable id → value. */
  values?: Record<number, string>;

  constructor(value: number, suit: number) {
    this.value = value;
    this.suit = suit;
  }
}

