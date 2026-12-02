import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, OnDestroy, ViewChild} from '@angular/core';
import {FormBuilder, FormsModule} from "@angular/forms";
import {MatDialogActions, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton, MatMiniFabButton} from "@angular/material/button";
import {DecimalPipe} from "@angular/common";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {MatFormField, MatLabel} from "@angular/material/form-field";
import {MatOptgroup, MatOption, MatSelect} from "@angular/material/select";
import {MarkdownModule} from "ngx-markdown";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {SignalRService} from "../../shared/services/signalr.service";
import {AiChatService, AiMessage} from "./ai-chat.service";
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
  standalone: true,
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
    MatSelect,
    MatOption,
    MatOptgroup,
    MarkdownModule,
    DialogHeaderComponent,
  ],
  templateUrl: './ai-chat.component.html',
  styleUrl: './ai-chat.component.scss'
})
export class AiChatComponent implements AfterViewInit, OnDestroy {
  draft = '';
  openJson = new Set<AiMessage>();
  loadErrors = new Map<AiMessage, string>();

  examples = [
    'War for 2 players',
    'Blackjack: 1 player against the dealer',
    'A simple memory game with 12 face-down cards',
  ];

  @ViewChild('scroller') scroller: ElementRef<HTMLElement>;
  @ViewChild('input') input: ElementRef<HTMLTextAreaElement>;

  constructor(public chat: AiChatService,
              private dialogRef: MatDialogRef<AiChatComponent>,
              private fb: FormBuilder,
              private signalr: SignalRService,
              private cdr: ChangeDetectorRef,
              private catalog: CatalogService,
              private checker: GameCheckService) {
  }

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

  send(text = this.draft, phase: 'gathering' | 'generating' = 'gathering') {
    if (!text.trim() || this.chat.busy) return;
    this.draft = '';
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

  newConversation() {
    this.chat.reset();
    this.openJson.clear();
    this.loadErrors.clear();
    this.analysis.clear();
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
