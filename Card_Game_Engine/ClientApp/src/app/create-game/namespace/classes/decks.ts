import {behindFace, canBeBehind, CardLook, nameShown, standardFace, USUAL_CARD} from "../../../_reusable-components/card/card-visuals";
import {Card} from "./card";
import {
  CardColumnSettings, CardOption, FIRST_OWN_OPTION_ID, NO_SUIT_ID, ResolvedColumns, STANDARD_OPTIONS, autoCardName,
  cardNameOf, columnsToSettings, normalizeCardColumns, resolveColumns,
} from "./card-columns";
import {GamePictureSettings, PICTURE_LIMITS, normalizePictures, picturesSize, tidyPictures, toGamePictures} from "./card-pictures";
import {CardShow} from "../../../shared/card-values/model";
import {normalizeCardShows} from "../../../shared/card-values/settings";
import {AudienceEnum, VariableDefinition, VariableScopeEnum, VariableTypeEnum} from "./variable";

/*
 * Decks: the card side of a game on its own, so it can be picked ready-made, saved and used in another game.
 * A deck only fills what the Deck page edits by hand; nothing here is known to the server or the AI.
 */

/** The card side of a game: what the Deck page edits. `variables` are all of the game's, card variables among them. */
export interface GameCards {
  startingDeck: Card[];
  cardColumns: CardColumnSettings | null;
  variables: VariableDefinition[];
  pictures: GamePictureSettings | null;
  /** v0.55: the values drawn on the cards. */
  cardShows: CardShow[] | null;
}

/** A deck as it is kept in a file, in My decks and in the app's ready-made list. */
export interface Deck {
  /** Marks the file as a deck (the format's version). */
  cgeDeck: 1;
  name: string;
  description?: string;
  cardColumns: CardColumnSettings | null;
  /** The deck's own card variables (never a game, player or team variable). */
  variables: VariableDefinition[];
  startingDeck: Card[];
  pictures: GamePictureSettings | null;
  /** v0.55: the values drawn on its cards (decks saved before have none). */
  cardShows?: CardShow[] | null;
}

/** What using a deck made of the game's cards, and what the creator should know about it. */
export interface DeckChange {
  cards: GameCards;
  notes: string[];
}

const copy = <T>(value: T): T => JSON.parse(JSON.stringify(value ?? null));
const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
const isCardVariable = (v: VariableDefinition) => v.scope === VariableScopeEnum.Card;

/** The pictures a deck's cards show (and its back): what a deck carries of a game's pictures. */
function usedPictures(cards: Card[], pictures: GamePictureSettings | null): GamePictureSettings | null {
  if (!pictures?.items) return null;
  const used = new Set(cards.filter(c => c.face?.startsWith('pic:')).map(c => c.face!.slice(4)));
  if (pictures.back) used.add(pictures.back);
  const items = Object.fromEntries(Object.entries(pictures.items).filter(([id]) => used.has(id)));
  return tidyPictures({...pictures, items});
}

/** The deck of a game: its cards with everything they need, and nothing else of the game. */
export function deckOf(game: GameCards, name: string, description?: string): Deck {
  const cards = copy(game.startingDeck) ?? [];
  return {
    cgeDeck: 1,
    name: name.trim() || 'My deck',
    ...(description?.trim() ? {description: description.trim()} : {}),
    cardColumns: copy(game.cardColumns),
    variables: copy((game.variables ?? []).filter(isCardVariable)),
    startingDeck: cards,
    pictures: usedPictures(cards, game.pictures),
    ...(game.cardShows?.length ? {cardShows: copy(game.cardShows)} : {}),
  };
}

/**
 * Reads a deck from a file's content: a deck file, or a whole game (then its cards are the deck). Only what CGE
 * knows is kept. Throws an Error whose message says, in plain words, why the file can't be used.
 */
