import {Injectable, inject} from '@angular/core';
import {ConfigService} from './config.service';
import {MissingNameService} from './missing-name.service';
import {HandedOutService} from '../places/handed-out.service';
import {withoutPictures} from '../../create-game/namespace/classes/card-pictures';

/** One thing a formula field offers where the caret is (POST api/names/complete, v0.50). */
export interface Completion {
  text: string;
  /** game, player, card, column, table, list, function, value, word: the colour it is shown in. */
  kind: string;
  note: string;
  /** Written with "(" after it. */
  call: boolean;
  /**
   * v0.53: where it leads, for a formula to go on after a dot (player, team, cell, card, row:Lanes, list:card);
   * none: a value, where a formula ends.
   */
  leads?: string | null;
  /** v0.53: read through this keyed table (me.Hand through Seats). */
  key?: string | null;
  /** v0.53: a way back to what it belongs to (card.cell). */
  back?: boolean;
}

export interface Completions {
  /** The word being typed: a pick replaces from..to. */
  from: number;
  to: number;
  items: Completion[];
  /** v0.53: why nothing can follow (cards(...) is a number: how many cards...), shown as one line when `items` is empty. */
  why?: string | null;
}

/**
 * v0.50 (n-formula-autocomplete): asks the engine what fits where the caret is, by the same types its checks use
 * (game. its variables, me. a player's, this. a card's, row. the columns...). The last answers are kept per game
 * state, so moving back and forth costs nothing. Unreached engine: nothing is offered.
 */
@Injectable({providedIn: 'root'})
export class FormulaCompleteService {
  private config = inject(ConfigService);
  private missingNames = inject(MissingNameService);
  private handedOut = inject(HandedOutService);
  private kept = new Map<string, Completions>();
  private keptFor = '';

  /** v0.63: in the tutorial only the words that were handed out so far, and nothing about the others ("word:cards"). */
  private handed(found: Completions): Completions {
    const given = this.handedOut.given();
    return given ? {...found, items: found.items.filter(item => given.has('word:' + item.text.toLowerCase())), why: null} : found;
  }

  /** `open`: asked with nothing typed (Ctrl+Space): every word a name may start with there. */
  /** `chance` (v0.61): the box is worked out once, so random(1, 6) may be offered (chanceAt). */
  /** `takes` (v0.57): the box takes one of a list ("sound"): the engine offers its names too. */
  /** `words` (v0.51): what the field's rule gives (moved, changed:player); none of them is not the same as null, outside a rule. */
  async at(text: string, caret: number, table: string | null, locals: string[] | null, open = false,
           words: string[] | null = null, takes: string | null = null, chance = false): Promise<Completions | null> {
    const host = this.missingNames.host;
    if (!host) return null;
    const stamp = this.missingNames.stampOf(host.namesGame());
    if (stamp !== this.keptFor) {
      this.kept.clear();
      this.keptFor = stamp;
    }
    const key = `${takes ?? ''}\u0001${chance ? 'chance' : ''}\u0001${open ? 'open' : ''}\u0001${caret}\u0001${table ?? ''}\u0001${(locals ?? []).join(',')}\u0001${words?.join(',') ?? '-'}\u0001${text}`;
    const kept = this.kept.get(key);
    if (kept) return this.handed(kept);
    try {
      const game = host.game();
      const response = await fetch(`${this.config.baseUrl}/api/names/complete`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({game: withoutPictures(game), text, caret, table: table || null, locals: locals?.length ? locals : null, open, words, takes, chance}),
      });
      if (!response.ok) return null;
      const answer = await response.json();
      const found: Completions = {
        from: Number(answer?.from) || 0, to: Number(answer?.to) || 0,
        items: Array.isArray(answer?.items) ? answer.items.filter((i: any) => typeof i?.text === 'string') : [],
        why: typeof answer?.why === 'string' && answer.why.trim() ? answer.why.trim() : null,
      };
      if (this.kept.size > 300) this.kept.clear();
      this.kept.set(key, found);
      return this.handed(found);
    } catch {
      return null;
    }
  }
}
