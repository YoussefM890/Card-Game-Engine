import {AiQuestion, PersonWords, QUESTIONS_AGAIN, SettledQuestion, brokenQuestions, plainQuestions, questionsIn, questionsText, reviewRequest, reviewedQuestions, withoutQuestions} from "./ai-questions";
import {Injectable, NgZone, effect, inject} from '@angular/core';
import {AppStateService} from "../../shared/services/app-state.service";
import {ConfigService} from "../../shared/services/config.service";
import {ChatNumber} from "./chat-number";
import {RequestParts, requestFor} from "./ai-context";
import {lastJsonBlock, questionsOf} from "./what-if";
import {AcceptedBoard, BoardChoice, BoardsMade, boardsIn} from "./ai-board";
import type {WhatIfRun} from "./what-if";
import {aiFormat} from "./ai-code";
import {KeptAnswer} from "../../shared/components/answer-thumbs/kept-answer";

export type AiRole = 'user' | 'assistant';

/** An AI backend offered by the server (GET /api/ai/providers), default first. */
export interface AiProvider {
  id: string;
  label: string;
  /** Calls a paid API with a key: the user can bring their own (AI settings). */
  takesUserKey?: boolean;
  /** The server has its own key for it. */
  hasServerKey?: boolean;
  /** Models the user can pick (one marked isDefault); empty when the provider has one fixed model. */
  models: AiModel[];
}

export interface AiModel {
  id: string;
  label: string;
  isDefault: boolean;
}

/** One entry of the chat's AI list: a provider, or one model of a provider. */
export interface AiChoice {
  key: string;
  provider: string;
  model?: string;
  label: string;
}

export interface AiMessage {
  role: AiRole;
  content: string;
  error?: string;
  streaming?: boolean;
  /** When the model started thinking (no text yet); used to show a live timer. */
  thinkingSince?: number;
  /** When the AI began working on this reply (kept over hidden fix rounds); shown as a small timer while it works. */
  workingSince?: number;
  /**
   * "Use your own AI": the text to copy into the user's own chat. The message waits for the reply to be
   * pasted back (then it becomes a normal reply: questions, game card, checker).
   */
  handoff?: string;
  /**
   * Why the reply is not whole, when the app knows: the model reached its longest reply ('length'), or the
   * connection to the server broke ('broken').
   */
  cut?: 'length' | 'broken';
  /** What the AI answered in the hidden rounds before this text (a way to play in the making), oldest first. */
  rounds?: string[];
  /** The words the chat keeps showing while the AI corrects its work in hidden rounds: its answer before the first fix. */
  shown?: string;
  /**
   * v0.46, the "what if" table: a step before the build (the facts, then the cases). Only its questions are shown
   * (`content`); the whole answer with its JSON is `raw`. These turns are never sent with a later request.
   */
  whatIf?: 'facts' | 'settle' | 'board';
  /** v0.54: the boards to choose from before the game is built (drawn as a card). */
  boards?: BoardChoice;
  raw?: string;
  /**
   * v0.54 (PO's testing round 1): a user turn the app wrote itself (Fix it, Generate now, the build after the "what
   * if" table...). It is never drawn: the chat shows what the person typed and what the AI answers them. The AI gets
   * it as any turn.
   */
  app?: boolean;
  /** The person pressed Stop (`error` says so): nothing more is done with what had come in. */
  stopped?: boolean;
  /** v0.54: the AI kept asking for guide pages instead of answering (its block is never shown; `error` says so). */
  guideStuck?: boolean;
  /** v0.54 (round 2): a "what if" step's questions, read from its ```questions block (shown as buttons). */
  questions?: AiQuestion[] | null;
  /** v0.54 (round 2): answers taken from the person's rules, shown under theirs before they send ("Change"). */
  settled?: SettledQuestion[];
  /** v0.63: the server has saved this answer: it can have a thumb. */
  kept?: KeptAnswer;
}

/** The choice that has no server AI: the user copies the prompt into their own chat and pastes the reply. */
export const OWN_AI = 'own';
const KEYS_STORAGE = 'cge.aiKeys';
const CHOICE_STORAGE = 'cge.aiChoice';
const PROVIDERS_STORAGE = 'cge.aiProviders';