export function normalizeDeck(value: any, fallbackName = 'Deck'): Deck {
  if (!value || typeof value !== 'object' || !Array.isArray(value.startingDeck))
    throw new Error("isn't a deck or a game (it has no list of cards)");
  const variableIds = new Set<number>();
  const variables: VariableDefinition[] = (Array.isArray(value.variables) ? value.variables : [])
    .filter((v: any) => v && v.scope === VariableScopeEnum.Card && Number.isInteger(v.id)
      && typeof v.name === 'string' && v.name.trim() && !variableIds.has(v.id) && variableIds.add(v.id))
    .map((v: any): VariableDefinition => ({
      id: v.id,
      name: v.name.trim(),
      type: [VariableTypeEnum.Number, VariableTypeEnum.Boolean, VariableTypeEnum.Enum].includes(v.type) ? v.type : VariableTypeEnum.Number,
      scope: VariableScopeEnum.Card,
      initialValue: v.initialValue == null ? '' : String(v.initialValue),
      options: (Array.isArray(v.options) ? v.options : []).filter((o: any) => Number.isInteger(o?.id))
        .map((o: any) => ({id: o.id, name: String(o.name ?? '')})),
      ...(typeof v.shownAs === 'string' && v.shownAs.trim() ? {shownAs: v.shownAs.trim()} : {}),
      ...(typeof v.min === 'number' ? {min: v.min} : {}),
      ...(typeof v.max === 'number' ? {max: v.max} : {}),
      visibility: {
        audiences: Array.isArray(v.visibility?.audiences) && v.visibility.audiences.length === 0 ? [] : [AudienceEnum.All],
        playerIds: [], teamIds: [],
      },
      exceptions: (Array.isArray(v.exceptions) ? v.exceptions : []).filter((e: any) => typeof e?.when === 'string')
        .map((e: any) => ({when: e.when, value: String(e.value ?? '')})),
    }));
  const cards: Card[] = value.startingDeck
    .filter((c: any) => Number.isInteger(c?.value) && Number.isInteger(c?.suit))
    .map((c: any) => {
      const card = new Card(c.value, c.suit);
      if (typeof c.name === 'string' && c.name.trim()) card.name = c.name.trim();
      if (typeof c.face === 'string') card.face = c.face;
      if (canBeBehind(c.behind)) card.behind = c.behind;
      if (typeof c.showName === 'boolean') card.showName = c.showName;
      const values = Object.entries(c.values && typeof c.values === 'object' ? c.values : {})
        .filter(([id, v]) => variableIds.has(Number(id)) && `${v}`.trim() !== '').map(([id, v]) => [id, String(v)]);
      if (values.length) card.values = Object.fromEntries(values);
      return card;
    });
  if (cards.length === 0) throw new Error('has no cards');
  const pictures = usedPictures(cards, normalizePictures(value.pictures));
  if (pictures) {
    const big = Object.entries(pictures.items).find(([, source]) => source.length > PICTURE_LIMITS.each);
    if (big) throw new Error(`has a picture that is too big ("${big[0]}"; a picture may be ${PICTURE_LIMITS.each / 1000} KB)`);
    if (picturesSize(pictures.items) > PICTURE_LIMITS.total || Object.keys(pictures.items).length > PICTURE_LIMITS.count)
      throw new Error(`has too many pictures (a game may have ${PICTURE_LIMITS.count}, ${PICTURE_LIMITS.total / 1_000_000} MB together)`);
  }
  const shows = normalizeCardShows(value.cardShows);
  const description = value.cgeDeck && typeof value.description === 'string' ? value.description.trim() : '';
  return {
    cgeDeck: 1,
    name: (typeof value.name === 'string' && value.name.trim()) || fallbackName,
    ...(description ? {description} : {}),
    cardColumns: normalizeCardColumns(value.cardColumns),
    variables,
    startingDeck: cards,
    pictures,
    ...(shows ? {cardShows: shows} : {}),
  };
}

/**
 * Where a deck's card variables go in a game: one named like a card variable the game has takes its place (and
 * its id, so what the rules point at stays), any other gets an id the game doesn't use. Returns the deck's
 * variable id → the id in the game.
 */
