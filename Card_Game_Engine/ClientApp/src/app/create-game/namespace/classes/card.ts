export class Card {
  value: number;
  suit: number;
  /** Card variable values typed by hand for this copy of the card: variable id → value. */
  values?: Record<number, string>;

  constructor(value: number, suit: number) {
    this.value = value;
    this.suit = suit;
  }
}

