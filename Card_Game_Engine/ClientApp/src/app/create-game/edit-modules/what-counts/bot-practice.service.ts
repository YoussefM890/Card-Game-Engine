import {Injectable, inject} from '@angular/core';
import {ConfigService} from "../../../shared/services/config.service";
import {withoutPictures} from "../../namespace/classes/card-pictures";
import {withoutEmptySteps} from "../../import-rules/game-json";

/** What practice found about one line (mirrors the server's LineFinding). */
export interface LineFinding {
  line: string;
  effect: 'more' | 'less' | 'none' | 'unclear' | 'broken';
  /** How much it counts, from 0 to 1 (the line that counts most). */
  share: number;
  says: string;
}

/** Mirrors the server's WhatCountsFindings: what the bots in a room go by. */
export interface WhatCountsFindings {
  games: number;
  /** Why practice can't tell (none: it can). */
  problem?: string | null;
  lines: LineFinding[];
  /** The cards in hand, which always count too (none: nobody has a hand, or a line says it already). */
  hand?: LineFinding | null;
}

/** v0.58: bots practise a game with several lines of what counts, on the server. */
@Injectable({providedIn: 'root'})
export class BotPracticeService {
  private config = inject(ConfigService);
  private abort: AbortController | null = null;
  /** The last practice and the game it was for, so the page still shows it when opened again. */
  last: { of: string, found: WhatCountsFindings } | null = null;

  /** Which game a practice is for: what bots play by, without what only people see. */
  printOf(game: any): string {
    const {pictures, files, effects, tests, description, howToPlay, safeChecks, ...played} = withoutEmptySteps(game);
    return JSON.stringify(played);
  }

  /** What practice found (null: it was stopped). Throws an Error whose message can be shown. */
  async practise(game: any): Promise<WhatCountsFindings | null> {
    this.stop();
    const abort = this.abort = new AbortController();
    try {
      const response = await this.post('bots/practise', game, abort.signal);
      const body = await response.json().catch(() => null);
      if (!response.ok || !body) throw new Error(body?.error ?? `The server answered ${response.status}.`);
      this.last = {of: this.printOf(game), found: body};
      return body;
    } catch (e) {
      if (abort.signal.aborted) return null;
      throw e instanceof TypeError ? new Error("The server can't be reached. Is it running?") : e;
    } finally {
      if (this.abort === abort) this.abort = null;
    }
  }

  /** Stops a practice in progress (the server stops its games too). */
  stop() {
    this.abort?.abort();
    this.abort = null;
  }

  /** The first thing wrong in each line (null: it works). */
  async problems(game: any): Promise<(string | null)[]> {
    try {
      const response = await this.post('check/what-counts', game);
      return response.ok ? await response.json() : [];
    } catch {
      return [];
    }
  }

  private post(path: string, game: any, signal?: AbortSignal): Promise<Response> {
    return fetch(`${this.config.baseUrl}/api/${path}`, {
      method: 'POST',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify(withoutPictures(withoutEmptySteps(game))),
      signal,
    });
  }
}