function placeVariables(deck: Deck, mine: VariableDefinition[], others: VariableDefinition[], keepMine: boolean,
                        notes: string[]): { variables: VariableDefinition[], ids: Map<number, number> } {
  const ids = new Map<number, number>();
  const out: VariableDefinition[] = keepMine ? mine.map(v => copy(v)) : [];
  const taken = new Set([...others, ...(keepMine ? mine : [])].map(v => v.id));
  for (const theirs of deck.variables) {
    const twin = mine.find(v => same(v.name, theirs.name));
    if (twin && keepMine) {
      // The game's own variable stays as it is; it only learns the choices the deck's cards may be given
      const kept = out.find(v => v.id === twin.id)!;
      if (kept.type === VariableTypeEnum.Enum && theirs.type === VariableTypeEnum.Enum)
        for (const option of theirs.options)
          if (!kept.options.some(o => same(o.name, option.name)))
            kept.options.push({id: Math.max(0, ...kept.options.map(o => o.id)) + 1, name: option.name});
      ids.set(theirs.id, twin.id);
      continue;
    }
    let id = twin && !taken.has(twin.id) ? twin.id : theirs.id;
    if (taken.has(id) || id <= 0) id = Math.max(0, ...taken) + 1;
    taken.add(id);
    const added: VariableDefinition = {...copy(theirs), id};
    if (others.some(v => same(v.name, added.name))) {
      added.name = `${added.name} (cards)`;
      notes.push(`The deck's card variable "${theirs.name}" is called "${added.name}" here: your game has another variable of that name.`);
    }
    ids.set(theirs.id, id);
    out.push(added);
  }
  return {variables: out, ids};
}

function withValueIds(card: Card, ids: Map<number, number>): Record<number, string> | undefined {
  const entries = Object.entries(card.values ?? {}).filter(([id]) => ids.has(Number(id)))
    .map(([id, value]) => [ids.get(Number(id)), value]);
  return entries.length ? Object.fromEntries(entries) : undefined;
}

/** The game's card side becomes the deck: its cards, card choices, card variables and pictures. */
export function replaceDeck(game: GameCards, deck: Deck): DeckChange {
  const notes: string[] = [];
  const others = (game.variables ?? []).filter(v => !isCardVariable(v));
  const mine = (game.variables ?? []).filter(isCardVariable);
  const placed = placeVariables(deck, mine, others, false, notes);
  const startingDeck = deck.startingDeck.map(card => {
    const out: Card = {...copy(card)};
    const values = withValueIds(card, placed.ids);
    if (values) out.values = values; else delete out.values;
    return out;
  });
  return {
    cards: {
      startingDeck,
      cardColumns: copy(deck.cardColumns),
      variables: [...copy(others), ...placed.variables],
      pictures: deck.pictures ? {...deck.pictures, items: {...deck.pictures.items}} : null,
      cardShows: copy(deck.cardShows),
    },
    notes,
  };
}

/** Writes a deck's formulas with the game's names for Rank, Suit and Color where the two call them differently. */
function withGameNames(text: string | null | undefined, theirs: ResolvedColumns, mine: ResolvedColumns): string {
  let out = text ?? '';
  for (const key of ['rank', 'suit', 'color'] as const) {
    if (same(theirs[key].name, mine[key].name)) continue;
    const name = theirs[key].name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    // v0.50: a card variable is read after a dot (this.Rank, c.Rank, cell(3).top.Rank, game.Played.first.Rank)
    out = out.replace(new RegExp(`(?<=\\.)${name}(?![\\p{L}\\p{N}_])`, 'giu'), () => mine[key].name);
  }
  return out;
}

/** A deck's values on the cards, with the game's names for Rank, Suit and Color. */
function withShowNames(shows: CardShow[] | null | undefined, theirs: ResolvedColumns, mine: ResolvedColumns): CardShow[] | null {
  return shows?.length ? copy(shows).map(show => {
    for (const key of ['value', 'normal', 'full', 'empty', 'when'] as const) if (show[key]) show[key] = withGameNames(show[key], theirs, mine);
    return show;
  }) : null;
}

