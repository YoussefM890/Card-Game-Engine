import {Injectable, inject} from '@angular/core';
import {ConfigService} from "../../shared/services/config.service";
import {CheckSeverityEnum, checksForAi, GameCheck, GameCheckService} from "../../shared/services/game-check.service";
import {FormBuilder} from '@angular/forms';
import {gameAsBuilt, parseGameJson, tidyCells} from "../import-rules/game-json";
import {withoutPictures} from "../namespace/classes/card-pictures";
import {DeckFile, shortGame, withDeck, withDeckName} from "./ai-deck";
import {failedTests, WayEngine, whyBotsFailed} from "./ai-way";
import {describeChanges} from "../../shared/services/game-variants.service";

/** How many bot games prove a game in the chat, and how long they may take. */
const PROOF_GAMES = 20;
const PROOF_SECONDS = 20;
const PROOF_MOVES = 2000;
/** How long a proof the server could not give is kept before it is asked for again. */
const RETRY_MS = 10000;

/**
 * What the app found out about a game by itself (no AI): the checker's findings, then, when there is no error,
 * a short run of bot games. `passes` is what "Add a way to play" asks for: no errors, no bot game stuck or
 * crashed, and at least 9 in 10 played to the end.
 */
export interface GameProof {
  checks: GameCheck[] | null;
  /** Bot games played and finished (undefined: not played: the checker found errors, or the run failed). */
  games?: number;
  finished?: number;
  /** Games that got stuck or crashed: the game is broken. */
  broken?: number;
  /** Games still going at the move cap: random bots can play a sound game for very long. */
  long?: number;
  /** Why no bot game was played although the checker found no error. */
  simError?: string;
  /** When bots did not get through: what their games show (rules that never ran, how a game went on). */
  why?: string[];
  /** The game's own tests that the bot games broke (Always, Never, At the end), as lines. */
  tests?: string[];
  /** The server could not be asked (the checker or the bot games): nothing is known about the game. */
  failed?: boolean;
  done: boolean;
  passes: boolean;
}

/**
 * Reads and proves the games of the AI chat (v0.44): a game the AI wrote becomes the game the builder loads
 * (short forms, a ready-made deck by name), a game sent to the AI is written the short way, and each game is
 * checked and played by bots so the chat can say whether it works.
 */
@Injectable({providedIn: 'root'})
export class AiGameService {
  private config = inject(ConfigService);
  private checker = inject(GameCheckService);
  private fb = inject(FormBuilder);

  /** The app's ready-made decks by id (assets/decks), as their files are. */
  private decks: Record<string, DeckFile> = {};
  private loaded?: Promise<void>;
  private proofs = new Map<string, { proof: GameProof, ready: Promise<void>, at: number }>();
  /** The key of each game asked about (writing a whole game out on every look at the chat would be wasteful). */
  private keys = new WeakMap<object, string>();
  private lastProof: Promise<void> = Promise.resolve();

  /** Reads the ready-made decks once. Without them a game that names a deck says so when it is read. */
  load(): Promise<void> {
    this.loaded ??= fetch('assets/decks/index.json', {cache: 'no-cache'})
      .then(r => r.ok ? r.json() : Promise.reject(new Error(String(r.status))))
      .then((list: { id: string, file: string }[]) => Promise.all(list.map(async entry => {
        const response = await fetch('assets/decks/' + entry.file, {cache: 'no-cache'});
        if (response.ok) this.decks[entry.id] = await response.json();
      })))
      .then(() => undefined)
      .catch(() => {
        this.loaded = undefined; // try again the next time the chat opens
      });
    return this.loaded;
  }

  /**
   * The game an AI reply holds, as the builder would hold it once loaded (so the checker, the bots and the
   * comparison with another game see what the builder sees). A way to play keeps its "variantName" and
   * "variantDescription". Throws an Error in plain words.
   */
  read(json: string): any {
    const data = withDeck(parseGameJson(json), this.decks);
    const game = gameAsBuilt(this.fb, data);
    for (const key of ['variantName', 'variantDescription']) if (key in data) game[key] = data[key];
    return game;
  }

  /** A parsed game with the cards of the ready-made deck it names ("deck": "<id>"), if it names one. */
  withDeck(data: any): any {
    return withDeck(data, this.decks);
  }

  /** A game from the builder, comparable with one read here. */
  comparable(game: any): any {
    return tidyCells(game);
  }

  /**
   * A game as it is sent to the AI: no pictures (it can't see them), its variants only by name (a request is
   * about the game itself), a ready-made deck by its name and everything in the guide's short forms.
   */
  forAi(file: any): string {
    const game = {...withoutPictures(file)};
    const ways = (Array.isArray(game.variants) ? game.variants : []).filter((v: any) => v?.name)
      .map((v: any) => v.description ? `${v.name}: ${v.description}` : v.name);
    delete game.variants;
    delete game.variantsLabel;
    delete game.baseName;
    delete game.description; // in words they go in front of the game (# ABOUT THE GAME), once
    delete game.howToPlay;
    const short = shortGame(withDeckName(game, this.decks));
    if (ways.length) short.otherWaysToPlay = ways; // so it doesn't write one that exists
    return JSON.stringify(short);
  }

