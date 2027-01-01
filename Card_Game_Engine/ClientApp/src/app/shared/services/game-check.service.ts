import {CardShowView, ShownValue} from "../card-values/model";
import {Injectable, inject} from '@angular/core';
import {withoutPictures} from "../../create-game/namespace/classes/card-pictures";
import {ConfigService} from "./config.service";

/** Mirrors the backend's CheckSeverityEnum. */
export enum CheckSeverityEnum {
  Error = 0,
  Warning = 1,
  Tip = 2,
}

/** One finding about a game setup (from POST api/check). */
export interface GameCheck {
  severity: CheckSeverityEnum;
  message: string;
  /** v0.49: where it is (a JSON pointer of the thing or the field, "/rules/2/actions/0/parameters/1/value"). */
  at?: string | null;
  /**
   * v0.49: "approve" on a "made for you" warning (only the person can approve it: never sent to the AI). v0.63: "shuffle" on a
   * deck nobody shuffles: the Deck page makes the rule (edit-deck/not-shuffled.component.ts).
   */
  fix?: 'approve' | 'shuffle' | null;
  /** v0.53: one of the checker's suspicions (a loop that may not end...): the person may mark it as safe. */
  markable?: boolean;
  /** v0.53: marked as safe in the game: shown apart and not counted. */
  safe?: boolean;
}

/** v0.49: the checks the AI may be told about: one the person fixes (a "made for you" warning) is for them only. */
export function checksForAi<T extends { fix?: string | null, safe?: boolean }>(checks: T[]): T[] {
  // v0.53: nor one the person marked as safe
  return checks.filter(check => check.fix !== 'approve' && !check.safe);
}

/** Mirrors the backend CardValuesResult (POST api/check/card-values). */
export interface CardValuesResult {
  variables: { id: number, name: string }[];
  /**
   * One row per deck card, in deck order (index = deck position); values by variable id, as players read them;
   * pinned = ids of the values typed by hand.
   */
  cards: { index: number, name: string, rank: number, suit: number, values: Record<number, string>, pinned: number[] }[];
  problems: string[];
}

/** Mirrors the backend CardShowsResult (POST api/check/card-shows): per deck card its values, and why a formula fails. */
export interface CardShowsResult {
  cards: ShownValue[][];
  /** Per deck card, the ids of its values that are not shown at the start (cards has them all the same). */
  hidden: number[][];
  values: CardShowView[];
  problems: Record<number, string>;
}

const CLEANUP_KEY = 'cge.import.removeDefaults';

/**
 * Checks game setups against the engine's fixed rules on the server (no AI involved), and remembers the
 * user's import preference.
 */
@Injectable({providedIn: 'root'})
export class GameCheckService {
  private config = inject(ConfigService);


  /**
   * Whether importing removes parameters that only repeat their default. Off by default so an import
   * is loaded exactly as written; the user can switch it on in the Import dialog.
   */
  get removeDefaultsOnImport(): boolean {
    return localStorage.getItem(CLEANUP_KEY) === 'true';
  }

  set removeDefaultsOnImport(value: boolean) {
    localStorage.setItem(CLEANUP_KEY, String(value));
  }

  /** The checker's findings for a game (worst first). Network problems come back as one error. */
  async check(game: any): Promise<GameCheck[]> {
    try {
      const response = await fetch(`${this.apiBase}/check`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(withoutPictures(game)),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      return await response.json();
    } catch (e: any) {
      return [{severity: CheckSeverityEnum.Error, message: `${GameCheckService.NOT_CHECKED}: ${e?.message ?? e}`}];
    }
  }

  /**
   * What each of the game's own functions answers, worked out from its formula by the engine, in the order given:
   * the type in words ("yes/no", "a list of cards"), null where it can't tell, the first thing wrong in its formula,
   * and the same for each part worked out first. Network problems: an empty list.
   */
  async functionAnswers(game: any): Promise<{
    name: string, answer: string | null, problem?: string | null, inputs?: (string | null)[],
    parts?: { answer: string | null, problem?: string | null, nameProblem?: string | null }[],
  }[]> {
    try {
      const response = await fetch(`${this.apiBase}/check/function-answers`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(game),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      return await response.json();
    } catch {
      return [];
    }
  }

  /**
   * Every deck card with the value of each card variable, worked out by the server (the builder's
   * "Show values" table). Network problems come back as a problem.
   */
  async cardValues(game: any): Promise<CardValuesResult> {
    try {
      const response = await fetch(`${this.apiBase}/check/card-values`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(game),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      return await response.json();
    } catch (e: any) {
      return {variables: [], cards: [], problems: [`The card values could not be worked out: ${e?.message ?? e}`]};
    }
  }

  /** v0.55: what each deck card would show on its face, worked out by the engine (null: it could not be asked). */
  async cardShows(game: any): Promise<CardShowsResult | null> {
    try {
      const response = await fetch(`${this.apiBase}/check/card-shows`, {
        method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(withoutPictures(game)),
      });
      return response.ok ? await response.json() : null;
    } catch {
      return null;
    }
  }

  /** The findings as a message asking the AI to fix them. */
  /** How a fix request starts (the chat tells by it that a fix round was asked). */
  /** How the one finding starts when the server could not be asked (it says nothing about the game). */
  static readonly NOT_CHECKED = 'The game could not be checked';

  static readonly FIX_INTRO = "The app's game checker found these problems:";

  /** Asked at the end of every fix request: a model that reasons in its reply writes the game several times and runs out of room. */
  static readonly ANSWER_ONCE = 'Work it out silently: no reasoning, no drafts, no "let me check". ' +
    'Reply with at most five short lines saying what you changed, then the game block exactly once.';

  /** How a request to fix a whole game ends. */
  static readonly FIX_ENDING = 'Please fix them (ignore any that are intended for this game) and send the complete corrected game. ' +
    'Answer with the fix. Ask only when a problem cannot be fixed without a rule the user never gave: then the ' +
    'question alone, with no game block; a check that says to ignore it if intended is never asked back.';

  static fixRequest(checks: GameCheck[], ending = GameCheckService.FIX_ENDING,
                    more: string[] = []): string {
    const told = checksForAi(checks);
    const lines = told
      .filter(c => c.severity !== CheckSeverityEnum.Tip)
      .concat(told.filter(c => c.severity === CheckSeverityEnum.Tip))
      .map(c => `- ${CheckSeverityEnum[c.severity]}: ${c.message}`)
      .concat(more.map(line => `- ${line}`)); // what else the app found (bot games that did not end)
    return `${GameCheckService.FIX_INTRO}\n${lines.join('\n')}\n${ending}\n${GameCheckService.ANSWER_ONCE}`;
  }

  private get apiBase(): string {
    // Same origin: the backend serves the app, and the dev server (ng serve, any port) forwards /api to it.
    const baseUrl = this.config.baseUrl;
    return `${baseUrl}/api`;
  }
}