/**
 * The deck's cards join the game's. The game keeps what it has: a choice or card variable of the deck named like
 * one of the game's is that one; what the game doesn't have yet is added, and the added cards are rewritten to the
 * game's ids. An added card looks and is called as it was in its deck. Throws an Error (plain words) when the
 * pictures don't fit.
 */
export function addDeck(game: GameCards, deck: Deck): DeckChange {
  const notes: string[] = [];
  const mine = resolveColumns(copy(game.cardColumns));
  const theirs = resolveColumns(deck.cardColumns);

  // ---- Rank and Suit choices: by name; new ones keep a standard id when it is free ----
  const optionIds = {rank: new Map<number, number>(), suit: new Map<number, number>()};
  for (const key of ['rank', 'suit'] as const) {
    const field = key === 'rank' ? 'value' : 'suit';
    const used = new Set(deck.startingDeck.map(card => card[field]));
    const options = mine[key].options;
    const added: string[] = [];
    for (const option of theirs[key].options) {
      if (!used.has(option.id)) continue;
      // "No suit" means the same in every game, whatever it is called there
      const twin = options.find(o => same(o.name, option.name))
        ?? (key === 'suit' && option.id === NO_SUIT_ID ? options.find(o => o.id === NO_SUIT_ID) : undefined);
      if (twin) {
        optionIds[key].set(option.id, twin.id);
        continue;
      }
      const standard = option.id <= STANDARD_OPTIONS[key].length;
      const id = standard && !options.some(o => o.id === option.id) ? option.id
        : Math.max(FIRST_OWN_OPTION_ID - 1, ...options.map(o => o.id)) + 1;
      const fresh: CardOption = {id, name: option.name, number: option.number};
      options.push(fresh);
      optionIds[key].set(option.id, id);
      added.push(option.name);
    }
    if (added.length) {
      if (key === 'suit') options.forEach((o, i) => o.number = i + 1); // suits count by their place in the list
      notes.push(`${mine[key].name} has ${added.length} new ${added.length === 1 ? 'choice' : 'choices'}: ` +
        `${added.slice(0, 8).join(', ')}${added.length > 8 ? ', ...' : ''}.`);
    }
  }

  // ---- card variables ----
  const others = (game.variables ?? []).filter(v => !isCardVariable(v));
  const mineVariables = (game.variables ?? []).filter(isCardVariable);
  const placed = placeVariables(deck, mineVariables, others, true, notes);
  const fresh = placed.variables.filter(v => !mineVariables.some(m => m.id === v.id));
  for (const variable of fresh) {
    variable.initialValue = withGameNames(variable.initialValue, theirs, mine);
    variable.exceptions = (variable.exceptions ?? []).map(e => ({
      when: withGameNames(e.when, theirs, mine), value: withGameNames(e.value, theirs, mine),
    }));
  }
  if (fresh.length)
    notes.push(`New card ${fresh.length === 1 ? 'variable' : 'variables'}: ${fresh.map(v => v.name).join(', ')}.`);

  // ---- pictures: the game's stay; a deck picture whose name is taken by another picture gets a new name ----
  const hadPictures = Object.keys(game.pictures?.items ?? {}).length > 0;
  const items: Record<string, string> = {...(game.pictures?.items ?? {})};
  const noCards = (game.startingDeck ?? []).length === 0;
  const takesBack = !game.pictures?.back && noCards && !!deck.pictures?.back;
  const shown = new Set(deck.startingDeck.filter(c => c.face?.startsWith('pic:')).map(c => c.face!.slice(4)));
  if (takesBack) shown.add(deck.pictures!.back!);
  const pictureIds = new Map<string, string>();
  for (const [id, source] of Object.entries(deck.pictures?.items ?? {})) {
    if (!shown.has(id)) continue;
    let name = id;
    for (let n = 2; items[name] !== undefined && items[name] !== source; n++) name = `${id.slice(0, 60)}-${n}`;
    items[name] = source;
    pictureIds.set(id, name);
  }
  if (picturesSize(items) > PICTURE_LIMITS.total)
    throw new Error(`The pictures don't fit: a game's pictures may be ${PICTURE_LIMITS.total / 1_000_000} MB together.`);
  if (Object.keys(items).length > PICTURE_LIMITS.count)
    throw new Error(`That is too many pictures: a game may have ${PICTURE_LIMITS.count}.`);
  // How pictures sit on a card is the game's choice; a game without pictures takes the deck's. The same for what is behind the cards and their names
  const ground = noCards && !game.pictures?.behind && !game.pictures?.background ? deck.pictures : game.pictures;
  const pictures = tidyPictures({
    items, fit: (hadPictures ? game : deck).pictures?.fit, behind: ground?.behind, background: ground?.background,
    showName: noCards ? game.pictures?.showName ?? deck.pictures?.showName : game.pictures?.showName,
    ...(takesBack ? {back: pictureIds.get(deck.pictures!.back!) ?? deck.pictures!.back, backBehind: deck.pictures!.backBehind ?? deck.pictures!.behind ?? deck.pictures!.background ?? USUAL_CARD}
      : {back: game.pictures?.back, backBehind: game.pictures?.backBehind}),
  });
  const [there, here] = [toGamePictures(deck.pictures), toGamePictures(pictures)];

  // ---- the cards ----
  const added = deck.startingDeck.map(card => {
    const out = new Card(optionIds.rank.get(card.value) ?? card.value, optionIds.suit.get(card.suit) ?? card.suit);
    const name = cardNameOf(card, theirs);
    if (card.name?.trim() || autoCardName(out.value, out.suit, mine) !== name) out.name = name;
    if (card.face !== undefined && card.face !== null) {
      out.face = card.face.startsWith('pic:') ? 'pic:' + (pictureIds.get(card.face.slice(4)) ?? card.face.slice(4)) : card.face;
    } else {
      // No picture named: it showed the standard picture of its ids in the deck. Its ids here may be others.
      const was = standardFace(card.value, card.suit);
      if (was !== standardFace(out.value, out.suit)) out.face = was || 'none';
    }
    // What was behind it in its deck stays behind it, and a name nobody read on it stays unread
    const behind = behindFace(card, there);
    if (behind !== behindFace(out, here)) out.behind = behind ?? USUAL_CARD;
    if (nameShown(card, there) !== nameShown(out, here)) out.showName = nameShown(card, there);
    const values = withValueIds(card, placed.ids);
    if (values) out.values = values;
    return out;
  });

  return {
    cards: {
      startingDeck: [...copy(game.startingDeck ?? []), ...added],
      cardColumns: columnsToSettings(mine),
      variables: [...copy(others), ...placed.variables],
      pictures,
      // How the values look is the game's choice; a game that shows none takes the deck's
      cardShows: game.cardShows?.length ? copy(game.cardShows) : withShowNames(deck.cardShows, theirs, mine),
    },
    notes,
  };
}

/** A few of a deck's cards to show it by: different ones, spread over the whole deck. */
export function deckSample(deck: Deck, count: number): (CardLook & { isFaceUp: true })[] {
  const columns = resolveColumns(deck.cardColumns);
  const seen = new Set<string>();
  const different: (CardLook & { isFaceUp: true })[] = [];
  for (const card of deck.startingDeck) {
    const key = `${card.value}:${card.suit}:${card.name ?? ''}:${card.face ?? ''}:${card.behind ?? ''}:${card.showName ?? ''}`;
    if (seen.has(key)) continue;
    seen.add(key);
    different.push({value: card.value, suit: card.suit, name: cardNameOf(card, columns), face: card.face, behind: card.behind, showName: card.showName, isFaceUp: true});
  }
  if (different.length <= count) return different;
  return Array.from({length: count}, (_, i) => different[Math.round(i * (different.length - 1) / (count - 1))]);
}

/** "Colour deck.deck.json": the file a deck is downloaded as. */
export function deckFileName(deck: Deck): string {
  return `${deck.name.replace(/[^\w\- ]+/g, '').trim() || 'deck'}.deck.json`;
}