  /** What is known about a game so far; the first call starts finding out and `changed` is told as it comes in. */
  proof(game: any, changed: () => void): GameProof {
    const plain = withoutPictures(game);
    const key = this.keyOf(game);
    const known = this.proofs.get(key);
    // A proof the server could not give is asked for again, not before a few seconds have passed
    if (known && !(known.proof.failed && Date.now() - known.at > RETRY_MS)) return known.proof;
    const proof: GameProof = {checks: null, done: false, passes: false};
    // One proof after the other: the server plays one run of bot games at a time
    const ready = this.lastProof.then(() => this.prove(plain, proof)).finally(changed);
    this.lastProof = ready.catch(() => undefined);
    this.proofs.set(key, {proof, ready, at: Date.now()});
    return proof;
  }

  private keyOf(game: any): string {
    let key = this.keys.get(game);
    if (key === undefined) this.keys.set(game, key = JSON.stringify(withoutPictures(game)));
    return key;
  }

  /** The same, waited for. */
  async proven(game: any): Promise<GameProof> {
    const proof = this.proof(game, () => undefined);
    await this.proofs.get(this.keyOf(game))!.ready;
    return proof;
  }

  private async prove(game: any, proof: GameProof) {
    proof.checks = await this.checker.check(game);
    proof.failed = proof.checks.some(c => c.message.startsWith(GameCheckService.NOT_CHECKED));
    if (proof.checks.some(c => c.severity === CheckSeverityEnum.Error)) {
      proof.done = true;
      return;
    }
    try {
      const query = new URLSearchParams({
        games: String(PROOF_GAMES), maxMoves: String(PROOF_MOVES), timeLimit: String(PROOF_SECONDS), vary: 'false',
      });
      let response: Response;
      // 409: someone else's bot games are running on the server (the Test page, another chat). They end soon
      for (let tries = 0; ; tries++) {
        response = await fetch(`${this.config.baseUrl}/api/simulate?${query}`, {
          method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(game),
        });
        if (response.status !== 409 || tries >= 12) break;
        await new Promise(resolve => setTimeout(resolve, 2500));
      }
      if (!response.ok) throw new Error((await response.json().catch(() => null))?.error ?? `The server answered ${response.status}.`);
      const report = await response.json();
      proof.games = report.games;
      proof.finished = report.finished;
      proof.broken = (report.stuck ?? 0) + (report.crashed ?? 0);
      proof.long = report.hitMoveCap ?? 0;
      // A game or two that random bots keep going is not a broken game (the Library's Crazy Eights: 2 in 100)
      proof.passes = report.games > 0 && proof.broken === 0 && report.finished >= Math.ceil(report.games * 0.9);
      if (!proof.passes) proof.why = whyBotsFailed(report, game);
      proof.tests = failedTests(report);
    } catch (e: any) {
      proof.simError = e?.message ?? String(e);
      proof.failed = true;
    }
    proof.done = true;
  }

  /**
   * v0.50 (PO finding 21): the game with every formula's names written as the game writes them (an AI may write
   * cost for Cost: the engine reads both, people read one). The game as it was when the server can't be reached.
   */
  async spelled(game: any): Promise<any> {
    try {
      const answer = await this.post('names/spell-game', {game: withoutPictures(game)});
      if (!answer?.changed || !answer.game) return game;
      return {...answer.game, pictures: game.pictures ?? answer.game.pictures};
    } catch {
      return game;
    }
  }

  private async post(path: string, body: any): Promise<any> {
    const response = await fetch(`${this.config.baseUrl}/api/${path}`, {
      method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(body),
    });
    if (!response.ok) throw new Error(`The server answered ${response.status}.`);
    return response.json();
  }

  /** What ai-way.ts needs from the app: the server, and how the app reads and writes a game. */
  readonly engine: WayEngine = {
    post: (path, body) => this.post(path, body),
    forAi: game => this.forAi(game),
    read: json => this.read(json),
    // Read like any game the AI writes: short forms, a deck by name, the builder's own loading step
    asBuilt: game => this.comparable(withoutPictures(gameAsBuilt(this.fb, withDeck(parseGameJson(JSON.stringify(game)), this.decks)))),
    describe: changes => describeChanges(changes).map(l => l.text),
    prove: async game => {
      const proof = await this.proven(game);
      // Nothing is known: that is no finding about the game, and nothing to send back to the AI
      if (proof.failed) throw new Error(proof.simError ?? 'The game could not be checked.');
      // (a "made for you" warning is for the person only, v0.49)
      const of = (severity: CheckSeverityEnum) => checksForAi(proof.checks ?? []).filter(c => c.severity === severity).map(c => c.message);
      const errors = of(CheckSeverityEnum.Error);
      let bots: string[] = [];
      if (!errors.length && !proof.passes) {
        bots = proof.simError ? [`Bots could not play it: ${proof.simError}`]
          : [`Bots finished only ${proof.finished ?? 0} of ${proof.games ?? 0} games.`, ...(proof.why ?? [])];
      }
      return {errors, warnings: of(CheckSeverityEnum.Warning), bots, tests: proof.tests ?? [], tips: of(CheckSeverityEnum.Tip)};
    },
  };
}
