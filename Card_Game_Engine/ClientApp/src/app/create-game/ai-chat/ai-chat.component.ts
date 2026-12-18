import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, OnDestroy, ViewChild, inject} from '@angular/core';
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
import {AiChatService, AiMessage, AiProvider, OWN_AI} from "./ai-chat.service";
import {RequestParts, changesOnly, extractBrief, sameFindings, variantNameIn, wasCut, withoutBrief} from "./ai-context";
import {AiWayService} from "./ai-way.service";
import {CHANGE_FIX_ENDING, WAY_FIX_ENDING, WAY_FIX_LEAD, WAY_LEAD, WayWork, withIds, MAX_FIXES, endsAsking} from "./ai-way";
import {LibraryService} from "../../shared/services/library.service";
import {AiGameService, GameProof} from "./ai-game.service";
import {applyGameToForm, extractJsonBlock, withoutEmptySteps} from "../import-rules/game-json";
import {WhatIfCase, lastJsonBlock, questionsOf, settledRules, whatIfCases} from "./what-if";
import {withoutPictures} from "../namespace/classes/card-pictures";
import {GameVariantsService} from "../../shared/services/game-variants.service";
import {CatalogService, dropDefaultParameters} from "../../shared/services/catalog.service";
import {CheckSeverityEnum, checksForAi, GameCheck, GameCheckService} from "../../shared/services/game-check.service";
import {GameChecksComponent} from "../../shared/components/game-checks/game-checks.component";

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

@Component({
  selector: 'app-ai-chat',
  imports: [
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
  ],
  templateUrl: './ai-chat.component.html',
  styleUrl: './ai-chat.component.scss'
})
export class AiChatComponent implements AfterViewInit, OnDestroy {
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
  private preparing = false;
  added = new Set<AiMessage>();

  draft = '';
  /** AI settings (own API keys) open below the composer. */
  showSettings = false;

