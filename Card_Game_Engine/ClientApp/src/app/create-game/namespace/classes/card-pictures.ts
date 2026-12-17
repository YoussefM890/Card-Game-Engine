import {GamePictures, NO_PICTURES, PictureFit} from "../../../_reusable-components/card/card-visuals";

/*
 * A game's own card pictures ("pictures" in the game JSON). A picture has nothing to do with a card's values: a
 * deck card names the one it shows with face "pic:id". Mirrors the server's GamePictures
 * (Engine/Appearance/GamePictures.cs): keep the two together.
 */
export interface GamePictureSettings {
  /** How a picture sits on a card that doesn't have its shape. Left out = fit. */
  fit?: PictureFit;
  /** The colour behind a picture that doesn't cover the card (Fit), as #rrggbb. */
  background?: string | null;
  /** The picture id of the game's own card back. */
  back?: string | null;
  /** Picture id → the image as a data: address, or one of the app's own card files (assets/cards/...). */
  items: Record<string, string>;
}

/** Longest picture (characters of its address), all of a game's together, and how many. Under the server's. */
export const PICTURE_LIMITS = {each: 300_000, total: 3_000_000, count: 250};

const ID = /^[a-z0-9][a-z0-9_\-]{0,63}$/;
const DATA = /^data:image\/(svg\+xml|png|jpeg|webp);base64,[A-Za-z0-9+/=]+$/;
const ASSET = /^assets\/cards\/[a-z0-9_\-]+(\/[a-z0-9_\-]+)*\.(svg|png|jpg|webp)$/;
const COLOUR = /^#[0-9a-fA-F]{6}$/;

export function isPictureSource(source: unknown): source is string {
  return typeof source === 'string' && (ASSET.test(source) || DATA.test(source));
}

/** Keeps only what CGE knows of an imported "pictures" block; null when no picture is left. */
export function normalizePictures(value: any): GamePictureSettings | null {
  if (!value || typeof value !== 'object' || !value.items || typeof value.items !== 'object') return null;
  const items: Record<string, string> = {};
  for (const [id, source] of Object.entries(value.items))
    if (ID.test(id) && isPictureSource(source)) items[id] = source;
  if (Object.keys(items).length === 0) return null;
  const out: GamePictureSettings = {items};
  if (value.fit === 'fill' || value.fit === 'stretch') out.fit = value.fit;
  if (typeof value.background === 'string' && COLOUR.test(value.background)) out.background = value.background;
  if (typeof value.back === 'string' && items[value.back]) out.back = value.back;
  return out;
}

/** The pictures as the cards on screen read them. */
export function toGamePictures(settings: GamePictureSettings | null | undefined): GamePictures {
  if (!settings || !settings.items || Object.keys(settings.items).length === 0) return NO_PICTURES;
  return {
    items: settings.items,
    fit: settings.fit ?? 'fit',
    background: settings.background ?? null,
    back: settings.back && settings.items[settings.back] ? settings.back : null,
  };
}

export function picturesSize(items: Record<string, string>): number {
  return Object.values(items).reduce((sum, source) => sum + source.length, 0);
}

