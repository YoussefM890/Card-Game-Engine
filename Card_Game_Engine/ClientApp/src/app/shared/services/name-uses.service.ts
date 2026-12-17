import {Injectable, signal} from '@angular/core';
import {Subject} from 'rxjs';
import {NamedThing, NamePlace} from './game-variants.service';

/** How a thing is looked up: by its id where it has one (it keeps it through a rename), else by its name. */
export interface NameKey {
  kind: string;
  name?: string | null;
  of?: string | null;
  id?: number | null;
}

/**
 * Where each named thing of the game in the builder is used (v0.48). The builder asks the server after every
 * change it applies (as it asks for checks); the pages read it here, so a page shows the uses of the game as it
 * was applied, under the names it had then. Going to a place is asked here and done by the builder.
 */
@Injectable({providedIn: 'root'})
export class NameUsesService {
  /** Every named thing with its places (empty: not known yet). */
  readonly things = signal<NamedThing[]>([]);

  /** A place someone asked to go to (the builder opens its page and shows it). */
  readonly goTo$ = new Subject<{ pointer: string, from?: string }>();

  /**
   * The place being shown (v0.48): its pointer, and the key the page that holds it marks its item with
   * ("variable:12"). A folded rule that holds it unfolds; a page opens the item.
   */
  readonly focus = signal<{ pointer: string, key: string } | null>(null);

  find(key: NameKey): NamedThing | undefined {
    const same = (a?: string | null, b?: string | null) => (a ?? '').trim().toLowerCase() === (b ?? '').trim().toLowerCase();
    const sameOf = (t: NamedThing) => key.of == null || t.of == null || same(t.of, key.of);
    return this.things().find(t => t.kind === key.kind && sameOf(t) && (key.id != null && t.id != null
      ? t.id === key.id
      : same(t.name, key.name)));
  }

  places(key: NameKey): NamePlace[] {
    return this.find(key)?.places ?? [];
  }

  /**
   * Asks the person before something used is removed: true when it is not used or they said yes. The message
   * names the first places ("[Bid] is used in 4 places: ...").
   */
  confirmRemove(key: NameKey, called: string): boolean {
    const places = this.places(key);
    if (places.length === 0) return true;
    const shown = places.slice(0, 6).map(p => `• ${p.where}`);
    if (places.length > 6) shown.push(`• ...and ${places.length - 6} more`);
    return confirm(`${called} is used in ${places.length} ${places.length === 1 ? 'place' : 'places'}:\n${shown.join('\n')}\n\n` +
      'Remove it anyway? Those places will need fixing (the Checks page will list them).');
  }

  goTo(place: NamePlace, from?: string) {
    this.goTo$.next({pointer: place.pointer, from});
  }

  /** Goes to where a thing is defined (its variable, function, table, column, player...). */
  goToDefinition(thing: NamedThing, from?: string) {
    if (thing.at) this.goTo$.next({pointer: thing.at, from});
  }

  /**
   * The named thing a formula names at a spot of its text (the caret): [Bid], [Score:me] and [Seats.Hand] give the
   * variable or column (a "[Seats.Hand]" written on its table's side gives the table), a word before "(" its function,
   * and a word or a quoted text a choice, player or side of that name. Undefined: nothing of the game's there.
   */
  thingAt(text: string, at: number): NamedThing | undefined {
    const things = this.things();
    const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
    const named = (kinds: string[], name: string, of?: string) =>
      kinds.map(kind => things.find(t => t.kind === kind && same(t.name, name) && (of == null || same(t.of ?? '', of))))
        .find(t => !!t);

    // Inside brackets: up to the first ":" is the name, the rest is whose it is (or a list index)
    const open = at > 0 ? text.lastIndexOf('[', at - 1) : -1;
    const close = open >= 0 ? text.indexOf(']', open) : -1;
    if (open >= 0 && close >= at) {
      const inside = text.slice(open + 1, close);
      const colon = inside.indexOf(':');
      const name = colon < 0 ? inside : inside.slice(0, colon);
      if (colon < 0 || at <= open + 1 + colon) {
        const dot = name.lastIndexOf('.');
        if (dot > 0) {
          const table = name.slice(0, dot), column = name.slice(dot + 1);
          return at <= open + 1 + dot ? named(['table'], table) : named(['column'], column, table) ?? named(['table'], table);
        }
        return named(['variable'], name) ?? named(['column'], name);
      }
      // After the colon: a player or side named there ([Score:North])
      return named(['player', 'team'], inside.slice(colon + 1));
    }

    // Quoted text: a choice, player or side of that name
    const quotes = [...text.matchAll(/"([^"]*)"/g)].find(m => m.index! < at && at <= m.index! + m[0].length);
    if (quotes) return named(['choice', 'player', 'team'], quotes[1]);

    // A word: before "(" a function, else a choice, player or side (or a table, before ".")
    const word = [...text.matchAll(/[A-Za-z_][\w]*/g)].find(m => m.index! <= at && at <= m.index! + m[0].length);
    if (!word) return undefined;
    const after = text.slice(word.index! + word[0].length).trimStart();
    if (after.startsWith('(')) return named(['function'], word[0]);
    if (after.startsWith('.')) return named(['table'], word[0]) ?? named(['variable'], word[0]);
    return named(['choice', 'player', 'team', 'function', 'variable'], word[0]);
  }
}