  /** The app runs from its source (the owner's own server): a few choices show that players never see. */
  get devServer(): boolean {
    return this.library.canAdd();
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

  ngOnDestroy() {
    clearInterval(this.ticker);
  }

  elapsed(since: number): string {
    const seconds = Math.max(0, Math.floor((Date.now() - since) / 1000));
    return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  }

  readonly askOptions: {value: 'build' | 'light' | 'thorough', label: string}[] = [
    {value: 'build', label: 'Just build it'},
    {value: 'light', label: 'Ask a little'},
    {value: 'thorough', label: 'Ask about every choice'},
  ];

  /** The chosen AI as shown on its chip. */
  choiceLabel(): string {
    if (!this.chat.providers.length) return 'Loading…'; // the server lists its AIs and models slowly the first time
    return this.chat.providers.flatMap(p => this.chat.choicesOf(p)).find(c => c.key === this.chat.choice)?.label ?? 'AI';
  }

  askLabel(): string {
    return this.askOptions.find(o => o.value === this.chat.askMode)?.label ?? 'Questions';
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

  async send(text = this.draft, phase: 'gathering' | 'generating' = 'gathering', parts: RequestParts = {}, described = false,
             display?: string, settled = false) {
    if (!text.trim() || this.chat.busy || this.preparing) return;
    // v0.46: the AI asked about the game's facts or its "what if" cases: this is the answer
    if (this.whatIf && !settled) {
      this.draft = '';
      setTimeout(() => this.autoGrow());
      this.followBottom = true;
      await this.answerWhatIf(text);
      return;
    }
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
      this.fixing = null;
      if (current && before) Object.assign(current, {start: before.start, places: before.places});
      // A game made by hand says nothing about itself: ask once whether the maker wants to describe it
      if (current?.fromBuilder && !current.about && !described && !this.chat.askedToDescribe && !this.chat.messages.length) {
        this.chat.askedToDescribe = true;
        this.toDescribe = {text, phase, parts};
        this.refresh();
        return;
      }
      const way = this.wayMode || !!parts.variant;
      this.wayMode = false;
      // The builder's game is not in the chat: it goes with the request (a game of the chat is found there).
      // For a way to play the game always goes along, with an id on every rule: its changes name them.
      if (current && parts.mistakes === undefined && (current.fromBuilder || way)) {
        const game = this.aiGame.forAi({...current.start, variants: current.file.variants});
        if (game.length > TOO_BIG) {
          this.draft = text;
          this.wayNote = `This game is too big to send to an AI (${Math.round(game.length / 1000)} thousand characters). ` +
            'Switch the chat to "A new game", or change this one by hand.';
          return;
        }
        parts = {...parts, game, about: current.about};
      }
      // v0.46: a new request first goes through the "what if" table (the facts, then the cases); the build comes after
      if (!settled && this.whatIfFits(parts)) {
        this.whatIf = {request: text.trim(), parts: callerParts, game: parts.game ?? this.newestChatGame(), about: parts.about,
          way, step: 'facts', qa: [], facts: null, cases: [], verdicts: null, asked: ''};
        this.preparing = false;
        await this.runWhatIf(text.trim());
        return;
      }
      if (way && !parts.lead) parts = {...parts, lead: WAY_LEAD};
      const sent = this.chat.send(text, () => this.refresh(), phase, parts, display);
      const reply = this.chat.messages[this.chat.messages.length - 1];
      if (current && reply?.role === 'assistant') {
        this.chat.bases.set(reply, {game: current.file, fromBuilder: current.fromBuilder, variantOpen: current.variantOpen});
        if (parts.mistakes === undefined) this.ways.begin(reply, {...current, asked: way, autoFix: this.autoFix && !this.chat.usingOwnAi});
      }
      this.preparing = false;
      await sent;
      if (reply) await this.ways.afterReply(reply, () => this.refresh());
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

  /** The request being gone through before it is built, while the AI's questions wait for the user. */
  private whatIf: {
    request: string, parts: RequestParts, game?: string, about?: string, way: boolean, step: 'facts' | 'settle',
    qa: string[], facts: any, cases: WhatIfCase[], verdicts: any, asked: string,
  } | null = null;

  /** A request that starts something (not a fix, not an answer to the AI's questions) goes through the table first. */
  private whatIfFits(parts: RequestParts): boolean {
    if (this.chat.usingOwnAi || parts.mistakes !== undefined || parts.variant || parts.changes) return false;
    const last = [...this.chat.messages].reverse().find(m => m.role === 'assistant' && !m.whatIf && !m.error);
    return !last || /```json/.test(last.content);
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
    const raw = await this.chat.step(shown, this.whatIfRequest(), () => this.refresh(), run.step);
    if (!raw) {
      this.whatIf = null; // the step failed (its message says why): the next request starts again
      return;
    }
    const data = lastJsonBlock(raw);
    if (run.step === 'facts' && data) run.facts = data;
    if (run.step === 'settle' && data) run.verdicts = data;
    run.asked = questionsOf(raw);
    if (run.asked && /\?/.test(run.asked)) {
      this.refresh();
      return;
    }
    if (run.step === 'facts') {
      run.cases = whatIfCases(run.facts ?? {});
      run.step = 'settle';
      run.asked = '';
      return this.runWhatIf('');
    }
    return this.buildSettled();
  }

  private async answerWhatIf(text: string) {
    const run = this.whatIf!;
    run.qa.push(`Asked:\n${run.asked}\n\nThe user answered:\n${text.trim()}`);
    await this.runWhatIf(text.trim());
  }

  /** Everything is settled: the request is built as usual, carrying the facts and every case's answer. */
  private async buildSettled() {
    const run = this.whatIf!;
    this.whatIf = null;
    const text = `${run.request}\n\n# RULES SETTLED WITH THE USER\n\n${settledRules(run.facts ?? {}, run.cases, run.verdicts)}` +
      (run.qa.length ? `\n\nThe questions and answers:\n\n${run.qa.join('\n\n')}` : '') +
      '\n\nEverything above is settled with the user: build it now, without asking again. Remove or change every part of the ' +
      'current game (rules, permissions, buttons, tests) that the settled rules no longer allow ("noLongerHolds"). If something is still ' +
      'truly open, choose the usual answer. Where a settled case can be checked by a formula (always, never, or at ' +
      'the end of a game), add it to the game\'s tests. End your reply with a short list "Cases I settled myself:" ' +
      '(only what nobody settled above; "none" if nothing).' +
      (run.game ? ' Reply in the form asked for the current game: a way to play is the ```json block with "variantName" and its ' +
        '"changes", a change only its "changes". For a way to play, when writing it whole is clearly easier than ' +
        'changing, the whole game with "variantName" is accepted too: the app works out what differs.' : '');
    this.wayMode = run.way;
    await this.send(text, 'generating', run.parts, true, 'Build it with what we settled.', true);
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
    const own = String(value.description ?? '').trim();
    if (own) return own;
    const name = String(value.name || '').trim().toLowerCase();
    return this.library.games().find(g => g.title.trim().toLowerCase() === name)?.description ?? '';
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
        const shown = await withIds(this.aiGame.engine, this.plain(opened ? withoutEmptySteps(this.variants.shown(form)) : file));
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
        file: {...from.game, ...data, pictures: from.game.pictures}, fromBuilder: true, variantOpen: !!from.variantOpen,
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
    if (message.error) return 'The AI stopped with an error before the way to play was whole.';
    if (message.cut === 'length') return 'The model reached the longest reply it can write before the way to play was whole.';
    if (message.cut === 'broken') return 'The connection to the server broke before the way to play was whole (a server restart does that).';
    if (wasCut(message.content)) return 'The reply ended in the middle of the way to play. The app can\'t tell why: the model\'s length limit, or the AI program stopping early.';
    if (endsAsking(message.content, work)) return 'The AI is asking before it builds: answer it below (Adding a way to play stays on).';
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
        base = await withIds(this.aiGame.engine, base);
      }
      const slug = result.name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'variant';
      let id = slug;
      for (let n = 2; existing.some(v => v.id === id); n++) id = `${slug}-${n}`;
      const added = {id, name: result.name, description: result.description || null, changes: result.changes};
      const file = own ? {...base, variants: [...existing, added], variantsLabel: own.variantsLabel ?? '', baseName: own.baseName ?? ''} : {
        ...result.game,
        pictures: from.game.pictures ?? null,
        description: from.game.description ?? '',
        variants: [added],
        variantsLabel: '',
        baseName: '',
      };
      applyGameToForm(this.signalr.createGameForm, this.fb, file);
      if (!from.fromBuilder) this.myGames.startNew('ai');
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
    this.send(GameCheckService.fixRequest(checks, WAY_FIX_ENDING, this.botFindings(message)), 'generating',
      {variant: this.gameJson(message) ?? undefined, lead: WAY_FIX_LEAD});
  }

  generateNow() {
    this.send('Generate the complete game configuration now, using sensible defaults for anything still open.', 'generating');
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
    // A pasted answer may hold board commands or a finished way to play, like a streamed one
    this.ways.afterReply(message, () => this.refresh());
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

  /**
   * The words of a reply the chat shows: only what the app uses. A reply that holds a game brief starts there:
   * what a model wrote before it (its planning, "wait, let me think about the grid...") is left out, and the JSON
   * block is a card of its own. While the reply is still coming, nothing is shown before the brief (the
   * "working" line with its timer stands in), so the reasoning is never seen even for a moment. A reply with no
   * brief (questions, an answer about the game) shows whole once it is complete.
   */
  displayText(message: AiMessage): string {
    if (message.role === 'user') return message.content;
    let content = message.shown ?? message.content;
    // A way to play or a change is shown as its card and steps: no planning, Cells table or "How to play" around it
    if (message.shown === undefined && message.handoff === undefined && this.isCardReply(message)) {
      if (message.streaming) return '';
      const prose = content.replace(/```[\s\S]*?(```|$)/g, '');
      const settled = prose.search(/(\*\*)?Cases I settled myself/i);
      return settled >= 0 ? prose.slice(settled).trim() : '';
    }
    if (message.shown === undefined || !message.streaming) {
      const brief = content.search(/```brief[ \t]*\r?\n/);
      // Notes before the brief are the AI's own working: dropped, unless they ask the person something
      if (brief > 0 && !/^\s*(\*\*)?\d+[.)].*\?/m.test(content.slice(0, brief))) content = content.slice(brief);
      else if (brief < 0 && message.streaming) return '';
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

  /** Something of the reply is on screen (words, the brief card or the "writing the game" line). */
  showsAnything(message: AiMessage): boolean {
    return !!this.displayText(message) || !!this.brief(message) || this.isWritingGame(message);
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
    return message.role === 'assistant' && !message.streaming && !message.handoff && !this.way(message)
      && (wasCut(message.content) || !!message.cut);
  }

  /**
   * Starts the game again from the brief: the AI gets the brief and what was wrong, not the broken game.
   * For a game that was cut, does not load, or still has the errors a fix round was asked to remove.
   */
  buildAgain(mistakes: string) {
    this.send('Build the game again from the brief.', 'generating', {mistakes});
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
    return !!message.streaming && /```(?:json)?\s*\n\s*\{/.test(message.content) && !extractJsonBlock(message.content);
  }

  gameJson(message: AiMessage): string | null {
    return message.role === 'assistant' && !message.streaming ? extractJsonBlock(message.content) : null;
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
    if (!json || !this.ready) return null;
    // (a hidden round replaces the reply's text and what the app made of it: then it is read again)
    const made0 = this.ways.work(message)?.result ?? null;
    const read = this.analysisOf.get(message);
    let result = read && read.text === message.content && read.made === made0 ? this.analysis.get(message) : undefined;
    if (!result) {
      // A way to play is not a game of the chat: the app makes its game from the changes (AiWayService)
      if (variantNameIn(message.content) !== null) {
        result = {way: true};
      } else if (changesOnly(message.content)) {
        // A change written as changes: the game is what the app made of it (nothing to show until then)
        const work = this.ways.work(message);
        const made = work?.result;
        if (work && !made) return null;
        if (!made) return {error: 'The AI sent only changes, and there is no game here to lay them over. Ask again.'};
        result = made.full
          ? {data: made.full, changed: made.lines, summary: this.summaryOf(made.full)}
          : {error: made.problems.join(' ') || 'The change could not be laid over the game.'};
      } else {
        try {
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
    return changesOnly(message.content) && variantNameIn(message.content) === null && !!this.ways.work(message)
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

  /** Sends the request in front of a reply again. */
  askAgain(message: AiMessage) {
    const asked = this.chat.messages[this.chat.messages.indexOf(message) - 1];
    if (!asked || this.chat.busy) return;
    this.wayMode = !!this.ways.work(message)?.asked;
    this.send(asked.content, 'generating');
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
      if (same) data.pictures ??= base!.game.pictures ?? null;
      else data.description ||= extractBrief(message.content) ?? ''; // an AI game is described by its brief
      // v0.48: what the AI renamed is renamed in the builder first, so the game's other ways to play follow too
      if (same && made?.kind === 'change' && work?.renames?.length) {
        const renamed = await this.variants.renameNames(this.signalr.createGameForm, work.renames);
        if (!renamed.game) throw new Error(renamed.problems.join(' '));
      }
      applyGameToForm(this.signalr.createGameForm, this.fb,
        this.checker.removeDefaultsOnImport ? dropDefaultParameters(data, this.catalog.latest) : data, same);
      if (!same) this.myGames.startNew('ai'); // a new AI game is a new entry in My games
      this.chat.loadedReply = message;
      this.chat.about = 'this';
      this.dialogRef.close('loaded');
    } catch (e: any) {
      this.loadErrors.set(message, e?.message ?? String(e));
    }
  }

  /**
   * What the app found out about a finished game (or way to play) by itself: the checker's findings, then bot
   * games when there is no error. Starts finding out the first time it is asked.
   */
  proofFor(message: AiMessage): GameProof | null {
    const stillWriting = this.chat.busy && this.chat.messages[this.chat.messages.length - 1] === message;
    const data = stillWriting ? null : this.ways.work(message)?.result?.full ?? this.analyze(message)?.data;
    return data ? this.aiGame.proof(data, () => this.refresh()) : null;
  }

  checksFor(message: AiMessage): GameCheck[] | null {
    return this.proofFor(message)?.checks ?? null;
  }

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
    this.send(changed ? GameCheckService.fixRequest(checks, CHANGE_FIX_ENDING, bots) : GameCheckService.fixRequest(checks, undefined, bots), 'generating');
  }

  askToFix(message: AiMessage) {
    const error = this.loadErrors.get(message) ?? this.parseError(message);
    // A way to play that can't be read is not the chat's current game: it goes along to be corrected
    const way = variantNameIn(message.content) !== null;
    if (way) this.fixing = this.ways.work(message);
    const again = changesOnly(message.content) ? 'Please fix it and send it again, whole.' : 'Please fix it and send the complete corrected JSON.';
    this.send(`The app could not load that configuration: ${error}\n${again}`,
      'generating', way ? {variant: this.gameJson(message) ?? undefined, lead: WAY_FIX_LEAD} : {});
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
