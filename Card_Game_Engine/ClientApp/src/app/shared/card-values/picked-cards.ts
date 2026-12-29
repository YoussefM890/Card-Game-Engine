import {CardShow, MOST_STATES, MOST_VALUES} from "./model";
import {LOOKS} from "./looks";
import {isLook} from "./settings";

/*
 * v0.61: on which cards of the game a value is drawn: all of them, or the ones picked by name (every copy of a card has its
 * name). The server decides it the same way (Engine/CardShows/CardShow.cs: IsOn, KeptOn).
 */

/** A card's name as names are compared. */
export const cardKey = (name: string) => name.trim().toLowerCase();

/** Whether a value is drawn on the cards of this name. */
export const isOnCard = (show: CardShow, name: string): boolean => !show.cards || show.cards.some(one => cardKey(one) === cardKey(name));

/** v0.59: it shows no value but what the card is just now (frozen). */
export const isState = (show: CardShow): boolean => isLook(show.look) && !!LOOKS[show.look].state;

/** Every different name once, in the order of the deck. */
export function differentNames(names: readonly string[]): string[] {
  const seen = new Set<string>();
  return names.filter(name => !seen.has(cardKey(name)) && !!seen.add(cardKey(name)));
}

const isComplete = (show: CardShow) => !!show.value.trim() || isState(show) && !!show.when?.trim();
const most = (state: boolean) => state ? MOST_STATES : MOST_VALUES;
/** The cards of a game; one without a deck is asked as if it had a card. */
const some = (names: readonly string[]) => names.length ? names : [''];

/** The cards that show so many values (or states) that this one is left out: the ones before it in the list come first. */
export function leftOutOn(shows: readonly CardShow[], show: CardShow, names: readonly string[]): string[] {
  const state = isState(show), before = shows.slice(0, shows.indexOf(show)).filter(other => isState(other) === state && isComplete(other));
  return some(names).filter(name => isOnCard(show, name) && before.filter(other => isOnCard(other, name)).length >= most(state));
}

/** The cards that can take one more value (or state). */
export function withRoom(shows: readonly CardShow[], state: boolean, names: readonly string[]): string[] {
  return some(names).filter(name => shows.filter(show => isState(show) === state && isOnCard(show, name)).length < most(state));
}

/** Whether two values are ever drawn on the same card. */
export const shareACard = (a: CardShow, b: CardShow, names: readonly string[]) => some(names).some(name => isOnCard(a, name) && isOnCard(b, name));

/** The value on this card, or no longer on it. On all of them again, it is on every card, also on those made later. */
export function putOn(show: CardShow, name: string, on: boolean, names: readonly string[]): CardShow {
  const {cards: _, ...all} = show;
  const cards = differentNames(names).filter(one => cardKey(one) === cardKey(name) ? on : isOnCard(show, one));
  return cards.length === differentNames(names).length ? all : {...all, cards};
}

/** Whom a value was picked for: the cards themselves, because their names change while they are typed. */
export interface Picks<C> {
  /** The names as last written; other ones mean the maker picked anew. */
  names: readonly string[];
  picked: Set<C>;
  known: Set<C>;
  /** Names of the game's file that no card had: kept, the game check speaks of them. */
  unknown: string[];
}

/**
 * The picked cards of a value after the deck changed: a renamed card stays picked (also while its name passes through another
 * card's), a card that is new counts by its name (so a copy is picked too), and a name whose cards are gone leaves the list.
 */
export function followCards<C>(show: CardShow, deck: readonly C[], nameOf: (card: C) => string, before: Map<number, Picks<C>>): CardShow {
  if (!show.cards) {
    before.delete(show.id);
    return show;
  }
  const was = before.get(show.id), same = !!was && was.names.length === show.cards.length && was.names.every((name, i) => name === show.cards![i]);
  const byName = (card: C) => isOnCard(show, nameOf(card));
  const picked = deck.filter(card => same && was.known.has(card) ? was.picked.has(card) : byName(card));
  const inDeck = new Set(deck.map(card => cardKey(nameOf(card))));
  const unknown = (same ? was.unknown : show.cards).filter(name => !inDeck.has(cardKey(name)));
  const now = [...differentNames(picked.map(nameOf)), ...unknown];
  const names = sameNames(now, show.cards) ? show.cards : now;
  before.set(show.id, {names, picked: new Set(picked), known: new Set(deck), unknown});
  return names === show.cards ? show : {...show, cards: names};
}

/** The same cards, whatever the order. */
function sameNames(a: readonly string[], b: readonly string[]): boolean {
  const names = new Set(b);
  return a.length === b.length && a.every(name => names.has(name));
}