/**
 * Holds the AI game-design conversation (kept while the app is open, so closing the
 * dialog doesn't lose it) and streams replies from the backend's /api/ai/chat endpoint.
 */
@Injectable({providedIn: 'root'})
export class AiChatService {
  private config = inject(ConfigService);
  private zone = inject(NgZone);
  private app = inject(AppStateService);

  messages: AiMessage[] = [];
  providers: AiProvider[] = [];
  /** Key of the selected AiChoice (provider, or provider + model). */
  choice = '';
  /**
   * How much the AI asks before building: "build" (just do it), "light" (only big gaps) or "thorough"
   * (ask about every design choice). Can be changed mid-chat; it applies from the next message.
   */
  busy = false;
  /**
   * What the chat is about (v0.44): the game open in the builder ("this": requests carry it and change it) or a
   * new game described from nothing.
   */
  about: 'this' | 'new' = 'new';
  /**
   * v0.54: the request being gone through before its game is built. Kept here, not in the panel, so closing the panel
   * (a phone has no room for it beside the Board page) loses no question and no board.
   */
  whatIfRun: WhatIfRun | null = null;
  /** A step before the build that failed or was stopped, kept for "Try again": its reply, and what was asked of the board. */
  failedStep: { reply: AiMessage, run: WhatIfRun, change: string } | null = null;
  /** v0.54: the board the person accepted: the game being built, and its fixes, are put on it. */
  fixedBoard: AcceptedBoard | null = null;
  /** The reply whose game was loaded into the builder last: from then on the builder's game is the current one. */
  loadedReply: AiMessage | null = null;
  /** The game each reply was asked about (what a way to play in that reply is added to). */
  bases = new Map<AiMessage, { game: any, fromBuilder: boolean, variantOpen?: boolean }>();
  /** The maker was asked once in this chat to describe a game that says nothing about itself. */
  askedToDescribe = false;
  /**
   * v0.50 (n-ai-guide-on-demand): the guide sections the AI asked for in this chat (it gets the core of the guide and
   * a table of contents; the server adds those the game plainly uses). Kept for every later request of the chat.
   */
  guideSections = new Set<string>();
  /** The text the last request carried (the server adds a section it plainly uses: GuideSections.Needed). */
  private lastSent = '';
  /** v0.54 (round 2): the messages of the last request, for asking for an unreadable questions block again. */
  private lastSentList: { role: string, content: string }[] = [];
  /** v0.54 (round 2): the questions the review dropped in this request's "what if" steps (the chat reads and clears it). */
  droppedByReview: SettledQuestion[] = [];
  /** "Use your own AI" has sent its instructions in this conversation (later steps only carry new text). */
  private ownStarted = false;
  private abort?: AbortController;
  /** v0.62: what this chat is saved under for the owner of the app, and the person's message that was told last. */
  readonly number = new ChatNumber();
  private told: AiMessage | null = null;
  private providersLoaded?: Promise<void>;

  constructor() {
    effect(() => this.number.sees(this.app.state().savesChats));
    // The last list the server gave and the last pick are kept, so the chip is right at once on the next visit
    // (the server takes seconds to list its models); the fresh list replaces it when it arrives.
    try {
      const list: AiProvider[] = JSON.parse(localStorage.getItem(PROVIDERS_STORAGE) ?? '[]');
      if (Array.isArray(list) && list.length) {
        this.providers = [...list, {id: OWN_AI, label: 'Use your own AI (copy & paste)', models: []}];
        this.pickUsableChoice();
      }
    } catch { /* no cached list */ }
  }

  /** Picks an AI and remembers it for the next visit. */
  setChoice(key: string) {
    this.choice = key;
    try { localStorage.setItem(CHOICE_STORAGE, key); } catch { /* storage full or blocked */ }
  }

  private get apiBase(): string {
    // Same origin: the backend serves the app, and the dev server (ng serve, any port) forwards /api to it.
    const baseUrl = this.config.baseUrl;
    return `${baseUrl}/api/ai`;
  }

  /** The choices of one provider: one per model, or the provider itself when it has no model list. */
  choicesOf(p: AiProvider): AiChoice[] {
    return p.models?.length
      ? p.models.map(m => ({key: `${p.id}::${m.id}`, provider: p.id, model: m.id, label: m.label}))
      : [{key: p.id, provider: p.id, label: p.label}];
  }

