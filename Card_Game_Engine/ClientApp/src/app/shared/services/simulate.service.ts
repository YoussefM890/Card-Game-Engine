import {Injectable, inject} from '@angular/core';
import {withoutPictures} from "../../create-game/namespace/classes/card-pictures";
import {withoutEmptySteps} from "../../create-game/import-rules/game-json";
import {ConfigService} from "./config.service";
import {GameTestKindEnum} from "../../create-game/namespace/classes/game-test";

/** A text and how often it came up: times in all games, and in how many games. */
export interface CountItem {
  text: string;
  count: number;
  games: number;
}

export interface RuleStat {
  /** Tells a rule from the others; people are shown `number`, the builder's (the same for every row's copy). */
  path: string;
  number: string;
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
  /** v0.41, Vary the options: the options of the games that went wrong (null: options weren't varied). */
  failingOptions?: CountItem[] | null;
  /** Vary the options: how many games each option value was played in ("Mode = Hard"). */
  optionValues?: CountItem[] | null;
  /** v0.58: who won, seat by seat ("Is my game fair?"). */
  wins?: SeatWinsReport | null;
  /** v0.58: how bots that would think ahead decided where several players act at once (null: as their level says). */
  botsNote?: string | null;
}

/** How often one seat (or one side) won, and what an equal chance would give it (percent). */
export interface SeatWins {
  playerId: number;
  name: string;
  won: number;
  percent: number;
  fair: number;
}

/** v0.58: of the finished games that said who won. */
export interface SeatWinsReport {
  games: number;
  notSaid: number;
  draws: number;
  nobody: number;
  seats: SeatWins[];
  teams: SeatWins[];
  /** Percent a seat may be off by chance alone in this many games. */
  chance: number;
  /** In every game all players won or nobody did. */
  together?: boolean;
  verdict: string;
}

export interface SimulateOptions {
  games: number;
  maxMoves: number;
  timeLimit?: number;
  /** v0.41: each game draws its own options, and bots answer questions at random. */
  vary?: boolean;
  /** v0.60: now and then somebody is too slow, so timers end too (as usual: yes). */
  timeRunsOut?: boolean;
  /** v0.58: how well the bots play (a level's key; none: at random). */
  bots?: string;
}

/** Plays a game many times on the server with bots (builder Test page). No AI involved. */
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
      vary: String(!!options.vary),
      ...(options.timeRunsOut === false ? {timeRunsOut: 'false'} : {}),
      ...(options.bots ? {bots: options.bots} : {}),
    });
    let response: Response;
    try {
      response = await fetch(`${this.config.baseUrl}/api/simulate?${query}`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        // Bots don't look at pictures; a step still being set up is left out, as when the game is saved (v0.49)
        body: JSON.stringify(withoutPictures(withoutEmptySteps(game))),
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
