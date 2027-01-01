import {Component, computed, effect, inject, signal, untracked} from '@angular/core';
import {toSignal} from '@angular/core/rxjs-interop';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {MatSlideToggle} from '@angular/material/slide-toggle';
import {ActivatedRoute, Router, RouterLink} from '@angular/router';
import {count, lasting} from '../../shared/functions/stats-words';
import {whenLine} from '../../shared/functions/when-text';
import {ChatAnswer, ChatEnd, HelpfulCount, OwnerStatsService, SavedChat, StatsFile} from '../../shared/services/owner-stats.service';
import {AskComponent} from '../ask.component';
import {OpenMadeService} from '../open-made.service';
import {StatsFileComponent} from '../stats-file.component';
import {aiName, readAnswer, ReadAnswer, STEPS, thumbsText, thumbText, tokensText} from './chat-read';

const MORE = 50;
/** A chat without a new message for so long is over (s). */
const OVER = 15 * 60;

/** v0.62: the chats with the AI, while the owner has them saved: the list, and one of them to read (?chat=its number). */
@Component({
  selector: 'app-chats-part',
  imports: [MatIcon, MatProgressSpinner, MatSlideToggle, RouterLink, StatsFileComponent],
  templateUrl: './chats-part.component.html',
  styleUrls: ['../manage.scss', '../stats.scss', './chats-part.component.scss'],
})
export class ChatsPartComponent {
  private stats = inject(OwnerStatsService);
  private dialog = inject(MatDialog);
  private opener = inject(OpenMadeService);
  private router = inject(Router);
  private readonly address = toSignal(inject(ActivatedRoute).queryParamMap);
  /** The chat that is open. */
  readonly at = computed(() => Number(this.address()?.get('chat')) || null);
  readonly ends: { end: ChatEnd | null, name: string }[] = [
    {end: null, name: 'All'}, {end: 'game', name: 'Made a game'}, {end: 'nothing', name: 'No game'}, {end: 'failed', name: 'Failed'},
    {end: 'unhelpful', name: 'Not helpful'}];
  readonly end = signal<ChatEnd | null>(null);
  readonly chats = signal<SavedChat[] | null>(null);
  readonly all = signal(0);
  readonly days = signal(90);
  readonly saves = signal(true);
  /** The thumbs under the answers, for each AI. */
  readonly helpful = signal<HelpfulCount[]>([]);
  readonly file = signal<StatsFile | null>(null);
  readonly failed = signal<string | null>(null);
  readonly busy = signal(false);
  readonly more = computed(() => this.all() > (this.chats()?.length ?? 0));
  private most = MORE;

  /** The open chat, each answer with what its person saw. */
  readonly answers = signal<(ChatAnswer & {read: ReadAnswer})[] | null>(null);
  readonly chat = computed(() => this.chats()?.find(c => c.id === this.at()) ?? null);
  /** What is shown of an answer besides its words: all it wrote, or what it was sent. */
  readonly whole = signal<{ answer: number, what: 'reply' | 'sent', text: string } | null>(null);

  readonly count = count;
  readonly whenLine = (at: number) => whenLine(at * 1000);
  readonly aiName = aiName;
  readonly tokens = tokensText;
  readonly thumbText = thumbText;
  readonly thumbsText = thumbsText;
  readonly steps = STEPS;

  constructor() {
    void this.show(null);
    effect(() => {
      const at = this.at();
      untracked(() => void this.open(at));
    });
  }

  show(end: ChatEnd | null) {
    this.end.set(end);
    this.most = MORE;
    return this.look();
  }

  showMore() {
    this.most += MORE;
    return this.look();
  }

  async look() {
    const end = this.end();
    try {
      const {chats, all, saves, days, helpful, file} = await this.stats.chats(this.most, end);
      if (end !== this.end()) return;
      this.chats.set(chats);
      this.all.set(all);
      this.saves.set(saves);
      this.days.set(days);
      this.helpful.set(helpful);
      this.file.set(file);
      this.failed.set(null);
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
    }
  }

  private async open(chat: number | null) {
    this.answers.set(null);
    this.whole.set(null);
    if (!chat) return;
    try {
      const {answers} = await this.stats.chat(chat);
      if (chat === this.at()) this.answers.set(answers.map(a => ({...a, read: readAnswer(a.reply, a.game)})));
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
      this.back();
    }
  }

  back() {
    void this.router.navigate(['/manage', 'chats']);
  }

  /** What it is called in the list: how the person began. */
  name(chat: SavedChat): string {
    const first = chat.first?.replace(/\s+/g, ' ').trim();
    return first ? first.length > 110 ? first.slice(0, 109) + '…' : first : 'A chat without words';
  }

  ended(chat: SavedChat): string {
    if (chat.game) return 'Made a game';
    if (Date.now() / 1000 - chat.until < OVER) return 'Still going';
    return chat.failed ? 'Failed' : 'No game';
  }

  took(chat: SavedChat): string {
    return lasting(Math.max(0, chat.until - chat.at));
  }

  seconds = (answer: ChatAnswer) => lasting(answer.seconds);

  /** How an answer ended, when it isn't whole. */
  broke(answer: ChatAnswer): string {
    return answer.error ?? {TooLong: 'It reached the longest reply the model can write.', Stopped: 'The person stopped it.', Failed: 'It failed.', Whole: ''}[answer.end];
  }

  async see(answer: ChatAnswer, what: 'reply' | 'sent') {
    const now = this.whole();
    if (now?.answer === answer.id && now.what === what) {
      this.whole.set(null);
      return;
    }

    await this.doing(async () => {
      const text = what === 'reply' ? answer.reply : (await this.stats.sentToAi(this.at()!, answer.id)).text ?? answer.said ?? '';
      this.whole.set({answer: answer.id, what, text});
    });
  }

  turn(on: boolean) {
    return this.doing(async () => {
      this.saves.set((await this.stats.turn('save-chats', on)).savesChats);
    });
  }

  play(hash: string) {
    return this.doing(() => this.opener.open(hash, true));
  }

  async remove(chat: number) {
    const sure = await AskComponent.ask(this.dialog, {
      title: 'Delete this chat?', yes: 'Delete it', text: 'It is gone from the server for good, with the thumbs and notes under its answers. The game that came out of it stays under Made games.',
    });
    if (sure) await this.doing(async () => {
      await this.stats.deleteChat(chat);
      await this.look();
      this.back();
    });
  }

  private async doing(what: () => Promise<unknown>) {
    this.busy.set(true);
    try {
      await what();
      this.failed.set(null);
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
    } finally {
      this.busy.set(false);
    }
  }
}
