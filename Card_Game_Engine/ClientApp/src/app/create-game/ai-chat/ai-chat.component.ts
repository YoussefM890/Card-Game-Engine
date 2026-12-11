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
import {applyGameToForm, extractJsonBlock, parseGameJson} from "../import-rules/game-json";
import {CatalogService, dropDefaultParameters} from "../../shared/services/catalog.service";
import {CheckSeverityEnum, GameCheck, GameCheckService} from "../../shared/services/game-check.service";
import {GameChecksComponent} from "../../shared/components/game-checks/game-checks.component";

interface GameSummary {
  players: number;
  rules: number;
  cards: number;
  triggers: number;
  size: string;
}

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

  draft = '';
  /** AI settings (own API keys) open below the composer. */
  showSettings = false;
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
    return this.chat.providers.flatMap(p => this.chat.choicesOf(p)).find(c => c.key === this.chat.choice)?.label ?? 'AI';
  }

  askLabel(): string {
    return this.askOptions.find(o => o.value === this.chat.askMode)?.label ?? 'Questions';
  }

  pickChoice(key: string) {
    this.chat.choice = key;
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

  send(text = this.draft, phase: 'gathering' | 'generating' = 'gathering') {
    if (!text.trim() || this.chat.busy) return;
    this.draft = '';
    setTimeout(() => this.autoGrow());
    this.followBottom = true;
    this.chat.send(text, () => this.refresh(), phase);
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
    this.openJson.clear();
    this.loadErrors.clear();
    this.analysis.clear();
    this.pasteDrafts.clear();
  }

  /** The chat text without the JSON block (the block is shown as a card instead). */
  displayText(message: AiMessage): string {
    if (message.role === 'user') return message.content;
    const fence = message.content.search(/```(?:json)?\s*\n\s*\{/);
    if (fence < 0) return message.content;
    const before = message.content.slice(0, fence);
    const closing = message.content.indexOf('```', fence + 3);
    const after = closing >= 0 ? message.content.slice(closing + 3) : '';
    return (before + after).trim();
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
  private analysis = new Map<AiMessage, { summary?: GameSummary, error?: string }>();

  private analyze(message: AiMessage) {
    const json = this.gameJson(message);
    if (!json) return null;
    let result = this.analysis.get(message);
    if (!result) {
      try {
        const data = parseGameJson(json);
        result = {
          summary: {
            players: data.players.length,
            rules: data.rules.length,
            cards: data.startingDeck.length,
            triggers: data.manualTriggers.length,
            size: `${data.width}×${data.height}`,
          }
        };
      } catch (e: any) {
        result = {error: e?.message ?? String(e)};
      }
      this.analysis.set(message, result);
    }
    return result;
  }

  toggleJson(message: AiMessage) {
    this.openJson.has(message) ? this.openJson.delete(message) : this.openJson.add(message);
  }

  loadGame(message: AiMessage) {
    const json = this.gameJson(message);
    if (!json) return;
    try {
      const data = parseGameJson(json);
      applyGameToForm(this.signalr.createGameForm, this.fb,
        this.checker.removeDefaultsOnImport ? dropDefaultParameters(data, this.catalog.latest) : data);
      this.myGames.startNew('ai'); // a new AI game is a new entry in My games
      this.dialogRef.close('loaded');
    } catch (e: any) {
      this.loadErrors.set(message, e?.message ?? String(e));
    }
  }

  /** Checker findings per generated game: null until finished, then loaded once from the server. */
  private checks = new Map<AiMessage, GameCheck[] | 'pending'>();

  /** The checker's findings for a finished game message (starts the check the first time). */
  checksFor(message: AiMessage): GameCheck[] | null {
    const stillWriting = this.chat.busy && this.chat.messages[this.chat.messages.length - 1] === message;
    const json = this.gameJson(message);
    if (!json || stillWriting || this.parseError(message)) return null;
    const known = this.checks.get(message);
    if (known === 'pending') return null;
    if (known) return known;

    this.checks.set(message, 'pending');
    this.checker.check(parseGameJson(json)).then(found => {
      this.checks.set(message, found);
      this.refresh();
    });
    return null;
  }

  /** Whether the findings include anything worth sending back to the AI. */
  hasProblems(checks: GameCheck[]): boolean {
    return checks.some(c => c.severity !== CheckSeverityEnum.Tip);
  }

  /** Sends the findings back so the AI corrects the game (only when the user asks). */
  askToFixChecks(checks: GameCheck[]) {
    this.send(GameCheckService.fixRequest(checks), 'generating');
  }

  askToFix(message: AiMessage) {
    const error = this.loadErrors.get(message) ?? this.parseError(message);
    this.send(`The app could not load that configuration: ${error}\nPlease fix it and send the complete corrected JSON.`, 'generating');
  }

  copyJson(message: AiMessage) {
    const json = this.gameJson(message);
    if (json) navigator.clipboard?.writeText(json);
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
    const el = this.scroller?.nativeElement;
    if (!el) return;
    el.scrollTop = el.scrollHeight;
    this.lastScrollTop = el.scrollTop;
  }
}
