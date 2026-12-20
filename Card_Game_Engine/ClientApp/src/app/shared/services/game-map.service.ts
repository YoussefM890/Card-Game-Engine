import {Injectable, inject} from '@angular/core';
import {ConfigService} from './config.service';
import {MissingNameService} from './missing-name.service';
import {withoutPictures} from '../../create-game/namespace/classes/card-pictures';

/** v0.53: a way out of a thing: what is written after its dot and the thing it leads to (a node id). */
export interface GameMapWay {
  word: string;
  to: string;
  note: string;
  /** Written with brackets: find(…), where(…). */
  call: boolean;
  /** Read through a keyed table on its key's thing (me.Hand through Seats): that table. */
  key: string | null;
  /** A way back to what the thing belongs to (card.cell). */
  back: boolean;
}

export interface GameMapValue {
  word: string;
  note: string;
  call: boolean;
}

/** Where a thing is reached from: another thing's way (from, word), or a word a formula starts with (from null). */
export interface GameMapFrom {
  from: string | null;
  word: string;
}

/**
 * v0.53: one thing of the Game map (POST api/names/map): the game, its tables, a player, a side, a cell, a card, a
 * table's row, a table (its rows) or a list. Ids: game, tables, player, team, cell, card, row:Lanes, list:row:Lanes,
 * list:card...
 */
export interface GameMapNode {
  id: string;
  title: string;
  /** game, tables, thing, row, table or list. */
  kind: string;
  ways: GameMapWay[];
  values: GameMapValue[];
  from: GameMapFrom[];
}

/**
 * v0.53 (n-formula-graph): asks the engine for the game's map, drawn from the same names the list as you type uses.
 * The last answer is kept per game state. Unreached engine: null.
 */
@Injectable({providedIn: 'root'})
export class GameMapService {
  private config = inject(ConfigService);
  private names = inject(MissingNameService);
  private kept: { stamp: string, nodes: GameMapNode[] } | null = null;

  async map(): Promise<GameMapNode[] | null> {
    const host = this.names.host;
    if (!host) return null;
    const game = host.game();
    const stamp = this.names.stampOf(game);
    if (this.kept?.stamp === stamp) return this.kept.nodes;
    try {
      const response = await fetch(`${this.config.baseUrl}/api/names/map`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(withoutPictures(game)),
      });
      if (!response.ok) return null;
      const answer = await response.json();
      const nodes: GameMapNode[] = Array.isArray(answer) ? answer.filter((n: any) => typeof n?.id === 'string') : [];
      this.kept = {stamp, nodes};
      return nodes;
    } catch {
      return null;
    }
  }
}
