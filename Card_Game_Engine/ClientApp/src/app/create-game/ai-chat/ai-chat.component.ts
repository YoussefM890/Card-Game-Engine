import {mergeFiles} from '../../shared/files/file-rules';
import {AfterViewChecked, AfterViewInit, ChangeDetectorRef, Component, ElementRef, OnDestroy, ViewChild, inject} from '@angular/core';
import {FormBuilder, FormsModule} from "@angular/forms";
import {MatDialogActions, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton, MatMiniFabButton} from "@angular/material/button";
import {DecimalPipe} from "@angular/common";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {MatFormField, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {MarkdownModule} from "ngx-markdown";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {SignalRService} from "../../shared/services/signalr.service";
import {MyGamesService} from "../../shared/services/my-games.service";
import {AppStateService} from "../../shared/services/app-state.service";
import {AiChatService, AiMessage, AiProvider, OWN_AI} from "./ai-chat.service";
import {RequestParts, changesOnly, extractBrief, gameWordsIn, GameWords, hasPersonBlock, holdsGame, newestGameWords, sameFindings, variantNameIn, wasCut, withoutBrief, withoutOpenBlock, wordsForPerson} from "./ai-context";
import {AiWayService} from "./ai-way.service";
import {BOARD_STAYS, CHANGE_FIX_ENDING, WAY_FIX_ENDING, WAY_FIX_LEAD, WAY_LEAD, WayWork, withIds, MAX_FIXES, endsAsking, boardHow} from "./ai-way";
import {LibraryService} from "../../shared/services/library.service";
import {OwnerService} from "../../shared/services/owner.service";
import {AiGameService, GameProof} from "./ai-game.service";
import {applyGameToForm, extractJsonBlock, parseGameJson, withoutEmptySteps} from "../import-rules/game-json";
import {apart} from "../../shared/files/kept-parts";
import {AcceptedBoard, BoardChoice, BoardsMade, MadeBoard, accepted, asAskedFrom, boardAsAsked, boardByHand, boardFile, boardForBuild, boardInWords, boardOnly, editedBoard, freeSquareFor, isLayoutTip, sameBoard} from "./ai-board";
import {BoardCardComponent} from "./board-card.component";
import {TOLD_HEADING, WhatIfRun, lastJsonBlock, questionsOf, settledRules, whatIfCases} from "./what-if";
import {keptPictures, withoutPictures} from "../namespace/classes/picture-settings";
import {GameVariantsService} from "../../shared/services/game-variants.service";
import {CatalogService, dropDefaultParameters} from "../../shared/services/catalog.service";
import {CheckSeverityEnum, checksForAi, GameCheck, GameCheckService} from "../../shared/services/game-check.service";
import {GameChecksComponent} from "../../shared/components/game-checks/game-checks.component";
import {CHAT_IS_SAVED} from "../../shared/keep-words";
import {AnswerThumbsComponent} from "../../shared/components/answer-thumbs/answer-thumbs.component";
import {KeptAnswer} from "../../shared/components/answer-thumbs/kept-answer";
import {aiFormat, codeGames, codeOf, isCodeReply, markCode, unmarkCode} from "./ai-code";
import {CODE_ENDING_CHANGE, CODE_ENDING_WAY, CODE_WAY_LEAD, codeFor, jsonInstead} from "./ai-way";
import {settledForm} from "./ai-way";
import {AiQuestion, SettledQuestion, asksSoon, personWords, plainQuestions, questionsIn, questionsText, settledByReview, shownSettled} from "./ai-questions";
import {AskAnswers, AskBoxComponent} from "./ask-box.component";
import {GameWordsComponent} from "./game-words.component";

interface GameSummary {
  players: number;
  rules: number;
  cards: number;
  triggers: number;
  size: string;
}

/** What a reply's JSON holds: a game (`data`), or another way to play the game it was asked about (`way`). */
interface Analysis {
  summary?: GameSummary;
  data?: any;
  way?: boolean;
  /** For a game made from the AI's changes: what changed, in words. */
  changed?: string[];
  error?: string;
}

/** The game a request is about (see currentGame). */
interface CurrentGame {
  /** The whole file: the game itself with its pictures and variants. */
  file: any;
  fromBuilder: boolean;
  /** A variant is open in the builder: `start` is that variant, `base` the game itself. */
  variantOpen: boolean;
  about?: string;
  start: any;
  base: any;
  places: Record<number, number> | null;
  /** The ways to play the game already has. */
  others?: any[];
}

/** A game longer than this is not sent: no model answers well on it, and most refuse (Rummy 51 is over a million). */
const TOO_BIG = 150_000;
const VARIANT_KEYS = ['variants', 'variantsLabel', 'baseName'];
const AUTO_FIX_OFF = 'cge-ai-auto-fix-off';
/** v0.54: the lines an answer shows while the AI works on a turn the app wrote itself (that turn is never drawn). */
const FIXING = 'Fixing what the checks found…';
const BUILDING = 'Building the game…';

@Component({
  selector: 'app-ai-chat',
  imports: [
    AnswerThumbsComponent,
    AskBoxComponent,
    GameWordsComponent,
    GameChecksComponent,
    FormsModule,
    MatDialogContent,
    MatDialogActions,
    MatButton,
    MatIconButton,
    MatMiniFabButton,
    DecimalPipe,
    MatIcon,
    MatTooltip,
    MatFormField,
    MatLabel,
    MatInput,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
    MarkdownModule,
    DialogHeaderComponent,
    BoardCardComponent,
  ],
  templateUrl: './ai-chat.component.html',
  styleUrl: './ai-chat.component.scss'
})
export class AiChatComponent implements AfterViewChecked, AfterViewInit, OnDestroy {
  chat = inject(AiChatService);
  private dialogRef = inject<MatDialogRef<AiChatComponent>>(MatDialogRef);
  private fb = inject(FormBuilder);
  private signalr = inject(SignalRService);
  private cdr = inject(ChangeDetectorRef);
  private catalog = inject(CatalogService);
  private checker = inject(GameCheckService);
  private myGames = inject(MyGamesService);
  private aiGame = inject(AiGameService);
  private variants = inject(GameVariantsService);
  private ways = inject(AiWayService);
  private library = inject(LibraryService);
  private owner = inject(OwnerService);

  /** The ready-made decks are read: games in the chat can be read (one may name a deck). */
  ready = false;
  /** The builder holds a game the chat can be about. */
  /** Whether the builder holds a game (the chat stays open beside the builder, so this is read as it is now). */
  get builderHasGame(): boolean {
    const value = this.signalr.createGameForm.value;
    return (value.rules?.length ?? 0) > 0 || (value.startingDeck?.length ?? 0) > 0;
  }

  /** The builder's game by name, with the variant that is open: "War, Tall table". */
  get builderName(): string {
    const value = this.signalr.createGameForm.value;
    const id = this.variants.editing();
    const opened = id ? this.variants.list(this.signalr.createGameForm).find(v => v.id === id) : null;
    // ("baseName" is what the game's standard way to play is called, not the game's name)
    return (String(value.name || '').trim() || 'this game') + (opened ? `, ${opened.name}` : '');
  }
  /** The next message asks for another way to play. */
  wayMode = false;
  /** Why "Add a way to play" did not open (the game has to work first). */
  wayNote = '';
  preparing = false;
  added = new Set<AiMessage>();

  draft = '';
  /** AI settings (own API keys) open below the composer. */
  showSettings = false;

  /** The app runs from its source (the owner's own server): a few choices show that players never see. */
  get devServer(): boolean {
    return this.owner.local();
  }

  /**
   * What the app finds wrong in a change or a way to play goes back to the AI by itself, at most twice. Always
   * so for players; on the owner's server it can be switched off, to see what the AI wrote first.
   */
  get autoFix(): boolean {
    return !(this.devServer && localStorage.getItem(AUTO_FIX_OFF) === '1');
  }

  set autoFix(on: boolean) {
    if (on) localStorage.removeItem(AUTO_FIX_OFF); else localStorage.setItem(AUTO_FIX_OFF, '1');
  }
  keyDrafts: Record<string, string> = {};
  /** "Use your own AI": the reply being pasted into each waiting step. */
  pasteDrafts = new Map<AiMessage, string>();
  copied: AiMessage | null = null;
  readonly OWN_AI = OWN_AI;
  private app = inject(AppStateService);
  /** v0.62: the owner switched the AIs off for a while. */
  aiOff = () => !this.app.state().ai && !this.chat.usingOwnAi;
  readonly saved = CHAT_IS_SAVED;
  readonly holdsGame = holdsGame;
  openJson = new Set<AiMessage>();
  loadErrors = new Map<AiMessage, string>();

  examples = [
    'War for 2 players',
    'Blackjack: 1 player against the dealer',
    'A simple memory game with 12 face-down cards',
  ];
  examplesForThis = [
    'Explain how this game works',
    'What could go wrong in these rules?',
  ];

  @ViewChild('scroller') scroller: ElementRef<HTMLElement>;
  @ViewChild('input') input: ElementRef<HTMLTextAreaElement>;

  // Re-render once a second so the "Thinking… m:ss" timer advances.
  private ticker = setInterval(() => {
    if (!this.chat.busy) return;
    this.cdr.detectChanges();
    if (this.followBottom) this.scrollToBottom();
  }, 1000);

  ngAfterViewInit() {
    this.chat.loadProviders().then(() => this.cdr.detectChanges());
    this.library.load();
    this.aiGame.load().then(() => {
      this.ready = true;
      // A chat that starts while the builder holds a game is about that game
      if (this.chat.messages.length === 0) this.chat.about = this.builderHasGame ? 'this' : 'new';
      this.cdr.detectChanges();
    });
    this.scrollToBottom();
    setTimeout(() => this.input?.nativeElement.focus());
  }

  /** v0.63: what stands under an answer once the work is over ("Try again", the thumbs) comes after its last words: the chat follows once more. */
  ngAfterViewChecked() {
    const isWorking = this.chat.busy || this.preparing;
    if (this.wasWorking && !isWorking && this.followBottom) this.scrollToBottom();
    this.wasWorking = isWorking;
  }

  ngOnDestroy() {
    clearInterval(this.ticker);
  }

  elapsed(since: number): string {
    const seconds = Math.max(0, Math.floor((Date.now() - since) / 1000));
    return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  }

  /** The chosen AI as shown on its chip. */
  choiceLabel(): string {
    if (!this.chat.providers.length) return 'Loading…'; // the server lists its AIs and models slowly the first time
    return this.chat.providers.flatMap(p => this.chat.choicesOf(p)).find(c => c.key === this.chat.choice)?.label ?? 'AI';
  }

  pickChoice(key: string) {
    this.chat.setChoice(key);
    this.onChoiceChange();
  }

  /** The box is one line high and grows with the text, up to about five lines (then it scrolls). */
  autoGrow() {
    const el = this.input?.nativeElement;
    if (!el) return;
    el.style.height = 'auto';
    const max = parseFloat(getComputedStyle(el).lineHeight || '22') * 5 + 16;
    el.style.height = Math.min(el.scrollHeight, max) + 'px';
    el.style.overflowY = el.scrollHeight > max ? 'auto' : 'hidden';
  }

  /** @param app v0.54: the app writes this turn itself (never drawn); the line its answer shows while the AI works. */
  async send(text = this.draft, phase: 'gathering' | 'generating' = 'gathering', parts: RequestParts = {}, described = false,
             app?: string, settled = false) {
    if (!text.trim() || this.chat.busy || this.preparing || this.aiOff() && !this.whatIf) return;
    // v0.46: the AI asked about the game's facts or its "what if" cases: this is the answer
    if (this.whatIf && !settled) {
      this.draft = '';
      setTimeout(() => this.autoGrow());
      this.followBottom = true;
      await this.answerWhatIf(text);
      return;
    }
    // v0.54: a new request about a game that is there may change its board; only the build and its fixes keep it
    if (app === undefined && !settled && this.newestGameMessage()) this.chat.fixedBoard = null;
    const callerParts = parts;
    this.preparing = true;
    this.draft = '';
    this.wayNote = '';
    setTimeout(() => this.autoGrow());
    this.followBottom = true;
    try {
      const current = await this.currentGame();
      // A way to play sent back to be corrected was written for the game after its board commands
      const before = parts.variant ? this.fixing : null;
      // (in code the way to play itself is shown and corrected, laid over the same game again)
      const corrects = this.fixing?.format === 'code' && this.fixing.result?.full ? this.fixing : null;
      this.fixing = null;
      if (current && before) Object.assign(current, {start: before.start, places: before.places});
      else if (current && corrects) {
        Object.assign(current, {start: corrects.result!.full, base: corrects.base, places: corrects.places, others: corrects.others});
      }
      // A game made by hand says nothing about itself: ask once whether the maker wants to describe it
      if (current?.fromBuilder && !current.about && !described && !this.chat.askedToDescribe && !this.chat.messages.length) {
        this.chat.askedToDescribe = true;
        this.toDescribe = {text, phase, parts};
        this.refresh();
        return;
      }
      const way = this.wayMode || !!parts.variant || !!corrects;
      this.wayMode = false;
      // The builder's game is not in the chat: it goes with the request (a game of the chat is found there).
      // For a way to play the game always goes along, with an id on every rule: its changes name them.
      // In code it always goes along: a changed game is nowhere in the chat as one piece of code.
      const code = aiFormat() === 'code';
      if (current && parts.mistakes === undefined && (current.fromBuilder || way || code && !this.chat.usingOwnAi)) {
        const game = code ? await codeFor(this.aiGame.engine, current.start, current.file.variants)
          : this.aiGame.forAi({...current.start, variants: current.file.variants});
        if (game.length > TOO_BIG) {
          this.draft = text;
          this.wayNote = `This game is too big to send to an AI (${Math.round(game.length / 1000)} thousand characters). ` +
            'Switch the chat to "A new game", or change this one by hand.';
          return;
        }
        parts = {...parts, game, about: current.about, code};
      }
      // v0.46: a new request first goes through the "what if" table (the facts, then the cases); the build comes after
      // (v0.54: never a turn the app writes itself: a fix, Generate now, Ask again start nothing new, and the table
      // would show its request as the person's own)
      if (!settled && app === undefined && this.whatIfFits(parts)) {
        this.whatIf = {request: text.trim(), parts: callerParts, game: parts.game ?? this.newestChatGame(), about: parts.about,
          way, step: 'facts', qa: [], facts: null, cases: [], verdicts: null, asked: ''};
        this.preparing = false;
        await this.runWhatIf(text.trim());
        return;
      }
      if (way && !parts.lead && !corrects) parts = {...parts, lead: code ? CODE_WAY_LEAD : WAY_LEAD};
      if (code) parts = {...parts, code: true};
      const sent = this.chat.send(text, () => this.refresh(), phase, parts, app);
      const reply = this.chat.messages[this.chat.messages.length - 1];
      if (reply?.role === 'assistant' && code) markCode(reply);
      if (current && reply?.role === 'assistant') {
        this.chat.bases.set(reply, {game: current.file, fromBuilder: current.fromBuilder, variantOpen: current.variantOpen});
        if (parts.mistakes === undefined) this.ways.begin(reply, {...current, asked: way, autoFix: this.autoFix && !this.chat.usingOwnAi});
        const work = this.ways.work(reply);
        if (work && this.chat.fixedBoard && !way) {
          work.boardStays = true;
          work.keptLooks = this.chat.fixedBoard.kept;
        }
        if (work && code) work.format = 'code';
        if (work && corrects) work.corrects = corrects.result;
      }
      this.preparing = false;
      await sent;
      if (reply) await this.takeIn(reply, way);
      // v0.46: the AI answered a way to play with questions (words, with or without a plan): the user's answer goes on with
      // the same way to play, so the switch stays on for it
      if (way && reply && !reply.error && !reply.cut && (!this.way(reply) || endsAsking(reply.content, this.ways.work(reply)))) {
        this.wayMode = true;
        this.refresh();
      }
    } finally {
      this.preparing = false;
    }
  }

  // ---- The "what if" table (v0.46) ----

  /** The request being gone through before it is built (kept by the chat: the panel may be closed meanwhile). */
  get whatIf(): WhatIfRun | null {
    return this.chat.whatIfRun;
  }

  set whatIf(run: WhatIfRun | null) {
    this.chat.whatIfRun = run;
  }

  /** A request that starts something (not a fix, not an answer to the AI's questions) goes through the table first. */
  private whatIfFits(parts: RequestParts): boolean {
    if (this.chat.usingOwnAi || parts.mistakes !== undefined || parts.variant || parts.changes) return false;
    const last = [...this.chat.messages].reverse().find(m => m.role === 'assistant' && !m.whatIf && !m.error);
    return !last || /```(?:json|python)/.test(last.content);
  }

  /** The newest game written in this chat (a change to it says which game it changes). */
  private newestChatGame(): string | undefined {
    const last = [...this.chat.messages].reverse().find(m => m.role === 'assistant' && !m.whatIf && this.gameJson(m));
    return last ? this.gameJson(last) ?? undefined : undefined;
  }

  private whatIfRequest(): string {
    const run = this.whatIf!;
    const parts: string[] = [];
    if (run.about) parts.push(`# ABOUT THE CURRENT GAME\n\n${run.about}`);
    if (run.game) parts.push('# CURRENT GAME\n\n```json\n' + run.game + '\n```');
    parts.push(`# REQUEST\n\n${run.request}`);
    if (run.qa.length) parts.push(`# QUESTIONS AND ANSWERS SO FAR\n\n${run.qa.join('\n\n')}`);
    if (run.reviewed?.length) parts.push(settledByReview(run.reviewed, TOLD_HEADING));
    if (run.step === 'settle') {
      parts.push('# THE FACTS\n\n```json\n' + JSON.stringify(run.facts) + '\n```');
      parts.push(`# THE CASES\n\n${run.cases.map(c => `${c.id}. ${c.case}`).join('\n')}`);
    }
    return parts.join('\n\n');
  }

  /** One step of the table; it stops while its questions wait for the user, else goes on to the next. */
  private async runWhatIf(shown: string) {
    const run = this.whatIf;
    if (!run) return;
    this.chat.droppedByReview = [];
    const raw = await this.chat.step(shown, this.whatIfRequest(), () => this.refresh(), run.step === 'facts' ? 'facts' : 'settle',
      {words: personWords(run.request, run.qa), known: run.facts?.known === true});
    (run.reviewed ??= []).push(...this.chat.droppedByReview);
    if (!raw) return this.stepFailed(run); // its message says why
    const data = lastJsonBlock(raw);
    if (run.step === 'facts' && data) run.facts = data;
    if (run.step === 'settle' && data) run.verdicts = data;
    // v0.54 (round 2): the questions come in a ```questions block; a reply without one is read as before
    const asked = questionsIn(raw);
    run.asked = asked ? questionsText(asked) : plainQuestions(raw) ?? questionsOf(raw);
    // A question from the block stops the step with or without a "?"; only the old reading in words needs one
    if (asked || (run.asked && /\?/.test(run.asked))) {
      // v0.54 (PO's testing round 1): each step stops for questions once at most (a cheap model asked again in
      // every round): what it asks then goes to the build, which asks it only if nothing above settles it
      const stopped = run.stopped ??= [];
      const step = run.step === 'facts' ? 'facts' : 'settle';
      if (!stopped.includes(step)) {
        stopped.push(step);
        this.showSettled();
        this.refresh();
        return;
      }
      (run.dropped ??= []).push(run.asked);
      run.asked = '';
    }
    if (run.step === 'facts') {
      run.cases = whatIfCases(run.facts ?? {});
      run.step = 'settle';
      run.asked = '';
      return this.runWhatIf('');
    }
    return this.toBoard();
  }

  /** A step that failed or was stopped: "Try again" goes on from it, anything typed instead starts a new request. */
  private stepFailed(run: WhatIfRun, change = '') {
    this.chat.failedStep = {reply: this.chat.messages[this.chat.messages.length - 1], run, change};
    if (!run.choice) this.whatIf = null; // (a board that is there still waits)
    this.refresh();
  }

  /** v0.54 (round 2): the box that asks also shows what was taken from the person's rules since the last box. */
  private showSettled() {
    const run = this.whatIf!, box = this.chat.messages[this.chat.messages.length - 1];
    const before = run.shownSettled ??= [];
    if (!box?.questions) return;
    box.settled = shownSettled(run.reviewed ?? []).filter(x => !before.includes(x));
    before.push(...box.settled);
  }

  private async answerWhatIf(text: string) {
    const run = this.whatIf!;
    // The board waits: these words say what to change in it
    if (run.step === 'board') return this.runBoard(text.trim());
    run.qa.push(`Asked:\n${run.asked}\n\nThe user answered:\n${text.trim()}`);
    run.asked = '';
    // v0.54: the answers to the cases go straight out with the build, in one request (no second cases call)
    if (run.step === 'settle') {
      this.showAnswer(text.trim());
      return this.toBoard();
    }
    await this.runWhatIf(text.trim());
  }

  /** v0.54: the person's answer to the cases' questions, as their own turn in the chat (the build carries it). */
  private showAnswer(text: string) {
    this.chat.messages.push({role: 'user', content: text, whatIf: 'settle'});
    this.refresh();
  }

  /**
   * v0.54: "Generate now" while the "what if" questions wait builds at once with what is settled: the questions
   * left go along as not answered (the usual answer), never as the person's answer.
   */
  private async buildNow() {
    const run = this.whatIf!;
    if (run.step === 'board') return this.acceptBoard();
    if (run.asked) run.qa.push(`Asked:\n${run.asked}\n\nNot answered: choose the usual answer.`);
    run.asked = '';
    if (run.step === 'facts') run.cases = whatIfCases(run.facts ?? {});
    await this.toBoard(true);
  }

  // ---- The board, before the build (v0.54) ----

  /**
   * Every new game stops once at its board, because a layout is a matter of taste no rule settles. A game that is
   * there already has its board, and one whose places a side can't describe is laid out by the build as before.
   * @param now "Generate now": the first board is taken without stopping.
   */
  private async toBoard(now = false): Promise<void> {
    const run = this.whatIf!;
    if (run.game || run.way) return this.buildSettled();
    try {
      const known: BoardsMade = await this.aiGame.engine.post('board/make', {facts: run.facts ?? {}, boards: []});
      if (known.skip) return this.buildSettled();
    } catch {
      return this.buildSettled();
    }
    run.step = 'board';
    return this.runBoard('', now);
  }

  /** The AI says where one player's cards lie and the engine makes the board; `change`: the person's words about it. */
  private async runBoard(change: string, now = false): Promise<void> {
    const run = this.whatIf!;
    const parts = [`# REQUEST\n\n${run.request}`];
    if (run.qa.length) parts.push(`# QUESTIONS AND ANSWERS SO FAR\n\n${run.qa.join('\n\n')}`);
    parts.push('# THE FACTS\n\n```json\n' + JSON.stringify(run.facts ?? {}) + '\n```');
    this.sayingBoard = false;
    const before = run.choice, wasEditing = !!before?.editing;
    // What the person made on the Board page is the board now: the change is done on it, and it can be gone back to
    this.keepEdited();
    const base = before?.boards[before.at];
    const shown = run.shown ??= [];
    if (change && base) {
      if (run.wishes?.length) parts.push('# ASKED FOR BEFORE (all of it still holds unless the new words say otherwise)\n\n' +
        run.wishes.map((w, i) => `${i + 1}. ${w}`).join('\n'));
      const others = shown.filter(b => b !== base).slice(-5);
      if (others.length) parts.push(`# BOARDS ALREADY SHOWN (not taken: never send one of these again)\n\n${others.map(boardInWords).join('\n\n')}`);
      parts.push(`# THE BOARD NOW\n\n${boardInWords(base)}` +
        (base.plan ? '\n\nIt was made from:\n\n```board\n' + JSON.stringify([base.plan]) + '\n```' : ''));
      parts.push(`# WHAT THE PERSON WANTS CHANGED\n\n${change}`);
    }
    const step = await this.chat.boardStep(change, parts.join('\n\n'), () => this.refresh(),
      said => this.makeBoards(said, base), before ? 'keep' : 'drop');
    if (this.whatIf !== run) return; // a new conversation was started meanwhile
    if (change && !step.failed) (run.wishes ??= []).push(change);
    if (step.failed) this.stepFailed(run, change);
    if (step.boards) {
      run.choice = step.boards;
      shown.push(...step.boards.boards);
      if (now) return this.acceptBoard();
      // The Board page follows, so it never shows a board that is no longer the one
      if (wasEditing) this.openOnPage('board-changed');
    } else if (before && wasEditing) {
      before.editing = true;
    } else if (!before) {
      // No board could be made: the build lays it out as before. An AI that did not answer says why, and that ends it
      if (!step.failed) return this.buildSettled();
    }
    this.refresh();
  }

  /** The boards an AI's reply describes, made by the engine; one the person already saw is not made again. */
  private async makeBoards(said: any[], base: MadeBoard | undefined): Promise<BoardsMade> {
    const run = this.whatIf!, shown = (run.shown ?? []).map(boardFile);
    const whole = said.some(b => b?.side || b?.middle);
    if (!base || whole && base.plan) {
      const made: BoardsMade = await this.aiGame.engine.post('board/make', {facts: run.facts ?? {}, boards: said, shown});
      return base ? {...made, boards: made.boards.map(b => asAskedFrom(b, base))} : made;
    }
    if (whole) {
      return {boards: [], skip: null, problems: ['This board was changed cell by cell since it was made, and a new "side" would lose that. ' +
        'Send only what changes: "cells", "add", "remove", "rows", "columns", "deck".']};
    }
    const {board, problems, repeated, looks, names} = await this.aiGame.engine.post('board/change', {board: boardFile(base), change: said[0], shown});
    return {boards: board ? [boardAsAsked({board, looks, names}, base)] : [], problems, skip: null, repeated};
  }

  /** The board that would be built on now: the one picked, or what the person made of it on the Board page. */
  finalBoard(): MadeBoard | null {
    const choice = this.whatIf?.choice;
    if (!choice) return null;
    const picked = choice.boards[choice.at], edited = this.boardOnPage();
    if (!edited) return picked;
    if (this.mine?.of !== edited) {
      const made = boardByHand(edited, picked, 'Your board');
      this.mine = {of: edited, board: sameBoard(made, picked) ? picked : made};
    }
    return this.mine.board;
  }

  private mine: { of: AcceptedBoard, board: MadeBoard } | null = null;

  /** Ends the editing by hand; a board that came out of it stays on the card, picked, beside the ones it was made from. */
  private keepEdited() {
    const run = this.whatIf!, choice = run.choice;
    if (!choice?.editing) return;
    const mine = this.finalBoard()!;
    choice.editing = false;
    if (mine === choice.boards[choice.at]) return;
    const own = choice.boards.filter(b => b.name.startsWith('Your board')).length;
    choice.boards = [...choice.boards, own ? {...mine, name: `Your board ${own + 1}`} : mine];
    choice.at = choice.boards.length - 1;
    (run.shown ??= []).push(choice.boards[choice.at]);
  }

  /** A card further up the chat whose board can still be taken: the board step waits, and this is not its newest card. */
  canGoBack(message: AiMessage): boolean {
    return !!message.boards && this.whatIf?.step === 'board' && !!this.whatIf.choice && this.whatIf.choice !== message.boards && !message.boards.accepted;
  }

  /** An earlier board is the one again: it comes as the newest card, so the last card is always the one that counts. */
  goBackTo(message: AiMessage) {
    const run = this.whatIf, said = message.boards;
    if (!run?.choice || !said || this.chat.busy || this.preparing) return;
    const wasEditing = !!run.choice.editing;
    this.keepEdited();
    this.showBoard({boards: [said.boards[said.at]], at: 0, from: 'back'});
    if (wasEditing) this.openOnPage('board-changed');
  }

  private showBoard(boards: BoardChoice) {
    this.chat.messages.push({role: 'assistant', content: '', whatIf: 'board', boards});
    this.whatIf!.choice = boards;
    this.followBottom = true;
    this.refresh();
  }

  /** The hint in the box while a board waits. */
  sayingBoard = false;

  /** "Change it in the chat": the box below is where the change is typed. */
  sayBoardChange() {
    this.sayingBoard = true;
    this.refresh();
    this.input?.nativeElement.focus();
  }

  /** The board card waits for the person. */
  boardWaits(message: AiMessage): boolean {
    return !!message.boards && this.whatIf?.choice === message.boards && !message.boards.accepted;
  }

  /** The game is built on the board shown, or on what the person made of it on the Board page. */
  async acceptBoard() {
    const run = this.whatIf;
    if (!run?.choice || this.chat.busy || this.preparing) return;
    const board = this.finalBoard()!, own = board !== run.choice.boards[run.choice.at];
    // The one thing the build needs from the server comes first: without it the run stays as it is, and its answers with it
    let code: string | undefined;
    run.choice.notStarted = false;
    this.preparing = true;
    this.refresh();
    try {
      code = await this.boardCode(accepted(board));
    } catch {
      run.choice.notStarted = true;
      return;
    } finally {
      this.preparing = false;
      this.refresh();
    }
    if (this.whatIf !== run) return; // a new conversation was started meanwhile
    run.choice.editing = false;
    // The board they made on the Board page goes into the chat as its own card, so it is plain which one is built on
    if (own) this.showBoard({boards: [board], at: 0, from: 'yours'});
    run.choice.accepted = true;
    run.board = accepted(board);
    await this.buildSettled(code);
  }

  /** Opens the board on the Board page, with nothing else in the game yet. */
  editBoard() {
    if (this.whatIf?.choice) this.openOnPage('board');
  }

  private openOnPage(how: 'board' | 'board-changed') {
    const choice = this.whatIf!.choice!;
    applyGameToForm(this.signalr.createGameForm, this.fb, this.aiGame.read(JSON.stringify(boardOnly(choice.boards[choice.at]))));
    this.startNew();
    choice.editing = true;
    this.dialogRef.close(how);
  }

  private pageBoard: { of: string, was: MadeBoard, board: AcceptedBoard } | null = null;

  /** The Board page's board as it is now, compared with the one that was suggested. */
  boardOnPage(): AcceptedBoard | null {
    const choice = this.whatIf?.choice;
    if (!choice?.editing) return null;
    const {width, height, grid, players, startingPosition, board} = this.signalr.createGameForm.getRawValue() as any;
    const was = choice.boards[choice.at];
    const of = JSON.stringify([width, height, grid, players, startingPosition, board]);
    if (this.pageBoard?.of !== of || this.pageBoard.was !== was)
      this.pageBoard = {of, was, board: editedBoard({width, height, grid, players, startingPosition, board}, was)};
    return this.pageBoard.board;
  }

  /** A cell taken off by mistake goes back on the nearest free square (a new row when the board is full). */
  putBack(label: string) {
    const choice = this.whatIf?.choice, now = this.boardOnPage();
    const was = choice?.boards[choice.at];
    const cell = was?.cells.find(c => c.label === label);
    if (!now || !was || !cell) return;
    const form = this.signalr.createGameForm;
    let square = freeSquareFor(label, was, now);
    if (square === null) {
      square = now.width * now.height;
      form.get('height')!.setValue(now.height + 1);
    }
    const {mergeTo, ...said} = was.grid[cell.id];
    form.setControl('grid', this.fb.control({...now.grid, [square]: {...said, id: square}}));
    this.dialogRef.close('board-changed');
  }

  /** "Back to the suggested board": the suggestion counts again; what they made stays on the card to pick. */
  stopEditingBoard() {
    const choice = this.whatIf?.choice;
    if (!choice) return;
    const at = choice.at;
    this.keepEdited();
    choice.at = at;
  }

  /** Replies whose game was put on the accepted board (until then nothing is said about them). */
  private laid = new WeakSet<AiMessage>();

  /** The game the AI wrote goes on the board the person accepted: what it says of the board itself is left out. */
  private async layOnBoard(reply: AiMessage) {
    const board = this.chat.fixedBoard;
    if (!board || isCodeReply(reply)) return; // (code is read over the board: readCodeGame)
    // (a fix written as changes is held to the board where it is laid over the game: ai-way.ts)
    const changes = changesOnly(reply.content) || variantNameIn(reply.content) !== null;
    const json = reply.error || reply.cut || changes ? null : this.gameJson(reply);
    try {
      if (!json) return;
      const {file} = await this.aiGame.engine.post('board/lay', {board, game: parseGameJson(json, board)});
      if (!file) return;
      board.grid = file.grid; // how its cells look now, for a fix that does not repeat it
      reply.content = reply.content.replace(json, () => JSON.stringify(file, null, 2));
    } catch { /* it can't be read: the game card says why */ } finally {
      this.laid.add(reply);
      this.refresh();
    }
  }

  /** The board as lines of code, when the AI writes code (else none). */
  private async boardCode(board: AcceptedBoard): Promise<string | undefined> {
    return aiFormat() === 'code' ? (await this.aiGame.engine.post('board/code', {board}))?.code : undefined;
  }

  /** Everything is settled: the request is built as usual, carrying the facts and every case's answer. */
  private async buildSettled(boardCode?: string) {
    const run = this.whatIf!;
    this.whatIf = null;
    const text = `${run.request}\n\n# RULES SETTLED WITH THE USER\n\n${settledRules(run.facts ?? {}, run.cases, run.verdicts)}` +
      (run.qa.length ? `\n\nThe questions and answers:\n\n${run.qa.join('\n\n')}` : '') +
      (run.dropped?.length ? `\n\nAlso asked, not yet put to the user:\n\n${run.dropped.join('\n\n')}` : '') +
      (run.reviewed?.length ? `\n\n${settledByReview(run.reviewed, TOLD_HEADING)}` : '') +
      '\n\nBuild it now with what is settled above. Remove or change every part of the current game (rules, permissions, ' +
      'buttons, tests) that the settled rules no longer allow ("noLongerHolds"). If something that matters is still open ' +
      'and no answer above settles it, ask only that, with no game block; otherwise build now. Where a settled case can ' +
      'be checked by a formula (always, never, or at ' +
      'the end of a game), add it to the game\'s tests. End your reply with the ```settled block: a short list of the ' +
      'cases you settled yourself (what nobody settled above, and every case under "Follows from a rule the person gave", each with its rule; ' +
      'leave the block out if there is none).' +
      (run.game ? settledForm(aiFormat()) : '') +
      (run.board ? '\n\n' + boardForBuild(run.board, boardCode) : '');
    this.chat.fixedBoard = run.board ?? null;
    this.wayMode = run.way;
    await this.send(text, 'generating', run.parts, true, BUILDING, true);
  }

  // ---- A game without a description ----

  /** The request held back while the maker is asked to describe the game. */
  toDescribe: { text: string, phase: 'gathering' | 'generating', parts: RequestParts } | null = null;
  descriptionDraft = '';

  /** Sends the held request, with the description when one was typed (it is kept in the game). */
  sendDescribed(withIt: boolean) {
    const held = this.toDescribe;
    if (!held) return;
    this.toDescribe = null;
    if (withIt && this.descriptionDraft.trim()) {
      this.signalr.createGameForm.get('description')?.setValue(this.descriptionDraft.trim());
    }
    this.descriptionDraft = '';
    this.send(held.text, held.phase, held.parts, true);
  }

  // ---- The game the chat is about ----

  aboutLabel(): string {
    return this.chat.about === 'this' ? `About: ${this.builderName}` : 'About: a new game';
  }

  private newestGameMessage(): AiMessage | null {
    for (let i = this.chat.messages.length - 1; i >= 0; i--) {
      const found = this.analyze(this.chat.messages[i]);
      if (found?.data) return this.chat.messages[i];
    }
    return null;
  }

  /** Whether there is a game a request can be about. */
  hasCurrentGame(): boolean {
    return (this.chat.about === 'this' && this.builderHasGame) || !!this.newestGameMessage();
  }

  /** In words what the builder's game is: its own description, or the Library's for a Library game. */
  private aboutBuilderGame(): string {
    const value = this.signalr.createGameForm.value;
    const name = String(value.name || '').trim().toLowerCase();
    const own = String(value.description ?? '').trim() || (this.library.games().find(g => g.title.trim().toLowerCase() === name)?.description ?? '');
    const rules = String(value.howToPlay ?? '').trim();
    return [own, rules && `How to play (the \`\`\`play block of this game):\n${rules}`].filter(x => x).join('\n\n');
  }

  /**
   * The game a request is about. From the builder (while the chat is about it and holds no newer game than the
   * one loaded): what is on screen, the game itself or the variant that is open; a way to play is always saved
   * against the game itself. Otherwise the chat's newest game.
   */
  private async currentGame(): Promise<CurrentGame | null> {
    const newest = this.newestGameMessage();
    if (this.chat.about === 'this' && this.builderHasGame && (!newest || newest === this.chat.loadedReply)) {
      const form = this.signalr.createGameForm;
      const file = await this.variants.file(form);
      if (file) {
        const opened = this.variants.opened();
        // (a step still being set up is not sent: file() leaves it out, and so is it here)
        const shown = await withIds(this.aiGame.engine, this.plain(opened ? withoutEmptySteps(this.variants.shown(form)) : apart(form, file).game));
        return {
          file: structuredClone(file), fromBuilder: true, variantOpen: !!opened, about: this.aboutBuilderGame() || undefined,
          start: shown, base: opened ? await withIds(this.aiGame.engine, this.plain(withoutEmptySteps(opened.base))) : shown, places: opened?.places ?? null,
          others: file.variants,
        };
      }
    }
    const data = newest ? this.analyze(newest)?.data : null;
    if (!data) return null;
    const game = await withIds(this.aiGame.engine, this.plain(data));
    // The builder's game with a change the AI wrote, not loaded yet: still that game (its pictures, its ways to play)
    const from = this.chat.bases.get(newest!);
    const work = this.ways.work(newest!);
    if (from?.fromBuilder && work?.result?.kind === 'change') {
      return {
        file: {...from.game, ...data, pictures: keptPictures(from.game.pictures, data.pictures)}, fromBuilder: true, variantOpen: !!from.variantOpen,
        about: work.about, start: game, base: from.variantOpen ? work.base : game,
        places: from.variantOpen ? work.places : null, others: from.game.variants,
      };
    }
    return {file: data, fromBuilder: false, variantOpen: false, start: game, base: game, places: null};
  }

  private plain(game: any): any {
    const copy = {...withoutPictures(game)};
    for (const key of VARIANT_KEYS) delete copy[key];
    return this.aiGame.comparable(copy);
  }

  // ---- Another way to play ----

  /** "Add a way to play": the next message asks for one. Only for a game that works. */
  async toggleWay() {
    this.wayNote = '';
    if (this.wayMode) {
      this.wayMode = false;
      return;
    }
    const current = await this.currentGame();
    if (!current) return;
    this.wayNote = 'Checking that the game works…';
    this.refresh();
    const proof = await this.aiGame.proven(current.base);
    this.wayNote = proof.passes ? '' : `Another way to play can only be added to a game that works. ${this.whyNot(proof)}`;
    this.wayMode = proof.passes;
    this.refresh();
    if (this.wayMode) this.input?.nativeElement.focus();
  }

  whyNot(proof: GameProof): string {
    const errors = (proof.checks ?? []).filter(c => c.severity === CheckSeverityEnum.Error).length;
    if (errors) return `The checker finds ${errors} ${errors === 1 ? 'error' : 'errors'} in it.`;
    if (proof.simError) return `Bots could not play it: ${proof.simError}`;
    return `Bots finished only ${proof.finished ?? 0} of ${proof.games ?? 0} games.`;
  }

  /**
   * The way to play a reply is about, in the making or done: it has a plan, the engine ran commands for it, or
   * its JSON carries "variantName". Null for an ordinary reply.
   */
  way(message: AiMessage): WayWork | null {
    if (message.role !== 'assistant') return null;
    const work = this.ways.work(message);
    if (!work || work.result?.kind === 'change') return null; // a changed game is shown as a game
    return this.ways.plan(message) || work.rounds || work.stage === 'stopped' || work.result
      || variantNameIn(message.content) !== null ? work : null;
  }

  /** The plan's lines, a label in front where there is one ("Players: 5"). */
  planLines(message: AiMessage): { label: string, text: string }[] {
    return this.labelled(this.ways.plan(message));
  }

  /** How far a way to play is: 0 plan, 1 board, 2 changes, 3 checks, 4 done. */
  wayStep(message: AiMessage, work: WayWork): number {
    if (work.stage === 'done') return this.stepsOf(work).length;
    if (work.fixes > 0) return 4; // a fix and the checks of what it gave are one step
    if (work.stage === 'checking') return 3;
    if (work.stage === 'board') return 1;
    if (work.stage === 'changes' || work.stage === 'fixing') return 2;
    // Still the first answer: the plan, then either commands or the changes
    if (/```commands/.test(message.content)) return 1;
    return /```(?:json)?\s*\n\s*\{/.test(withoutBrief(message.content)) ? 2 : 0;
  }

  readonly waySteps = ['Plan', 'Board', 'Changes', 'Checks'];

  /** The steps on the card: a fifth one, "Fix 1 of 2", once the app sends what it found back to the AI. */
  stepsOf(work: WayWork): string[] {
    return work.fixes > 0 ? [...this.waySteps, `Fix ${work.fixes} of ${MAX_FIXES}`] : this.waySteps;
  }

  /** A way to play that is neither being written nor finished: cut off, stopped, or it ended in words. */
  wayUnfinished(message: AiMessage, work: WayWork): boolean {
    return !message.streaming && message.handoff === undefined && !this.chat.busy && work.stage !== 'done' && work.stage !== 'checking';
  }

  whyUnfinished(message: AiMessage, work: WayWork): string {
    if (work.note) return work.note;
    if (message.stopped) return 'You stopped it before the way to play was whole.';
    if (message.error) return 'The AI stopped with an error before the way to play was whole.';
    if (message.cut === 'length') return 'The model reached the longest reply it can write before the way to play was whole.';
    if (message.cut === 'broken') return 'The connection to the server broke before the way to play was whole (a server restart does that).';
    if (wasCut(message.content)) return 'The reply ended in the middle of the way to play. The app can\'t tell why: the model\'s length limit, or the AI program stopping early.';
    if (endsAsking(message.content, work)) return 'The AI is asking before it builds: answer it, and it goes on (Adding a way to play stays on).';
    return 'The AI wrote a plan but not the way to play itself.';
  }

  /** The proof of the game a way to play belongs to (null: there is none). */
  baseProof(message: AiMessage): GameProof | null {
    const work = this.ways.work(message);
    return work ? this.aiGame.proof(work.base, () => this.refresh()) : null;
  }

  /** What the checker finds in a way to play that it does not find in the game itself (null: not known yet). */
  wayChecks(message: AiMessage): GameCheck[] | null {
    const mine = this.proofFor(message)?.checks;
    const base = this.baseProof(message)?.checks;
    if (!mine || !base) return null;
    const known = new Set(sameFindings(base.map(c => c.message), mine.map(c => c.message)));
    return mine.filter(c => !known.has(c.message));
  }

  canAddWay(message: AiMessage): boolean {
    return !!this.baseProof(message)?.passes && !!this.proofFor(message)?.passes && !!this.ways.work(message)?.result?.changes;
  }

  /**
   * The way to play joins its game. The builder's own game stays exactly as it is, with its other ways to play:
   * only the new one is added (the chat's copy of the game is written differently, which the others would
   * take for a change of the game). A game the chat made itself goes into the builder whole.
   */
  async addWay(message: AiMessage) {
    const from = this.chat.bases.get(message);
    const result = this.ways.work(message)?.result;
    if (!from || !result?.changes || !result.game) return;
    try {
      // The builder's game as it is now, when it is still the game the way to play was written for
      const now = from.fromBuilder && this.chat.about === 'this' && this.builderHasGame
        ? await this.variants.file(this.signalr.createGameForm) : null;
      if (now && now.name !== from.game.name) {
        throw new Error(`The builder now holds "${now.name || 'another game'}": this way to play was written for "${from.game.name}". ` +
          'Open that game again to add it.');
      }
      const own = !from.fromBuilder ? null : now ?? from.game;
      const existing: any[] = Array.isArray(own?.variants) ? own.variants : [];
      // The changes name rules, permission lines and tests by number. A game that never had a variant has no
      // numbers yet: it gets the ones the chat's copy got (the server gives the same game the same numbers)
      let base: any = null;
      if (own) {
        base = {...own};
        for (const key of VARIANT_KEYS) delete base[key];
        // (what this version doesn't know of the file has no numbers to get)
        const {game, parts} = apart(this.signalr.createGameForm, base);
        base = {...await withIds(this.aiGame.engine, game), ...parts};
      }
      const slug = result.name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'variant';
      let id = slug;
      for (let n = 2; existing.some(v => v.id === id); n++) id = `${slug}-${n}`;
      const added = {id, name: result.name, description: result.description || null, changes: result.changes};
      const made = this.newestGameMessage();
      const words: GameWords = !own && made ? this.wordsFor(made) : {about: null, rules: null};
      const file = own ? {...base, variants: [...existing, added], variantsLabel: own.variantsLabel ?? '', baseName: own.baseName ?? ''} : {
        ...result.game,
        pictures: from.game.pictures ?? null,
        files: mergeFiles(from.game.files, result.game?.files),
        description: words.about ?? from.game.description ?? '',
        howToPlay: words.rules ?? from.game.howToPlay ?? '',
        variants: [added],
        variantsLabel: '',
        baseName: '',
      };
      applyGameToForm(this.signalr.createGameForm, this.fb, file);
      if (!from.fromBuilder) this.startNew(); else this.myGames.comesFrom(this.chat.number.saved);
      this.chat.loadedReply = this.newestGameMessage();
      this.chat.about = 'this';
      this.added.add(message);
      this.dialogRef.close('loaded');
    } catch (e: any) {
      this.loadErrors.set(message, e?.message ?? String(e));
    }
  }

  /** The way to play being sent back to the AI: its corrected version starts from the same game. */
  private fixing: WayWork | null = null;

  askToFixWay(message: AiMessage, checks: GameCheck[]) {
    this.fixing = this.ways.work(message);
    const code = this.fixing?.format === 'code';
    this.send(GameCheckService.fixRequest(checks,
        this.fixEnding(checks, message, code ? CODE_ENDING_WAY(this.fixing!.result!.name) : WAY_FIX_ENDING), this.botFindings(message)), 'generating',
      code ? {} : {variant: this.gameJson(message) ?? undefined, lead: WAY_FIX_LEAD}, false, FIXING);
  }

  generateNow() {
    if (this.whatIf) {
      if (!this.chat.busy && !this.preparing) void this.buildNow();
      return;
    }
    this.send('Generate the complete game configuration now, using sensible defaults for anything still open.', 'generating', {}, false, BUILDING);
  }

  onKeydown(event: KeyboardEvent) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.send();
    }
  }

  // ---- Use your own AI ----

  copyHandoff(message: AiMessage) {
    if (!message.handoff) return;
    navigator.clipboard?.writeText(message.handoff).then(() => {
      this.copied = message;
      this.refresh();
      setTimeout(() => {
        if (this.copied === message) this.copied = null;
        this.refresh();
      }, 2000);
    });
  }

  /** For chats that refuse a long paste: the same text as a file to attach. */
  downloadHandoff(message: AiMessage) {
    if (!message.handoff) return;
    const url = URL.createObjectURL(new Blob([message.handoff], {type: 'text/markdown'}));
    const link = document.createElement('a');
    link.href = url;
    link.download = 'cge-create-with-ai.md';
    link.click();
    URL.revokeObjectURL(url);
  }

  /** Whether a waiting step is the first of the conversation (it carries the whole guide). */
  isFirstHandoff(message: AiMessage): boolean {
    return this.chat.messages.find(m => m.handoff !== undefined || (m.role === 'assistant' && m.content)) === message;
  }

  submitPaste(message: AiMessage) {
    this.chat.pasteReply(message, this.pasteDrafts.get(message) ?? '');
    this.pasteDrafts.delete(message);
    this.analysis.delete(message);
    this.refresh();
    // A pasted answer may hold a game in code, board commands or a finished way to play, like a streamed one
    void this.takeIn(message).then(() => this.refresh());
  }

  // ---- AI settings ----

  toggleSettings() {
    this.showSettings = !this.showSettings;
    if (this.showSettings) {
      this.keyDrafts = Object.fromEntries(this.chat.keyProviders.map(p => [p.id, this.chat.keyFor(p.id)]));
    }
  }

  saveKey(p: AiProvider) {
    this.chat.setKey(p.id, this.keyDrafts[p.id] ?? '');
    this.keyDrafts[p.id] = this.chat.keyFor(p.id);
  }

  forgetKey(p: AiProvider) {
    this.chat.setKey(p.id, '');
    this.keyDrafts[p.id] = '';
    this.chat.pickUsableChoice();
  }

  /** Picking an AI that needs a key nobody gave yet opens AI settings. */
  onChoiceChange() {
    const provider = this.chat.providers.find(p => this.chat.choicesOf(p).some(c => c.key === this.chat.choice));
    if (provider && !this.chat.usable(provider) && !this.showSettings) this.toggleSettings();
  }

  newConversation() {
    this.chat.reset();
    this.whatIf = null;
    this.openJson.clear();
    this.loadErrors.clear();
    this.analysis.clear();
    this.briefs.clear();
    this.pasteDrafts.clear();
    this.ways.clear();
    this.added.clear();
    this.toDescribe = null;
    this.wayMode = false;
    this.wayNote = '';
    this.chat.about = this.builderHasGame ? 'this' : 'new';
  }

  // ---- The AI's questions as buttons (v0.54, PO's testing round 2) ----

  private askCache = new Map<string, AiQuestion[] | null>();

  /** The questions a finished reply asks (its ```questions block), or null. */
  asks(message: AiMessage): AiQuestion[] | null {
    if (message.role !== 'assistant' || message.streaming || message.error) return null;
    if (message.questions !== undefined) return message.questions;
    if (message.whatIf) return null; // a step's questions show once they were checked (AiChatService.step)
    let found = this.askCache.get(message.content);
    if (found === undefined) this.askCache.set(message.content, found = questionsIn(message.content));
    return found;
  }

  /** The questions wait for the person: the reply is the chat's newest turn. */
  isWaiting(message: AiMessage): boolean {
    return this.chat.messages[this.chat.messages.length - 1] === message && !this.chat.busy;
  }

  /**
   * The answers go as the person's turn. A settled answer they changed goes with them and is settled no more; one
   * opened but left as it was stays taken from their rules.
   */
  onAnswers(sent: AskAnswers) {
    if (this.chat.busy || this.preparing) return;
    if (this.whatIf && sent.changed.length) {
      this.whatIf.asked = questionsText(sent.questions);
      this.whatIf.reviewed = this.whatIf.reviewed?.filter(x => !sent.changed.includes(x));
    }
    void this.send(sent.text);
  }

  /**
   * The words of a reply the chat shows: only what the app uses. A reply that holds a game brief starts there:
   * what a model wrote before it (its planning, "wait, let me think about the grid...") is left out, and the JSON
   * block is a card of its own. While the reply is still coming, nothing is shown before the brief (the
   * "working" line with its timer stands in), so the reasoning is never seen even for a moment. A reply with no
   * brief (questions, an answer about the game) shows whole once it is complete, or as far as it came when it broke
   * off (v0.63).
   */
  displayText(message: AiMessage): string {
    if (message.role === 'user') return message.content;
    const isBroken = !message.streaming && (!!message.error || !!message.cut);
    if (message.whatIf && message.shown !== undefined) return message.shown; // the step is at work: only its line
    // v0.54 (round 2): a reply that asks shows only its questions (buttons): its other words are the AI's thinking
    if (this.asks(message) || (message.streaming && asksSoon(message.content))) return '';
    // A block that could not be read even when asked for again: its questions in words, without the thinking
    const plain = message.streaming ? null : plainQuestions(isBroken ? withoutOpenBlock(message.content) : message.content);
    if (plain) return plain;
    // v0.54: a ```guide block is the AI asking the app for pages: never shown, also while it is coming in
    let content = (message.shown ?? message.content).replace(/```guide[\s\S]*?(```|$)/g, '');
    // A way to play or a change is shown as its card and steps: no planning, Cells table or "How to play" around it
    if (message.shown === undefined && message.handoff === undefined && this.isCardReply(message)) {
      if (message.streaming || isBroken) return '';
      return wordsForPerson(content, ['settled']);
    }
    // v0.54: a reply with a game shows its brief, its game card and the words meant for the person, never the code
    // or the AI going over its own checks
    // (also after a hidden fix round, where `shown` is the answer before it)
    if (holdsGame(content) || hasPersonBlock(content)) return wordsForPerson(content);
    if (message.shown === undefined || !message.streaming) {
      // Still coming in, or stopped: what is there may be the AI thinking, so only its marked words show
      if (message.streaming || message.stopped) return '';
      if (isBroken) content = withoutOpenBlock(content);
      const brief = content.search(/```brief[ \t]*\r?\n/);
      // Notes before the brief are the AI's own working: dropped, unless they ask the person something
      if (brief > 0 && !/^\s*(\*\*)?\d+[.)].*\?/m.test(content.slice(0, brief))) content = content.slice(brief);
    }
    content = withoutBrief(content); // the brief is shown as a card of its own
    const fence = content.search(/```(?:json)?\s*\n\s*\{/);
    if (fence < 0) return content.trim();
    const before = content.slice(0, fence);
    const closing = content.indexOf('```', fence + 3);
    const after = closing >= 0 ? content.slice(closing + 3) : '';
    return (before + after).trim();
  }

  /** A reply whose answer is a way to play or a change of the builder's game (its card says it all). */
  private isCardReply(message: AiMessage): boolean {
    const c = message.content;
    if (/```(?:plan|commands)\b/.test(c) || /"variantName"\s*:|"changes"\s*:/.test(c)) return true;
    return !message.streaming && !!this.way(message);
  }

  /** v0.63: the AI had begun to answer when something went wrong, so what it wrote stays and this stands under it ('': it is no such answer). */
  brokeOff(message: AiMessage): string {
    if (!message.error || message.stopped || message.whatIf || !message.content.trim()) return '';
    return this.showsAnything(message) ? 'The answer broke off here.' : 'The answer broke off before it was whole.';
  }

  /** v0.63: a whole answer with nothing more to come, saved by the server: it can have a thumb. (Where the page says that thumbs are saved.) */
  thumbs(message: AiMessage): KeptAnswer | null {
    if (!message.kept || !this.chat.isSaved || message.streaming || message.error || message.cut) return null;
    const isWorkedOn = (this.chat.busy || this.preparing) && this.chat.messages[this.chat.messages.length - 1] === message;
    return isWorkedOn ? null : message.kept;
  }

  /** Something of the reply is on screen (words, the brief card or the "writing the game" line). */
  showsAnything(message: AiMessage): boolean {
    return !!this.displayText(message) || !!this.brief(message) || !!this.gameWords(message) || this.isWritingGame(message);
  }

  /** What the reply says about its game: what it is, and how to play it (v0.54). */
  gameWords(message: AiMessage): GameWords | null {
    if (message.role !== 'assistant' || message.handoff !== undefined || message.whatIf) return null;
    const text = (message.shown ?? '') + '\n' + message.content;
    let words = this.wordsOf.get(text);
    if (words === undefined) {
      const found = gameWordsIn(text);
      words = found.about || found.rules ? found : null;
      if (!message.streaming) this.wordsOf.set(text, words);
    }
    return words;
  }

  private wordsOf = new Map<string, GameWords | null>();

  /**
   * The words that go with a reply's game: its own, else those of the replies before it (a fix round sends only what
   * it corrects), back to the game last put in the builder.
   */
  private wordsFor(message: AiMessage): GameWords {
    const until = this.chat.messages.indexOf(message);
    const loaded = this.chat.loadedReply && this.chat.loadedReply !== message && this.chat.about === 'this'
      ? this.chat.messages.indexOf(this.chat.loadedReply) : -1;
    return newestGameWords(this.chat.messages.slice(loaded + 1, until + 1).filter(m => m.role === 'assistant').reverse()
      .flatMap(m => [m.content, m.shown ?? '']));
  }

  /** The game brief of a reply, as lines: a label in front ("A turn") and what it says. */
  brief(message: AiMessage): { label: string, text: string }[] | null {
    if (message.role !== 'assistant') return null;
    let lines = this.briefs.get(message.content);
    if (lines === undefined) {
      const text = extractBrief(message.content);
      lines = text ? this.labelled(text) : null;
      if (!message.streaming) this.briefs.set(message.content, lines);
    }
    return lines;
  }

  private labelled(text: string | null): { label: string, text: string }[] {
    return (text ?? '').split('\n').map(l => l.trim()).filter(l => l).map(line => {
      const colon = line.indexOf(':');
      return colon > 0 && colon <= 24
        ? {label: line.slice(0, colon), text: line.slice(colon + 1).trim()}
        : {label: '', text: line};
    });
  }

  private briefs = new Map<string, { label: string, text: string }[] | null>();

  /** A finished reply whose game was never closed: the answer ran into the model's length limit. */
  cutOff(message: AiMessage): boolean {
    return message.role === 'assistant' && !message.streaming && !message.handoff && !message.error && !this.way(message)
      && (wasCut(message.content) || !!message.cut);
  }

  /**
   * Starts the game again from the brief: the AI gets the brief and what was wrong, not the broken game.
   * For a game that was cut, does not load, or still has the errors a fix round was asked to remove.
   */
  buildAgain(mistakes: string) {
    this.send('Build the game again from the brief.', 'generating', {mistakes}, false, 'Building it again from the brief…');
  }

  buildAgainAfterChecks(checks: GameCheck[]) {
    this.buildAgain(checksForAi(checks).filter(c => c.severity !== CheckSeverityEnum.Tip)
      .map(c => `- ${CheckSeverityEnum[c.severity]}: ${c.message}`).join('\n'));
  }

  buildAgainAfterError(message: AiMessage) {
    this.buildAgain(`- The app could not load the game: ${this.loadErrors.get(message) ?? this.parseError(message)}`);
  }

  /** The errors a fix round was asked to remove and that the new game still has. */
  stillThere(message: AiMessage, checks: GameCheck[]): number {
    const at = this.chat.messages.indexOf(message);
    const asked = this.chat.messages[at - 1];
    if (!asked || !asked.content.startsWith(GameCheckService.FIX_INTRO)) return 0;
    const before = this.chat.messages.slice(0, at - 1).reverse().find(m => !!this.proofFor(m)?.checks);
    const errors = (list: GameCheck[]) => list.filter(c => c.severity === CheckSeverityEnum.Error).map(c => c.message);
    return before ? sameFindings(errors(this.proofFor(before)!.checks!), errors(checks)).length : 0;
  }

  /** True while the AI is still writing the JSON block. */
  isWritingGame(message: AiMessage): boolean {
    return !!message.streaming && !message.whatIf && (/```(?:json)?\s*\n\s*\{/.test(message.content) && !extractJsonBlock(message.content)
      || isCodeReply(message) && /```python\s*\n(?![\s\S]*```\s*$)/.test(message.content));
  }

  gameJson(message: AiMessage): string | null {
    // (a question or board step holds facts as JSON, never a game)
    if (message.role !== 'assistant' || message.streaming || message.whatIf) return null;
    if (isCodeReply(message)) { // the game the engine read from the code (a new game, or the changed game)
      const made = this.ways.work(message)?.result;
      return codeGames.get(message) ?? (made?.kind === 'change' && made.full ? JSON.stringify(made.full, null, 2) : null);
    }
    return extractJsonBlock(message.content);
  }

  // ---- The AI writes code, the engine reads it (v0.54) ----

  /** The code of a reply the engine could not read: its card says why and offers the fix. */
  unreadCode(message: AiMessage): string | null {
    return this.loadErrors.get(message) || codeOf(message) !== null && this.parseError(message) ? codeOf(message) : null;
  }

  /** The answer is in, streamed or pasted: a new game in code is read, then the board and a way to play or a change. */
  private async takeIn(reply: AiMessage, way = false) {
    if (isCodeReply(reply) && !this.ways.work(reply)) await this.readCodeGame(reply);
    if (!way) await this.layOnBoard(reply);
    await this.ways.afterReply(reply, () => this.refresh());
  }

  /** A brand-new game written in code: the engine reads it into the game file, or says what is wrong, by line. */
  private async readCodeGame(reply: AiMessage) {
    const code = codeOf(reply);
    if (code === null || reply.error) {
      // A whole game in JSON all the same: read as such
      if (!reply.streaming && !reply.error && !reply.cut && jsonInstead(reply.content)) unmarkCode(reply);
      return;
    }
    try {
      const board = this.chat.fixedBoard;
      const read = board ? await this.aiGame.engine.post('board/lay', {board, code})
        : await this.aiGame.engine.post('code/apply', {game: null, code});
      if (read?.file) codeGames.set(reply, JSON.stringify(read.file, null, 2));
      else this.loadErrors.set(reply, (read?.problems ?? []).map((p: any) => p.text ?? p.message ?? p).join('\n') || 'The code could not be read.');
    } catch (e: any) {
      this.loadErrors.set(reply, e?.message ?? String(e));
    }
    this.analysis.delete(reply);
    this.refresh();
  }

  summary(message: AiMessage): GameSummary | null {
    return this.analyze(message)?.summary ?? null;
  }

  parseError(message: AiMessage): string | null {
    return this.analyze(message)?.error ?? null;
  }

  // Parsing a whole game on every change detection would be wasteful, so results are cached per message.
  private analysis = new Map<AiMessage, Analysis>();
  /** What each cached reading was made from: the reply's text and the result the app had for it then. */
  private analysisOf = new WeakMap<AiMessage, { text: string, made: unknown }>();

  private analyze(message: AiMessage): Analysis | null {
    const json = this.gameJson(message);
    const code = codeOf(message);
    if ((!json && code === null) || !this.ready) return null;
    // (a hidden round replaces the reply's text and what the app made of it: then it is read again)
    const made0 = this.ways.work(message)?.result ?? null;
    const read = this.analysisOf.get(message);
    let result = read && read.text === message.content && read.made === made0 ? this.analysis.get(message) : undefined;
    if (!result) {
      // A way to play is not a game of the chat: the app makes its game from the changes (AiWayService)
      if (variantNameIn(message.content) !== null) {
        result = {way: true};
      } else if (changesOnly(message.content) || code !== null && !!this.ways.work(message)) {
        // A change written as changes: the game is what the app made of it (nothing to show until then)
        const work = this.ways.work(message);
        const made = work?.result;
        if (work && !made) return null;
        if (!made) return {error: 'The AI sent only changes, and there is no game here to lay them over. Ask again.'};
        result = made.full
          ? {data: made.full, changed: made.lines, summary: this.summaryOf(made.full)}
          : {error: made.problems.join(' ') || 'The change could not be laid over the game.'};
      } else {
        if (!json && !this.loadErrors.get(message)) return null; // the engine is still reading the code
        try {
          if (!json) throw new Error(this.loadErrors.get(message));
          const data = this.aiGame.read(json);
          result = {data, summary: this.summaryOf(data)};
        } catch (e: any) {
          result = {error: e?.message ?? String(e)};
        }
      }
      this.analysis.set(message, result);
      this.analysisOf.set(message, {text: message.content, made: made0});
    }
    return result;
  }

  private summaryOf(data: any): GameSummary {
    return {
      players: data.players.length,
      rules: data.rules.length,
      cards: data.startingDeck.length,
      triggers: data.manualTriggers.length,
      size: `${data.width}×${data.height}`,
    };
  }

  /** A change written as changes that the app is still laying over the game. */
  pendingChange(message: AiMessage): boolean {
    return (changesOnly(message.content) && variantNameIn(message.content) === null || codeOf(message) !== null) && !!this.ways.work(message)
      && !this.ways.work(message)!.result;
  }

  /** What the AI changed in the builder's game, in words (null for a whole game). */
  changedLines(message: AiMessage): string[] | null {
    return this.analyze(message)?.changed ?? null;
  }

  /** Whether a reply is about the game in the builder (then there is no brief to build again from). */
  aboutBuilderGameReply(message: AiMessage): boolean {
    return !!this.chat.bases.get(message)?.fromBuilder;
  }

  /** The chat's newest reply failed or was stopped, and what it answers can be asked again (a way to play has its own button). */
  canTryAgain(message: AiMessage): boolean {
    const at = this.chat.messages.length - 1;
    return !!message.error && !this.chat.busy && !this.preparing && this.chat.messages[at] === message && !this.way(message) &&
      (this.chat.failedStep?.reply === message || !message.whatIf && this.chat.messages[at - 1]?.role === 'user');
  }

  /** A step before the build goes on from where it failed; anything else is asked again as it was. */
  tryAgain(message: AiMessage) {
    const held = this.chat.failedStep;
    if (held?.reply !== message) return this.askAgain(message);
    this.chat.failedStep = null;
    this.whatIf = held.run;
    // (the change to the board is drawn again with its answer)
    this.chat.messages.splice(-(held.change ? 2 : 1));
    if (held.run.step === 'board') void this.runBoard(held.change);
    else void this.runWhatIf('');
  }

  /** A finished reply with nothing in it the chat can show (only thinking, or a game block nobody can find): never an empty bubble. */
  nothingToShow(message: AiMessage): boolean {
    return message.role === 'assistant' && !message.streaming && !message.error && message.handoff === undefined && !message.boards &&
      !this.chat.busy && !this.preparing && !this.asks(message) && !this.displayText(message) && !this.brief(message) && !this.gameWords(message) &&
      !this.cutOff(message) && !this.way(message) && !this.gameJson(message)
      && codeOf(message) === null;
  }

  /** Sends the request in front of a reply again. */
  askAgain(message: AiMessage) {
    const asked = this.chat.messages[this.chat.messages.indexOf(message) - 1];
    if (!asked || this.chat.busy) return;
    this.wayMode = !!this.ways.work(message)?.asked;
    // (the request in front is already in the chat: no second bubble of it)
    this.send(asked.content, 'generating', {}, false, '');
  }

  toggleJson(message: AiMessage) {
    this.openJson.has(message) ? this.openJson.delete(message) : this.openJson.add(message);
  }

  async loadGame(message: AiMessage) {
    const json = this.gameJson(message);
    if (!json) return;
    try {
      // A change written as changes: the game the app made of it. Otherwise the game as the AI wrote it
      const work = this.ways.work(message);
      const made = work?.result;
      const data = await this.aiGame.spelled(made?.kind === 'change' && made.full ? structuredClone(made.full) : this.aiGame.read(json));
      // A changed version of what is on screen in the builder (the game itself, or the variant that is open):
      // it keeps what the AI was never sent (its pictures) and the game's other ways to play stay as they are
      const base = this.chat.bases.get(message);
      const same = this.chat.about === 'this' && !!base?.fromBuilder;
      const words = this.wordsFor(message);
      if (same) {
        data.pictures = keptPictures(base!.game.pictures, data.pictures);
        data.files = mergeFiles(base!.game.files, data.files);
      } else data.description = words.about || data.description || (extractBrief(message.content) ?? '');
      // v0.54: what the AI says about the game goes with it; a change that left them alone keeps the game's
      if (same && words.about) data.description = words.about;
      if (words.rules) data.howToPlay = words.rules;
      // v0.48: what the AI renamed is renamed in the builder first, so the game's other ways to play follow too
      if (same && made?.kind === 'change' && work?.renames?.length) {
        const renamed = await this.variants.renameNames(this.signalr.createGameForm, work.renames);
        if (!renamed.game) throw new Error(renamed.problems.join(' '));
      }
      // v0.55: this is the whole game, so no values on the cards means that they were taken off
      if (same && made?.kind === 'change') data.cardShows ??= [];
      if (same && made?.kind === 'change') data.effects ??= {}; // v0.59: and no effects of its own that they are gone
      // v0.54: the board moves of the AI's commands too, so the game's other ways to play keep their cells in step
      if (same && made?.kind === 'change') {
        for (const board of work?.boards ?? []) {
          const moved = await this.variants.moveCells(this.signalr.createGameForm, board.moves, board.width, board.height);
          if (!moved?.game) throw new Error((moved?.problems ?? []).join(' ') || 'The board could not be changed.');
        }
      }
      applyGameToForm(this.signalr.createGameForm, this.fb,
        this.checker.removeDefaultsOnImport ? dropDefaultParameters(data, this.catalog.latest) : data, same);
      // v0.54, code: a change that moved the board's cells moved the game's other ways to play with it (the engine
      // laid it over the whole file): those are kept (a way to play open in the builder is not the whole file)
      if (same && !base?.variantOpen && made?.kind === 'change' && work?.format === 'code' && Array.isArray(made.file?.variants)
        && (work.start?.width !== made.full?.width || work.start?.height !== made.full?.height || JSON.stringify(work.start?.grid) !== JSON.stringify(made.full?.grid)))
        this.signalr.createGameForm.get('variants')?.setValue(made.file.variants);
      if (!same) this.startNew(); else this.myGames.comesFrom(this.chat.number.saved);
      this.chat.loadedReply = message;
      this.chat.about = 'this';
      this.dialogRef.close('loaded');
    } catch (e: any) {
      this.loadErrors.set(message, e?.message ?? String(e));
    }
  }

  /** A new AI game is a new entry in My games. */
  private startNew() {
    this.myGames.startNew('ai');
    this.myGames.comesFrom(this.chat.number.saved);
  }

  /**
   * What the app found out about a finished game (or way to play) by itself: the checker's findings, then bot
   * games when there is no error. Starts finding out the first time it is asked.
   */
  proofFor(message: AiMessage): GameProof | null {
    const stillWriting = this.chat.busy && this.chat.messages[this.chat.messages.length - 1] === message;
    const toLay = !!this.chat.fixedBoard && message === this.newestGameMessage() && !this.laid.has(message) && !isCodeReply(message);
    const data = stillWriting || toLay ? null : this.ways.work(message)?.result?.full ?? this.analyze(message)?.data;
    return data ? this.aiGame.proof(data, () => this.refresh()) : null;
  }

  checksFor(message: AiMessage): GameCheck[] | null {
    const checks = this.proofFor(message)?.checks ?? null;
    if (!checks) return null;
    // v0.54: nothing is said about the layout of a board the person accepted (kept: the template needs the same list each time)
    if (this.chat.fixedBoard && message === this.newestGameMessage() && !this.withoutLayout.has(checks)) {
      this.withoutLayout.set(checks, checks.filter(c => !isLayoutTip(c.message)));
    }
    return this.withoutLayout.get(checks) ?? checks;
  }

  /** What the checker said about a game on an accepted board, and what is shown of it. */
  private readonly withoutLayout = new WeakMap<GameCheck[], GameCheck[]>();

  /** "Bots played 20 games: all finished", or what went wrong. Empty while nothing is known. */
  botLine(proof: GameProof | null): string {
    if (!proof?.done || !proof.checks || proof.checks.some(c => c.severity === CheckSeverityEnum.Error)) return '';
    if (proof.simError) return `Bots could not play it: ${proof.simError}`;
    if (proof.passes) {
      return proof.long ? `Bots played ${proof.games} games: ${proof.finished} to the end, ${proof.long} still going after 2000 moves.`
        : `Bots played ${proof.games} games to the end.`;
    }
    return `Bots finished only ${proof.finished} of ${proof.games} games` +
      (proof.broken ? ` (${proof.broken} got stuck or crashed)` : '') + '. Load it and open Test, Simulate to see why.';
  }

  /** What the bot games showed when they did not get through (rules that never ran, how a game went on). */
  botWhy(proof: GameProof | null): string[] {
    return proof?.done ? [...(proof.passes ? [] : proof.why ?? []), ...(proof.tests ?? [])] : [];
  }

  /** Bot games that did not get through, as lines for the AI (empty: they did, or the checker found errors). */
  botFindings(message: AiMessage): string[] {
    const proof = this.proofFor(message);
    if (!proof?.done || proof.simError || proof.games === undefined) return [];
    // The game's own tests: the ones the game itself passes (a way to play is held against its game)
    const plain = (s: string) => s.replace(/\d+/g, '#');
    const failing = new Set((this.baseProof(message)?.tests ?? []).map(plain));
    const tests = (proof.tests ?? []).filter(t => !failing.has(plain(t)));
    return [...(proof.passes ? [] : [`Bots finished only ${proof.finished ?? 0} of ${proof.games} games.`, ...(proof.why ?? [])]), ...tests];
  }

  /** Whether the findings include anything worth sending back to the AI. */
  hasProblems(checks: GameCheck[]): boolean {
    return checks.some(c => c.severity !== CheckSeverityEnum.Tip);
  }

  /** Sends the findings back so the AI corrects the game (only when the user asks). */
  askToFixChecks(checks: GameCheck[], message?: AiMessage) {
    const changed = !!message && this.ways.work(message)?.result?.kind === 'change';
    const bots = message ? this.botFindings(message) : [];
    // v0.54: on a board the person accepted, nothing is said about its layout
    const boardStays = !!this.chat.fixedBoard && message === this.newestGameMessage();
    if (boardStays) checks = checks.filter(c => !isLayoutTip(c.message));
    this.send(GameCheckService.fixRequest(checks, this.fixEnding(checks, message,
        aiFormat() === 'code' ? CODE_ENDING_CHANGE : changed ? CHANGE_FIX_ENDING : GameCheckService.FIX_ENDING) +
        (boardStays ? '\n' + BOARD_STAYS : ''), bots),
      'generating', {}, false, FIXING);
  }

  /** v0.54: a fix request's ending, with how to resize the board (in the AI's form) when the board tip is among the findings. */
  private fixEnding(checks: GameCheck[], message: AiMessage | undefined, ending: string): string {
    const how = boardHow(checks.map(c => c.message), aiFormat() === 'code').trim();
    return how ? `${how}\n${ending}` : ending;
  }

  askToFix(message: AiMessage) {
    const error = this.loadErrors.get(message) ?? this.parseError(message);
    // A way to play that can't be read is not the chat's current game: it goes along to be corrected
    const way = variantNameIn(message.content) !== null;
    if (way) this.fixing = this.ways.work(message);
    const again = aiFormat() === 'code' && !way ? 'Please fix it and send the corrected code, whole, as one ```python block.'
      : changesOnly(message.content) ? 'Please fix it and send it again, whole.' : 'Please fix it and send the complete corrected JSON.';
    this.send(`The app could not load that configuration: ${error}\n${again}`,
      'generating', way ? {variant: this.gameJson(message) ?? undefined, lead: WAY_FIX_LEAD} : {}, false, 'Fixing what kept it from loading…');
  }

  copyJson(message: AiMessage) {
    const json = this.gameJson(message);
    if (json) navigator.clipboard?.writeText(json);
  }

  copyText(text: string) {
    navigator.clipboard?.writeText(text);
  }

  // Follow new text only while the user is at the bottom; scrolling up to read stops following,
  // scrolling back down (or sending a message) resumes it.
  // Only a move UP counts as the user leaving the bottom: content growing below (late markdown
  // rendering) changes the distance to the bottom but never moves scrollTop up.
  private followBottom = true;
  private wasWorking = false;
  private lastScrollTop = 0;

  onScroll() {
    const el = this.scroller?.nativeElement;
    if (!el) return;
    if (el.scrollTop < this.lastScrollTop - 2) this.followBottom = false;
    if (el.scrollHeight - el.scrollTop - el.clientHeight < 60) this.followBottom = true;
    this.lastScrollTop = el.scrollTop;
  }

  private refresh() {
    this.cdr.detectChanges();
    if (this.followBottom) this.scrollToBottom();
  }

  private scrollToBottom() {
    // The empty chat starts at its top: on a short screen its heading must not be scrolled away
    if (this.chat.messages.length === 0 && !this.toDescribe) return;
    const el = this.scroller?.nativeElement;
    if (!el) return;
    el.scrollTop = el.scrollHeight;
    this.lastScrollTop = el.scrollTop;
  }
}
