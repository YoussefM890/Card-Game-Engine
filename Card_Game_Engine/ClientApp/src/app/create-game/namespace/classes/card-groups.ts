import {Card} from "./card";

/*
 * v0.61: the same cards of a deck as one group (the Deck page). A deck is a list and stays in its order: a group only says
 * which places of it hold the same card.
 */

/** So many cards a deck holds at most (as in the code form of a game: CodeReader.MostCards). */
export const MOST_CARDS = 2000;

/** Cards of the deck that are the same, in its order, and their places in it. */
export interface CardGroup {
  cards: Card[];
  places: number[];
}

/**
 * A card as the game keeps it: no empty name, and typed values only for the card variables it has (ids). What a card can have
 * is written here once: it is what is saved, and what makes two cards the same.
 */
export function keptCard(card: Card, ids: ReadonlySet<number>): Card {
  const out = new Card(card.value, card.suit);
  if (card.name?.trim()) out.name = card.name.trim();
  if (card.face !== undefined && card.face !== null) out.face = card.face;
  if (card.behind) out.behind = card.behind;
  if (card.showName !== undefined && card.showName !== null) out.showName = card.showName;
  const kept = Object.entries(card.values ?? {}).filter(([id, value]) => ids.has(Number(id)) && `${value}`.trim() !== '');
  if (kept.length) out.values = Object.fromEntries(kept);
  return out;
}

/** Everything about a card in one text: two cards with the same text are the same card. */
export const sameText = (card: Card, ids: ReadonlySet<number>): string => JSON.stringify(keptCard(card, ids));

/**
 * The different cards of a deck, each where its first one is. The cards kept apart (those being edited) are a group of their
 * own, also while they pass through another card's name or rank.
 */
export function groupCards(deck: readonly Card[], textOf: (card: Card) => string, apart?: ReadonlySet<Card>): CardGroup[] {
  const groups = new Map<string, CardGroup>();
  deck.forEach((card, place) => {
    const key = (apart?.has(card) ? 'apart ' : '') + textOf(card);
    const group = groups.get(key);
    if (group) {
      group.cards.push(card);
      group.places.push(place);
    } else {
      groups.set(key, {cards: [card], places: [place]});
    }
  });
  return [...groups.values()];
}

/** What stands among the cards of the Deck page. */
export interface ShownGroups {
  groups: CardGroup[];
  /** How many different cards the deck has. */
  different: number;
  /** The one being edited. */
  edited: CardGroup | null;
  /** How many other cards it is the same as by now, while it is still by itself. */
  twins: number;
}

/**
 * The deck as it is shown: the same cards once (grouping), or every card by itself. joined: the cards being edited join the ones
 * they are the same as. Not while their form is used: a card on its way to another rank and suit passes through other cards, and
 * the next change would be made to those too.
 */
export function shownGroups(deck: readonly Card[], ids: ReadonlySet<number>, grouping: boolean, editing: ReadonlySet<Card>, joined: boolean): ShownGroups {
  const texts = new Map(deck.map(card => [card, sameText(card, ids)])), textOf = (card: Card) => texts.get(card)!;
  const groups = grouping ? groupCards(deck, textOf, joined ? undefined : editing) : deck.map((card, place) => ({cards: [card], places: [place]}));
  const edited = groups.find(group => group.cards.some(card => editing.has(card))) ?? null;
  const twins = grouping && edited ? deck.filter(card => textOf(card) === textOf(edited.cards[0])).length - edited.cards.length : 0;
  return {groups, different: new Set(texts.values()).size, edited, twins};
}

/** The deck with this many cards of a group (at least one): more go right after its last card, fewer takes the last ones away. */
export function withCount(deck: readonly Card[], group: CardGroup, count: number): { deck: Card[], added: Card[] } {
  const more = count - group.cards.length;
  if (more <= 0) {
    const gone = new Set(group.cards.slice(Math.max(1, count)));
    return {deck: deck.filter(card => !gone.has(card)), added: []};
  }
  const added = Array.from({length: more}, (): Card => JSON.parse(JSON.stringify(group.cards[0])));
  const after = group.places.at(-1)! + 1;
  return {deck: [...deck.slice(0, after), ...added, ...deck.slice(after)], added};
}
