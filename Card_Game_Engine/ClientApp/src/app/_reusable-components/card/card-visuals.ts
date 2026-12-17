import {computed, signal} from "@angular/core";
import {SuitEnum} from "../../create-game/namespace/enums/suit.enum";

/** The bits of a card its picture needs. */
export interface CardLook {
  value: number;
  suit: number;
  name?: string;
  /**
   * The card's picture, which has nothing to do with its values: "std:value:suit" (a standard card's picture),
   * "pic:id" (one of the game's own pictures), "" or "none" (no picture: the card shows its name). Left out =
   * the standard picture of its value and suit when both are standard, else none.
   */
  face?: string | null;
}

/** How a game's own picture sits on a card that doesn't have the picture's shape. */
export type PictureFit = 'fit' | 'fill' | 'stretch';

/** The own pictures of the game being played or built: picture id → image address (a data: URL). */
export interface GamePictures {
  items: Record<string, string>;
  fit: PictureFit;
  /** The colour behind a picture that doesn't cover the card (Fit). */
  background: string | null;
  /** The picture id of the game's own card back, if it has one. */
  back: string | null;
}

export const NO_PICTURES: GamePictures = {items: {}, fit: 'fit', background: null, back: null};

/** The pictures of the game loaded in the room (the server sends them once) and of the game in the builder. */
export const roomPictures = signal<GamePictures>(NO_PICTURES);
export const builderPictures = signal<GamePictures>(NO_PICTURES);
/** Which of the two the cards on screen belong to: the builder's pages show its game, everything else the room's. */
export const picturesFrom = signal<'room' | 'builder'>('room');

/** The own pictures of the game whose cards are on screen; every card drawn anywhere reads it. */
export const gamePictures = computed<GamePictures>(() => picturesFrom() === 'builder' ? builderPictures() : roomPictures());

/** What a card shows face up: a standard card's picture, one of the game's own, or just its name. */
export type CardPicture =
  | { kind: 'standard', value: number, suit: number }
  | { kind: 'own', src: string }
  | { kind: 'name', name: string };

/**
 * "std:12:4" for a real standard card (Ace to King of one of the four suits, or a Joker), else "" (the server
 * makes the same default). An Ace of no suit has no standard picture: a game with Rank and Suit off keeps
 * value 1, suit 5 under every card, and those must not be drawn as an Ace.
 */
export function standardFace(value: number, suit: number): string {
  const card = value >= 1 && value <= 13 && suit >= 1 && suit <= 4;
  const joker = value === 14 && suit >= 1 && suit <= 5;
  return card || joker ? `std:${value}:${suit}` : '';
}

export function cardPicture(card: CardLook, pictures: GamePictures = gamePictures()): CardPicture {
  const face = card.face === undefined || card.face === null ? standardFace(card.value, card.suit) : card.face.trim();
  const standard = /^std:(\d+):(\d+)$/.exec(face);
  if (standard) return {kind: 'standard', value: +standard[1], suit: +standard[2]};
  if (face.startsWith('pic:')) {
    const src = pictures.items[face.slice(4)];
    if (src) return {kind: 'own', src};
  }
  return {kind: 'name', name: card.name || 'Card'};
}

/**
 * The font size (in hundredths of the card's width) at which a name fits a card without a picture: as large as
 * possible while the longest word fits a line and the lines fit the card.
 */