  /** The user's own API keys by provider id, kept in this browser only. */
  private get keys(): Record<string, string> {
    try {
      return JSON.parse(localStorage.getItem(KEYS_STORAGE) ?? '{}');
    } catch {
      return {};
    }
  }

  keyFor(providerId: string): string {
    return this.keys[providerId] ?? '';
  }

  setKey(providerId: string, key: string) {
    const keys = this.keys;
    if (key.trim()) keys[providerId] = key.trim(); else delete keys[providerId];
    localStorage.setItem(KEYS_STORAGE, JSON.stringify(keys));
  }

  /** Whether a provider can answer right now: a local tool, or a paid API with the server's or the user's key. */
  usable(p: AiProvider): boolean {
    return p.id === OWN_AI || !p.takesUserKey || !!p.hasServerKey || !!this.keyFor(p.id);
  }

  get usingOwnAi(): boolean {
    return this.selected?.provider === OWN_AI;
  }

  /** Providers that take the user's key, for AI settings. */
  get keyProviders(): AiProvider[] {
    return this.providers.filter(p => p.takesUserKey);
  }

  private get selected(): AiChoice | undefined {
    return this.providers.flatMap(p => this.choicesOf(p)).find(c => c.key === this.choice);
  }

  /** Loads the server's provider list once and selects the default (first provider, its default model). */
  loadProviders(): Promise<void> {
    this.providersLoaded ??= fetch(`${this.apiBase}/providers`)
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: AiProvider[]) => this.zone.run(() => {
        this.providers = [...list, {id: OWN_AI, label: 'Use your own AI (copy & paste)', models: []}];
        try { localStorage.setItem(PROVIDERS_STORAGE, JSON.stringify(list)); } catch { /* storage full or blocked */ }
        this.pickUsableChoice();
      }))
      .catch(() => {
        this.providersLoaded = undefined; // try again next time the chat opens
      });
    return this.providersLoaded;
  }

  /**
   * Keeps the choice if it can answer; otherwise the one remembered from last time if it is still offered and can
   * answer; otherwise the first provider that can (at worst, Use your own AI).
   */
  pickUsableChoice() {
    const usableKey = (key: string | null) => {
      const found = key ? this.providers.map(p => ({p, c: this.choicesOf(p).find(c => c.key === key)})).find(x => x.c) : undefined;
      return found && this.usable(found.p) ? key : null;
    };
    if (usableKey(this.choice)) return;
    const remembered = usableKey(localStorage.getItem(CHOICE_STORAGE));
    if (remembered) { this.choice = remembered; return; }
    const current = this.providers.find(p => p.id === this.selected?.provider);
    if (current && this.usable(current)) return;
    const first = this.providers.find(p => this.usable(p))!;
    const model = first.models?.find(m => m.isDefault) ?? first.models?.[0];
    this.choice = model ? `${first.id}::${model.id}` : first.id;
  }

  /** v0.62: this chat is saved (or will be with its first message), so the page says it. */
  get isSaved(): boolean {
    return !this.usingOwnAi && this.number.saves(this.app.state().savesChats);
  }

  reset() {
    this.stop();
    this.messages = [];
    this.number.anew();
    this.told = null;
    this.ownStarted = false;
    this.whatIfRun = null;
    this.failedStep = null;
    this.fixedBoard = null;
    this.loadedReply = null;
    this.bases.clear();
    this.askedToDescribe = false;
    this.guideSections.clear();
  }

  /** "Use your own AI": the user pasted their AI's reply into a waiting step. */
  pasteReply(message: AiMessage, text: string) {
    if (!text.trim()) return;
    message.content = text.trim();
    message.handoff = undefined;
  }

  /**
   * "Use your own AI": the text to copy for a new user message. The first one carries everything the built-in
   * chat would send (instructions, guide, catalog, the conversation so far); later ones only the new text, since
   * the user's chat already has the rest.
   */
  private async handoffText(text: string, history: { role: string, content: string }[], parts: RequestParts): Promise<string> {
    // The user's own chat remembers what was said, but never saw the builder's game or a way to play to correct
    text = parts.game || parts.variant || parts.done
      ? requestFor([{role: 'user', content: text}], {...parts, game: parts.game ?? ''})[0].content
      : (parts.lead ? parts.lead + '\n\n' : '') + text.trim();
    if (this.ownStarted) return text.trim();
    const prompt = await this.fetchPrompt();
    const earlier = history.slice(0, -1)
      .map(m => `${m.role === 'user' ? 'Me' : 'You (earlier)'}: ${m.content}`).join('\n\n');
    this.ownStarted = true;
    return `${prompt}\n\n---\n\n# THE CONVERSATION\n\nYou are now talking with me, the user, in a plain chat (not inside the app). ` +
      `Follow the instructions above exactly as if you were the built-in assistant. When you build the game, put the ` +
      (aiFormat() === 'code' ? `complete game as code in one \`\`\`python block: I will paste your reply back into the app.`
        : `complete configuration in one \`\`\`json block: I will paste your reply back into the app.`) +
      (earlier ? `\n\nWhat we said so far:\n\n${earlier}` : '') +
      `\n\nMy message:\n\n${text.trim()}`;
  }

  /** The built-in chat's full instructions (GET /api/ai/prompt). */
  fetchPrompt(): Promise<string> {
    return fetch(`${this.apiBase}/prompt?format=${aiFormat()}`)
      .then(r => r.ok ? r.text() : Promise.reject(new Error(`${r.status} ${r.statusText}`)));
  }

  stop() {
    this.abort?.abort();
  }

  /**
   * Sends a user message and streams the assistant's reply into a new message.
   * `onUpdate` is called after every chunk so the view can scroll/refresh.
   * The AI is sent the least that says everything (ai-context.ts), not the whole chat.
   * @param parts What the request carries besides the chat (ai-context.ts): the builder's game, mistakes to avoid.
   */
  /**
   * @param app v0.54: the turn is the app's own (never drawn); the text is the line its answer shows while the AI
   * works ("Fixing what the checks found…"; empty: none). Undefined: the person's own turn.
   */
  async send(text: string, onUpdate: () => void, phase: 'gathering' | 'generating' = 'gathering', parts: RequestParts = {}, app?: string) {
    if (this.busy || !text.trim()) return;
    this.busy = true;

    this.messages.push(app === undefined ? {role: 'user', content: text.trim()} : {role: 'user', content: text.trim(), app: true});
    const reply: AiMessage = {role: 'assistant', content: '', streaming: true, workingSince: Date.now(), shown: app || undefined};
    this.messages.push(reply);
    onUpdate();
    await this.stream(reply, text, onUpdate, phase, parts);
    await this.readGuide(reply, text, onUpdate, phase, parts);
    await this.repairQuestions(reply, onUpdate, phase, parts);
    if (app && reply.shown === app) this.zone.run(() => {
      reply.shown = undefined;
      onUpdate();
    });
  }

  /**
   * v0.50: a reply that only asks for guide sections (a ```guide block, no game) is not shown: the sections are
   * added to the chat's and the same request goes again, at most twice (a model that keeps asking gets on with it).
   * So does a game written with what a section it never had explains (row.Hand with no tables section: cheap models
   * build at once rather than ask), since it was written without the rules for it.
   */
  private async readGuide(reply: AiMessage, text: string, onUpdate: () => void, phase: 'gathering' | 'generating',
                          parts: RequestParts) {
    let again = false;
    for (let round = 0; round < 2; round++) {
      if (reply.error || reply.cut || reply.handoff !== undefined) return;
      const had = new Set([...this.guideSections, ...guideUsed(this.lastSent)]);
      const game = /```json/.test(reply.content);
      const wanted = game ? guideUsed(reply.content, true) : guideAsked(reply.content);
      const asked = wanted.filter(key => !had.has(key));
      // v0.54 (PO's testing round 1): asked for pages it already has (it did not find them): one more round saying where
      const stale = !game && !asked.length && wanted.length > 0 && !again;
      if (!asked.length && !stale) break;
      if (stale) again = true;
      asked.forEach(key => this.guideSections.add(key));
      const names = (asked.length ? asked : wanted).join(', ');
      const note = `The guide sections you asked for (${names}) are at the end of your instructions, under ` +
        `"# Guide sections you asked for". Don't ask for them again: answer the request now.`;
      this.busy = true;
      this.zone.run(() => {
        reply.shown ??= 'Reading the guide…';
        reply.content = '';
        reply.streaming = true;
        reply.thinkingSince = undefined;
        onUpdate();
      });
      await this.stream(reply, text, onUpdate, phase, parts, undefined, note);
      this.zone.run(() => {
        if (reply.shown === 'Reading the guide…') reply.shown = undefined;
        onUpdate();
      });
    }
    // Still only a guide block: the block is never shown, a plain line is (with Ask again)
    if (!reply.error && !reply.cut && reply.handoff === undefined && guideAsked(reply.content).length && !/```(?:json|python)/.test(reply.content))
      this.zone.run(() => {
        reply.error = 'The AI kept asking for guide pages instead of answering. Ask again, or pick another AI.';
        reply.guideStuck = true;
        reply.content = '';
        onUpdate();
      });
  }

  /**
   * A hidden round (v0.44, a way to play in the making): the same request goes to the AI again with what the
   * engine did since (`parts.game`, `parts.done`), and the answer replaces the reply's text. The chat gets no
   * new message: to the player it is one request and one answer.
   */
  async continueReply(reply: AiMessage, onUpdate: () => void, parts: RequestParts, quiet = false) {
    const at = this.messages.indexOf(reply);
    const asked = this.messages[at - 1];
    if (this.busy || at < 1 || asked?.role !== 'user') return;
    this.busy = true;
    (reply.rounds ??= []).push(reply.content);
    if (quiet) reply.shown ??= reply.content;
    reply.content = '';
    reply.cut = undefined;
    reply.streaming = true;
    reply.thinkingSince = undefined;
    reply.workingSince ??= Date.now();
    onUpdate();
    await this.stream(reply, asked.content, onUpdate, 'generating', parts);
    await this.readGuide(reply, asked.content, onUpdate, 'generating', parts);
    await this.repairQuestions(reply, onUpdate, 'generating', parts);
  }

  /**
   * v0.54 (round 2, Fable's review): a ```questions block that cannot be read is asked for again once, in a turn
   * the app writes and never draws (the reply would otherwise show whole, thinking included). Still unreadable:
   * the questions show as plain words, without what came before the block. Returns the first reply when it was
   * asked again (a "what if" step keeps its facts block from it).
   */
  private async repairQuestions(reply: AiMessage, onUpdate: () => void, phase: 'gathering' | 'generating' | 'facts' | 'settle' | 'review' | 'board',
                                parts: RequestParts): Promise<string | null> {
    if (reply.error || reply.handoff !== undefined || !brokenQuestions(reply.content)) return null;
    const first = reply.content;
    const messages = [...this.lastSentList, {role: 'assistant', content: first}, {role: 'user', content: QUESTIONS_AGAIN}];
    this.busy = true;
    this.zone.run(() => {
      reply.content = '';
      reply.cut = undefined;
      reply.streaming = true;
      reply.thinkingSince = undefined;
      onUpdate();
    });
    await this.stream(reply, QUESTIONS_AGAIN, onUpdate, phase, parts, messages);
    this.zone.run(() => {
      if (!reply.error && !questionsIn(reply.content)) {
        const plain = plainQuestions(reply.content) ?? plainQuestions(first);
        if (plain) reply.content = plain;
      }
      onUpdate();
    });
    return first;
  }

  /**
   * v0.46: one step of the "what if" table. `shown` is what the user typed (or a line saying what happens), `request`
   * the whole message the AI gets; the server answers with the step's own short instructions (no guide). Only the
   * reply's questions are shown; returns the whole reply ('' when it failed).
   */
  async step(shown: string, request: string, onUpdate: () => void, step: 'facts' | 'settle', person: PersonWords): Promise<string> {
    if (this.busy) return '';
    this.busy = true;
    if (shown) this.messages.push({role: 'user', content: shown, whatIf: step});
    const reply: AiMessage = {role: 'assistant', content: '', streaming: true, whatIf: step, workingSince: Date.now(),
      shown: step === 'facts' ? 'Reading the rules…' : 'Going through what could happen…'};
    this.messages.push(reply);
    onUpdate();
    await this.stream(reply, request, onUpdate, step, {}, [{role: 'user', content: request}]);
    this.cutIsError(reply);
    const first = await this.repairQuestions(reply, onUpdate, step, {});
    // A block sent again holds only the questions: the step's ```json block (facts, verdicts) is the first reply's
    const facts = first && !/```json/.test(reply.content) ? (first.match(/```json\s*\n[\s\S]*?```/g) ?? []).at(-1) : undefined;
    let raw = reply.error ? '' : facts ? `${reply.content}\n\n${facts}` : reply.content;
    raw = await this.reviewQuestions(reply, request, raw, onUpdate, person);
    this.zone.run(() => {
      reply.raw = raw;
      const asked = reply.error ? null : questionsIn(raw);
      reply.questions = asked;
      reply.content = reply.error ? '' : asked ? questionsText(asked) : plainQuestions(raw) ?? questionsOf(raw);
      reply.shown = undefined;
      // No questions this round: nothing to show (an empty bubble stayed in the chat)
      if (!reply.error && !reply.content.trim()) this.messages.splice(this.messages.indexOf(reply), 1);
      onUpdate();
    });
    return raw;
  }

  /** A step's reply that is not whole says nothing the next step can use. */
  private cutIsError(reply: AiMessage) {
    if (!reply.cut || reply.error) return;
    reply.error = reply.cut === 'broken' ? 'The connection to the server broke before the answer was whole.'
      : 'The model reached the longest reply it can write before the answer was whole.';
    reply.cut = undefined;
  }

  /**
   * v0.54: the board step. The AI describes one player's side (assets/whatif/board.md), `make` has the engine make the
   * board from it; what it could not make goes back to the AI once, unseen. The boards show as a card.
   * @param shown What the person typed (a change to the board), '' when nothing.
   * @param ifNone What stays in the chat when no board could be made: a line saying so, or nothing.
   */
  async boardStep(shown: string, request: string, onUpdate: () => void, make: (boards: any[]) => Promise<BoardsMade>,
                  ifNone: 'keep' | 'drop'): Promise<{ boards?: BoardChoice, failed?: boolean }> {
    if (this.busy) return {failed: true};
    this.busy = true;
    if (shown) this.messages.push({role: 'user', content: shown, whatIf: 'board'});
    const reply: AiMessage = {role: 'assistant', content: '', streaming: true, whatIf: 'board', workingSince: Date.now(),
      shown: 'Laying out the board…'};
    this.messages.push(reply);
    onUpdate();
    const messages = [{role: 'user', content: request}];
    let made: BoardsMade | null = null, problem = '';
    for (let round = 0; round < 2 && !made?.boards.length; round++) {
      if (round) this.zone.run(() => {
        this.busy = true;
        reply.content = '';
        reply.streaming = true;
        reply.thinkingSince = undefined;
        onUpdate();
      });
      await this.stream(reply, request, onUpdate, 'board', {}, messages);
      this.cutIsError(reply);
      if (reply.error) break;
      const read = boardsIn(reply.content);
      try {
        made = read ? await make(read) : null;
        problem = !read ? 'The ```board block could not be read as JSON.' : made!.problems.join('\n');
      } catch (e: any) {
        reply.error = `The board could not be made: ${e?.message ?? e}`;
        break;
      }
      messages.push({role: 'assistant', content: reply.content}, {role: 'user',
        content: `${made?.repeated ? 'The app did not show that board' : 'The app could not make that board'}:\n${problem}\n\nSend the \`\`\`board block again, corrected.`});
    }
    const boards: BoardChoice | undefined = made?.boards.length ? {boards: made.boards, at: 0} : undefined;
    this.zone.run(() => {
      reply.raw = reply.content;
      reply.shown = undefined;
      reply.boards = boards;
      const none = made?.repeated
        ? 'The AI only came back with a board you already saw, so it is not shown again. Say the change in other words, or edit ' +
          'the board yourself. To take an earlier board, use the button on its card.'
        : 'The AI\'s answer could not be made into a board, so the board above stays. Say the change in other words, or edit the ' +
          'board yourself.';
      reply.content = boards || reply.error || ifNone === 'drop' ? '' : none;
      if (!reply.error && !boards && ifNone === 'drop') this.messages.splice(this.messages.indexOf(reply), 1);
      onUpdate();
    });
    return {boards, failed: !!reply.error};
  }

  /**
   * v0.54 (round 2, trial; PO: "separate concerns"): before a step's questions are shown, a second request checks
   * each against the person's words and drops what is settled, cannot happen or plays the same. It starts fresh:
   * it sees the request and the questions, not the first answer's thinking. Its reply goes after the step's (its
   * block is then the last one, and "Show thinking" shows both); with every question dropped, none is left.
   */
  private async reviewQuestions(reply: AiMessage, request: string, raw: string, onUpdate: () => void, person: PersonWords): Promise<string> {
    const asked = raw ? questionsIn(raw) : null;
    if (!asked) return raw;
    const check: AiMessage = {role: 'assistant', content: '', streaming: true};
    this.busy = true;
    this.zone.run(() => {
      reply.shown = 'Checking the questions…';
      onUpdate();
    });
    await this.stream(check, '', onUpdate, 'review', {}, [{role: 'user', content: reviewRequest(request, asked)}]);
    const known = person.known || lastJsonBlock(raw)?.known === true;
    const verdict = check.error ? null : reviewedQuestions(check.content, asked, {words: person.words, known});
    if (!verdict) return raw; // the review failed or cannot be read: the questions stay as they were
    // What it settled goes to the later steps and the build with its answer, so none asks it again
    this.droppedByReview.push(...verdict.settled);
    const kept = verdict.ask;
    // The review's words, then the questions kept as the last block (what the chat shows)
    const review = `\n\n--- Checked before asking ---\n\n${withoutQuestions(check.content)}` +
      (kept.length ? '\n\n```questions\n' + JSON.stringify(kept) + '\n```' : '');
    if (kept.length) return raw + review;
    // Every question dropped: only the step's ```json block is left (words before it would be read as questions);
    // the review's lines go after it, where nothing reads them as questions
    const data = (raw.match(/```json\s*\n[\s\S]*?```/g) ?? []).at(-1);
    return data ? data + withoutQuestions(review) : raw;
  }

  /** Streams the AI's answer to the user message in front of `reply` into it (or to `messages` when given). */
  /** @param note v0.54: a line the request carries at its end, hidden from the chat (a guide round says where its pages are). */
  private async stream(reply: AiMessage, text: string, onUpdate: () => void, phase: 'gathering' | 'generating' | 'facts' | 'settle' | 'review' | 'board',
                       parts: RequestParts, messages?: { role: string, content: string }[], note?: string) {
    // The "what if" steps are not part of the chat a later request carries: the build gets what they settled
    const history = this.messages.slice(0, this.messages.indexOf(reply))
      .filter(m => !m.error && m.content && !m.whatIf)
      .map(m => ({role: m.role, content: m.content}));

    this.abort = new AbortController();
    reply.kept = undefined;
    try {
      if (!this.selected) await this.loadProviders();
      const choice = this.selected;
      if (!choice) throw new Error('No AI provider is available.');
      if (choice.provider === OWN_AI) {
        this.number.begins(false); // (what is written now never reaches us, and nothing of it may come in later)
        const handoff = await this.handoffText(text, history, parts);
        this.zone.run(() => reply.handoff = handoff);
        return;
      }
      let sent = messages ?? requestFor(history, parts);
      if (note && sent.length) sent = sent.map((m, i) => i === sent.length - 1 ? {...m, content: `${m.content}\n\n${note}`} : m);
      this.lastSent = sent.map(m => m.content).join('\n');
      this.lastSentList = sent;
      // v0.62: the person's own words go beside what the AI is sent, once: a hidden round says nothing
      const theirs = this.messages.filter(m => m.role === 'user' && !m.app).pop() ?? null;
      const chat = {...this.number.begins(this.app.state().savesChats), said: theirs !== this.told ? theirs?.content : undefined};
      const response = await fetch(`${this.apiBase}/chat`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({
          messages: sent, provider: choice.provider, model: choice.model, phase,
          guideSections: [...this.guideSections],
          format: aiFormat(),
          apiKey: this.keyFor(choice.provider) || undefined,
          chat,
        }),
        signal: this.abort.signal,
      });
      if (!response.ok || !response.body) {
        throw new Error(`Server returned ${response.status} ${response.statusText}`);
      }
      this.told = theirs;

      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      let done = false;
      while (!done) {
        const chunk = await reader.read();
        if (chunk.done) break;
        buffer += decoder.decode(chunk.value, {stream: true});

        // SSE events are separated by a blank line; each holds one "data: <json>" line.
        let sep: number;
        while ((sep = buffer.indexOf('\n\n')) >= 0) {
          const event = buffer.slice(0, sep);
          buffer = buffer.slice(sep + 2);
          for (const line of event.split('\n')) {
            if (!line.startsWith('data: ')) continue;
            const data = line.slice(6);
            if (data === '[DONE]') {
              done = true;
              continue;
            }
            const payload = JSON.parse(data);
            this.zone.run(() => {
              if (payload.status === 'thinking') reply.thinkingSince ??= Date.now();
              if (payload.status === 'length-limit') reply.cut = 'length';
              if (payload.text) reply.content += payload.text;
              if (payload.error) reply.error = payload.error;
              if (payload.answer) reply.kept = new KeptAnswer(chat.id, payload.answer);
              onUpdate();
            });
          }
        }
      }
      // The server always ends with [DONE]: without it the connection broke (the server restarted, the network)
      if (!done && !reply.error) reply.cut = 'broken';
    } catch (e: any) {
      if (e?.name !== 'AbortError') {
        reply.error = `Could not reach the AI: ${e?.message ?? e}`;
      } else {
        // An error, so that no step, guide page or fix goes on after it
        reply.stopped = true;
        reply.error = 'Stopped.';
      }
    } finally {
      this.zone.run(() => {
        if (!reply.content && !reply.error && !reply.handoff) reply.error = 'The AI returned an empty reply.';
        reply.streaming = false;
        this.busy = false;
        this.abort = undefined;
        onUpdate();
      });
    }
  }
}

