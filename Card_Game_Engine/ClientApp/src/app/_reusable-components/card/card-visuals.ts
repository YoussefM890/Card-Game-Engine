import {SuitEnum} from "../../create-game/namespace/enums/suit.enum";

/** The bits of a card its picture needs. */
export interface CardLook {
  value: number;
  suit: SuitEnum;
  name?: string;
}

const SUIT_FILE: Record<number, string> = {
  [SuitEnum.HEARTS]: 'hearts',
  [SuitEnum.DIAMONDS]: 'diamonds',
  [SuitEnum.CLUBS]: 'clubs',
  [SuitEnum.SPADES]: 'spades',
  [SuitEnum.OTHER]: 'hearts',
};

const SUIT_CLASS: Record<number, string> = {
  [SuitEnum.HEARTS]: 'hearts',
  [SuitEnum.DIAMONDS]: 'diamonds',
  [SuitEnum.CLUBS]: 'clubs',
  [SuitEnum.SPADES]: 'spades',
  [SuitEnum.OTHER]: 'other',
};

const SUIT_SYMBOL: Record<number, string> = {
  [SuitEnum.HEARTS]: '♥',
  [SuitEnum.DIAMONDS]: '♦',
  [SuitEnum.CLUBS]: '♣',
  [SuitEnum.SPADES]: '♠',
  [SuitEnum.OTHER]: '★',
};

const RANK_FILE: Record<number, string> = {
  1: 'ace', 11: 'jack', 12: 'queen', 13: 'king', 14: 'black_joker',
};

const RANK_SHORT: Record<number, string> = {
  1: 'A', 11: 'J', 12: 'Q', 13: 'K', 14: 'JK',
};

/** The classic face: one picture per card in assets/images/cards. */
export function cardImagePath(card: CardLook): string {
  const rank = RANK_FILE[card.value] ?? String(card.value);
  if (card.value === 14) return `assets/images/cards/${rank}.png`;
  return `assets/images/cards/${rank}_of_${SUIT_FILE[card.suit] ?? 'hearts'}.png`;
}

/** "Q", "10", "A" for drawn faces. */
export function rankShort(card: CardLook): string {
  return RANK_SHORT[card.value] ?? String(card.value);
}

export function suitSymbol(card: CardLook): string {
  return SUIT_SYMBOL[card.suit] ?? '★';
}

export function suitClass(card: CardLook): string {
  return 'suit-' + (SUIT_CLASS[card.suit] ?? 'other');
}

/**
 * The face of a card as an element, in the given face style, for places outside Angular templates (the flying
 * cards of the board's animations). Matches what the card component draws.
 */
export function buildFaceElement(card: CardLook, face: string): HTMLElement {
  if (face === 'classic') {
    const img = document.createElement('img');
    img.src = cardImagePath(card);
    img.alt = '';
    img.className = 'card-image';
    return img;
  }
  const el = document.createElement('span');
  el.className = `drawn-face ${face} ${suitClass(card)}`;
  const idx = document.createElement('span');
  idx.className = 'idx';
  idx.textContent = rankShort(card);
  if (face !== 'big-index') {
    idx.appendChild(document.createElement('br'));
    idx.appendChild(document.createTextNode(suitSymbol(card)));
  }
  const pip = document.createElement('span');
  pip.className = 'pip';
  pip.textContent = suitSymbol(card);
  el.append(idx, pip);
  return el;
}