export function nameFontSize(name: string): number {
  const words = name.trim().split(/\s+/).filter(w => w);
  const longest = Math.max(1, ...words.map(w => w.length));
  for (let size = 30; size > 7; size -= 1) {
    const perLine = Math.floor(82 / (size * 0.63));
    if (longest > perLine) continue;
    let lines = 1, used = 0;
    for (const word of words) {
      if (used && used + 1 + word.length > perLine) {
        lines++;
        used = word.length;
      } else {
        used += (used ? 1 : 0) + word.length;
      }
    }
    if (lines * size * 1.12 <= 104) return size;
  }
  return 7;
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
export function cardImagePath(card: { value: number, suit: number }): string {
  const rank = RANK_FILE[card.value] ?? String(card.value);
  if (card.value === 14) return `assets/images/cards/${rank}.png`;
  return `assets/images/cards/${rank}_of_${SUIT_FILE[card.suit] ?? 'hearts'}.png`;
}

/** "Q", "10", "A" for drawn faces. */
export function rankShort(card: { value: number }): string {
  return RANK_SHORT[card.value] ?? String(card.value);
}

export function suitSymbol(card: { suit: number }): string {
  return SUIT_SYMBOL[card.suit] ?? '★';
}

export function suitClass(card: { suit: number }): string {
  return 'suit-' + (SUIT_CLASS[card.suit] ?? 'other');
}

/**
 * The face of a card as an element, in the given face style, for places outside Angular templates (the flying
 * cards of the board's animations). Matches what the card component draws.
 */
export function buildFaceElement(look: CardLook, face: string): HTMLElement {
  const picture = cardPicture(look);
  if (picture.kind === 'own') {
    const img = document.createElement('img');
    img.src = picture.src;
    img.alt = '';
    img.className = 'card-image own-picture';
    Object.assign(img.style, ownPictureStyle());
    return img;
  }
  if (picture.kind === 'name') {
    const el = document.createElement('span');
    el.className = 'drawn-face name-face';
    const name = document.createElement('span');
    name.className = 'name';
    name.textContent = picture.name;
    name.style.fontSize = `${nameFontSize(picture.name)}cqw`;
    el.appendChild(name);
    return el;
  }
  const card = picture;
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

/**
 * The game's own card back, or null without one. A player who picked a back for themselves (Look & feel) sees
 * that one at a table instead: "Game's choice" there is what shows the deck's own back. The builder's pages and
 * the Decks gallery always show the deck's own, since they show the game as it was made.
 */
export function ownBackOf(pictures: GamePictures, playerPickedBack: boolean): string | null {
  if (playerPickedBack && pictures === roomPictures()) return null;
  return pictures.back ? pictures.items[pictures.back] ?? null : null;
}

/** The game's own card back as an element (for a card drawn outside the card component), or null without one. */
export function buildOwnBackElement(playerPickedBack: boolean, pictures: GamePictures = gamePictures()): HTMLElement | null {
  const source = ownBackOf(pictures, playerPickedBack);
  if (!source) return null;
  const img = document.createElement('img');
  img.src = source;
  img.alt = '';
  Object.assign(img.style, {width: '100%', height: '100%', display: 'block', ...ownPictureStyle(pictures)});
  return img;
}

/** How an own picture is laid on the card: the game's Fit, Fill or Stretch and the colour behind it. */
export function ownPictureStyle(pictures: GamePictures = gamePictures()): Record<string, string> {
  return {
    objectFit: pictures.fit === 'fill' ? 'cover' : pictures.fit === 'stretch' ? 'fill' : 'contain',
    background: pictures.background ?? '#fdfaf2',
  };
}

/**
 * Small bitmap copies of vector pictures. A browser draws an SVG from its shapes again every time the page under
 * it is drawn again, so a page full of small cards (the Deck page: 165 of Mau's) scrolled at 20 frames a
 * second: 60 ms to draw them, against 4 ms as bitmaps. Places that show many small cards ask for a copy, made once
 * per picture. Until it is ready, and for a picture that is a bitmap already or can't be copied, the picture
 * itself is shown.
 */
const SMALL_SIDE = 140; // the copy's longest side in CSS pixels: a small card is about 100 high
const SMALL_COPIES_KEPT = 400;
/** Picture address → its copy's address; null while it is being made or when it can't be made. */
const smallCopies = new Map<string, string | null>();
const smallCopiesMade = signal(0);

export function smallPicture(src: string): string {
  smallCopiesMade(); // read here, so a card on screen is drawn again when its copy arrives
  if (!/^data:image\/svg\+xml/i.test(src) && !/\.svg([?#]|$)/i.test(src)) return src;
  const copy = smallCopies.get(src);
  if (copy !== undefined) return copy ?? src;
  smallCopies.set(src, null);
  makeSmallCopy(src);
  return src;
}

function makeSmallCopy(src: string) {
  const image = new Image();
  image.onload = () => {
    const longest = Math.max(image.naturalWidth, image.naturalHeight);
    if (!image.naturalWidth || !image.naturalHeight) return;
    const scale = SMALL_SIDE * Math.min(Math.max(window.devicePixelRatio || 1, 1), 3) / longest;
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
    canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
    try {
      canvas.getContext('2d')!.drawImage(image, 0, 0, canvas.width, canvas.height);
      canvas.toBlob(blob => {
        if (!blob) return;
        smallCopies.set(src, URL.createObjectURL(blob));
        // Pictures replaced in the builder leave copies behind: let go of the oldest.
        for (const [old, address] of smallCopies) {
          if (smallCopies.size <= SMALL_COPIES_KEPT) break;
          smallCopies.delete(old);
          if (address) URL.revokeObjectURL(address);
        }
        smallCopiesMade.update(made => made + 1);
      });
    } catch {
      // The browser won't let this picture be copied: the picture itself stays.
    }
  };
  image.src = src;
}
