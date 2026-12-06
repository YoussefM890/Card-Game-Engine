import {Injectable, inject} from '@angular/core';
import {withoutPictures} from "../../create-game/namespace/classes/card-pictures";
import {ConfigService} from "./config.service";
import {GameTestKindEnum} from "../../create-game/namespace/classes/game-test";

/** A text and how often it came up: times in all games, and in how many games. */
export interface CountItem {
  text: string;
  count: number;
  games: number;
}

export interface RuleStat {
  path: string;
  description?: string | null;
  fired: number;
  games: number;
}

export interface VariableStat {
  name: string;
  lowest?: number | null;
  highest?: number | null;
  averageAtEnd?: number | null;
  endNumbers?: number[] | null;
  endValues: CountItem[];
}

/** One simulated game, around the moment something went wrong: its last log lines and variable values. */
export interface GameExample {
  game: number;
  move: number;
  log: string[];
  variables: string[];
}

export interface TestResult {
  name: string;
  kind: GameTestKindEnum;
  formula: string;
  passed: boolean;
  /** Games where it failed (Always, Never, At the end) or happened (Sometimes); measured games (Measure). */
  games: number;
  error?: string | null;
  example?: GameExample | null;
  values: CountItem[];
  numbers?: number[] | null;
}

/** Mirrors the server's SimulationReport (POST api/simulate). */
export interface SimulationReport {
  gamesAsked: number;
  games: number;
  timedOut: boolean;
  seconds: number;
  finished: number;
  stuck: number;
  hitMoveCap: number;
  crashed: number;
  moves: number[];
  actions: number[];
  endings: CountItem[];
  rules: RuleStat[];
  buttons: CountItem[];
  variables: VariableStat[];
  problems: CountItem[];
  traps: CountItem[];
  cardProblems: number;
  cardProblemExample?: string | null;
  tests: TestResult[];
  examples: GameExample[];
}

export interface SimulateOptions {
  games: number;
  maxMoves: number;
  timeLimit?: number;
}

/** Plays a game many times on the server with random bots (builder Test page). No AI involved. */
@Injectable({providedIn: 'root'})
export class SimulateService {
  private config = inject(ConfigService);

  private abort: AbortController | null = null;

  /** The report, or an Error whose message can be shown as it is. */
  async run(game: any, options: SimulateOptions): Promise<SimulationReport> {
    this.cancel();
    this.abort = new AbortController();
    const query = new URLSearchParams({
      games: String(options.games),
      maxMoves: String(options.maxMoves),
      timeLimit: String(options.timeLimit ?? 60),
    });
    let response: Response;
    try {
      response = await fetch(`${this.config.baseUrl}/api/simulate?${query}`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(withoutPictures(game)), // bots don't look at pictures
        signal: this.abort.signal,
      });
    } catch (e) {
      if ((e as Error)?.name === 'AbortError') throw new Error('Stopped.');
      throw new Error("The server can't be reached. Is it running?");
    } finally {
      this.abort = null;
    }
    if (!response.ok) {
      const body = await response.json().catch(() => null);
      throw new Error(body?.error ?? `The server answered ${response.status}.`);
    }
    return await response.json();
  }

  /** Stops a run in progress (the server stops its games too). */
  cancel() {
    this.abort?.abort();
    this.abort = null;
  }
}