/** v0.50: the guide's sections sent on demand: the server's GuideSections.OnDemand keys (GuideSectionsTests compares them). */
const GUIDE_KEYS = ['own-cards', 'variants', 'tables', 'functions', 'card-values', 'look-and-sound', 'effects', 'time', 'trick-taking', 'capture', 'shedding'];

/** v0.50: the guide sections a reply asks for in a ```guide block (the server's GuideSections.AskedIn). */
export function guideAsked(reply: string): string[] {
  const block = /```guide\s*\n([\s\S]*?)```/.exec(reply ?? '');
  if (!block) return [];
  return [...new Set(block[1].split(/[\n,]/).map(k => k.trim().replace(/^[-\s]+/, '').toLowerCase()).filter(k => GUIDE_KEYS.includes(k)))];
}

/**
 * v0.50: the guide sections a text plainly uses, as the server finds them (GuideSections.Needed). In a game the AI
 * wrote, only what it wrote counts (`written`), not words about it.
 */
export function guideUsed(text: string, written = false): string[] {
  const used: string[] = [];
  if (/"cardColumns"\s*:|"cards"\s*:\s*\[\s*\{/.test(text)) used.push('own-cards');
  if (/"variants"\s*:\s*\[\s*\{|"variant"\s*:/.test(text) || (!written && /\bway to play\b|\bVariant "/i.test(text))) used.push('variants');
  if (/"tables"\s*:\s*\[\s*\{|\btables\s*\.\s*\w|\brow\s*\.\s*\w/.test(text) || (!written && /Table "/.test(text))) used.push('tables');
  if (/"timers"\s*:\s*\[\s*\{/.test(text) ||
    (!written && /\b(timers?|time limits?|countdown|(turn|chess|game) clocks?|hourglass|\d+ seconds|votes?|voting)\b/i.test(text))) used.push('time');
  if (/"effects"\s*:\s*\{/.test(text) || (!written && /\banimat(e|ed|ions?)\b|\bShow Animation\b|\b(fireball|projectile)s?\b/i.test(text))) used.push('effects');
  // (the server sends these by themselves; a look in a game the AI wrote needs no page read again)
  if (!written && /\b(sounds?|music|background|table colou?r|colou?r of the table|instant(ly)?|glid(e|es|ing)|(no|without|faster|slower|quicker|quick|smooth|smoother|card) animations?|smooth(er|ly)? (moves?|movements?|steps?|motion)|zoom(s|ed|ing)?|big cards?)\b|Look & sound|"appearance"\s*:/i.test(text)) used.push('look-and-sound');
  if (!written && /"cardShows"\s*:\s*\[\s*\{|\bOn the card, value /.test(text)) used.push('card-values');
  if (/"functions"\s*:\s*\[\s*\{/.test(text) || (!written && /\bFunction \w+\(/.test(text))) used.push('functions');
  return used;
}