/** "Crimson 7" and "crimson-7.svg" both give "crimson-7": how a picture file finds its card. */
export function pictureSlug(text: string): string {
  return text.replace(/\.[a-z0-9]+$/i, '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 64);
}

/** Words that say nothing about which card a picture is for. */
const JOINING_WORDS = new Set(['of', 'the', 'and']);

/**
 * What a name is made of, whatever the order or the separators: "7_of-Crimson.png", "crimson 07" and "Crimson 7"
 * all give "7 crimson". The spelling still has to be right: a wrong picture on a card is worse than none.
 */
export function pictureWords(text: string): string {
  const words = pictureSlug(text).split('-').filter(Boolean).map(word => word.replace(/^0+(?=\d)/, ''));
  const telling = words.filter(word => !JOINING_WORDS.has(word));
  return (telling.length ? telling : words).sort().join(' ');
}

/** The picture for a card of this name among these: the one named exactly like it, else one made of the same words. */
export function pictureNamedLike(name: string, ids: string[]): string | null {
  const slug = pictureSlug(name);
  if (!slug) return null;
  if (ids.includes(slug)) return slug;
  const words = pictureWords(name);
  return ids.find(id => pictureWords(id) === words) ?? null;
}

/** What a card tells a picture about itself: its name, and its other values in words. */
export interface PictureCard {
  /** Its name: its own, or the one made from its rank and suit. */
  name: string;
  /** The name is the card's own (a card named "Recruit"), not made from its rank and suit. */
  ownName: boolean;
  /** Its other values as shown: rank and suit names, Color, every card variable ("Cavalry", "3"). */
  values: string[];
}

/** The picture a card gets, and the pictures that fitted it equally well when none could be picked. */
export interface PictureMatch {
  id: string | null;
  tied: string[];
}

/** A text's words as pictures compare them: lower case, no symbols, no leading zeros, no "of/the/and". */
function wordsOf(text: string): string[] {
  const words = pictureSlug(text).split('-').filter(Boolean).map(word => word.replace(/^0+(?=\d)/, ''));
  const telling = words.filter(word => !JOINING_WORDS.has(word));
  return telling.length ? telling : words;
}

/** Points for a word of a picture found in the card's name, and in another of its values. */
const IN_NAME = 10, IN_VALUE = 1;

/**
 * How well a picture fits a card (null: it doesn't). A picture's words are what it claims about its card: every
 * one must be found on the card (its name counts most, another value a little), and at least one in its name when
 * the card has a name of its own. The card may have more words than the picture. `left`: the card name's words
 * the picture doesn't say (the fewer, the more exact).
 */
export function pictureFit(id: string, card: PictureCard): { score: number, left: number } | null {
  return fitOf(id, cardWords(card), card.ownName);
}

function cardWords(card: PictureCard): { name: Set<string>, values: Set<string> } {
  return {name: new Set(wordsOf(card.name)), values: new Set(card.values.flatMap(wordsOf))};
}

function fitOf(id: string, {name, values}: { name: Set<string>, values: Set<string> }, ownName: boolean):
  { score: number, left: number } | null {
  const words = wordsOf(id);
  if (!words.length) return null;
  let score = 0, inName = 0;
  for (const word of words) {
    if (name.has(word)) {
      score += IN_NAME;
      inName++;
    } else if (values.has(word)) {
      score += IN_VALUE;
    } else {
      return null; // a word the card doesn't have: not this card's picture ("crimson-1" on Crimson 7)
    }
  }
  if (ownName && inName === 0) return null; // "2" on every card worth 2
  const said = new Set(words);
  return {score, left: [...name].filter(word => !said.has(word)).length};
}

/**
 * The picture for a card (v0.48, the PO's tolerant matcher): the one named exactly like it (as before), else the
 * one that fits best (`pictureFit`): the highest score, then the fewest words of the name left unsaid. Two that fit
 * equally well: none, and both are named so the creator picks. Spelling stays strict (no typos, no plurals).
 */
export function pictureFor(card: PictureCard, ids: string[]): PictureMatch {
  // (the caller leaves out the game's card back: it is never a face)
  const exact = pictureNamedLike(card.name, ids);
  if (exact) return {id: exact, tied: []};
  let best: { score: number, left: number } | null = null;
  let top: string[] = [];
  const words = cardWords(card);
  for (const id of ids) {
    const fit = fitOf(id, words, card.ownName);
    if (!fit) continue;
    const better = !best || fit.score > best.score || (fit.score === best.score && fit.left < best.left);
    if (better) {
      best = fit;
      top = [id];
    } else if (fit.score === best!.score && fit.left === best!.left) {
      top.push(id);
    }
  }
  return top.length === 1 ? {id: top[0], tied: []} : {id: null, tied: top};
}

/** A game without its pictures: what the AI, Simulate and the checks get (they never need them). */
export function withoutPictures<T extends { pictures?: unknown }>(game: T): T {
  if (!game?.pictures) return game;
  const {pictures, ...rest} = game;
  return rest as T;
}

function base64(text: string): string {
  const bytes = new TextEncoder().encode(text);
  let binary = '';
  for (let i = 0; i < bytes.length; i += 0x8000) binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return btoa(binary);
}

/** The longer side of an uploaded photo or drawing after it is made smaller (cards are small on a table). */
const RASTER_SIDE = 720;

/**
 * Reads a picture file into the address a game keeps. An SVG is kept as it is, told only to take the shape it is
 * given (so Stretch can stretch it). A PNG, JPG or WebP is made smaller and stored as WebP. Throws an Error whose
 * message says, in plain words, why the file can't be used.
 */
export async function readPictureFile(file: File): Promise<string> {
  let source: string;
  if (file.type === 'image/svg+xml' || /\.svg$/i.test(file.name)) {
    const doc = new DOMParser().parseFromString(await file.text(), 'image/svg+xml');
    const svg = doc.documentElement;
    if (svg.localName !== 'svg' || doc.querySelector('parsererror')) throw new Error("isn't a readable SVG file");
    // The picture has to say its own size (browsers don't work it out once it may be stretched) and to take the
    // shape it is given: then Fit and Fill keep its proportions and Stretch pulls it to the card's.
    const number = (name: string) => /^\s*[\d.]+(px)?\s*$/.test(svg.getAttribute(name) ?? '') ? parseFloat(svg.getAttribute(name)!) : 0;
    let width = number('width'), height = number('height');
    const box = (svg.getAttribute('viewBox') ?? '').trim().split(/[\s,]+/).map(Number);
    if (box.length === 4 && box[2] > 0 && box[3] > 0) {
      if (!(width > 0 && height > 0)) [width, height] = [box[2], box[3]];
    } else if (width > 0 && height > 0) {
      svg.setAttribute('viewBox', `0 0 ${width} ${height}`);
    } else {
      throw new Error('has no size (an SVG needs a viewBox, or a width and a height)');
    }
    svg.setAttribute('width', String(width));
    svg.setAttribute('height', String(height));
    svg.setAttribute('preserveAspectRatio', 'none');
    // A card picture is shown as an image, where scripts never run: they are only weight
    doc.querySelectorAll('script').forEach(node => node.remove());
    source = 'data:image/svg+xml;base64,' + base64(new XMLSerializer().serializeToString(svg));
  } else if (/^image\/(png|jpeg|webp)$/.test(file.type) || /\.(png|jpe?g|webp)$/i.test(file.name)) {
    let bitmap: ImageBitmap;
    try {
      bitmap = await createImageBitmap(file);
    } catch {
      throw new Error("isn't a readable picture");
    }
    const scale = Math.min(1, RASTER_SIDE / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));
    canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    bitmap.close();
    source = canvas.toDataURL('image/webp', 0.9);
    if (!source.startsWith('data:image/webp')) source = canvas.toDataURL('image/png'); // a browser without WebP
  } else {
    throw new Error('is not an SVG, PNG, JPG or WebP picture');
  }
  if (source.length > PICTURE_LIMITS.each)
    throw new Error(`is too big (${Math.round(source.length / 1000)} KB; a picture may be ${PICTURE_LIMITS.each / 1000} KB)`);
  return source;
}
