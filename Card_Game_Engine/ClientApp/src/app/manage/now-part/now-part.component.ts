import {Component, inject, OnDestroy, OnInit, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {MatSlideToggle} from '@angular/material/slide-toggle';
import {RouterLink} from '@angular/router';
import {count, lasting} from '../../shared/functions/stats-words';
import {whenText} from '../../shared/functions/when-text';
import {NowStats, OpenRoom, OwnerStatsService, OwnerSwitch} from '../../shared/services/owner-stats.service';
import {AskComponent} from '../ask.component';
import {StatsFileComponent} from '../stats-file.component';

const EVERY = 5000;

/** v0.62: what goes on in the app at this moment. */
@Component({
  selector: 'app-now-part',
  imports: [FormsModule, MatIcon, MatProgressSpinner, MatSlideToggle, RouterLink, StatsFileComponent],
  templateUrl: './now-part.component.html',
  styleUrls: ['../manage.scss', '../stats.scss', './now-part.component.scss'],
})
export class NowPartComponent implements OnInit, OnDestroy {
  private stats = inject(OwnerStatsService);
  private dialog = inject(MatDialog);
  readonly message = signal('');
  readonly busy = signal(false);
  readonly all = signal<NowStats | null>(null);
  readonly failed = signal<string | null>(null);
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;
  readonly count = count;

  ngOnInit() {
    void this.look();
  }

  ngOnDestroy() {
    this.gone = true;
    clearTimeout(this.timer);
  }

  /** Again and again while somebody looks at it. */
  private async look() {
    if (!document.hidden) {
      try {
        this.all.set(await this.stats.now());
        this.failed.set(null);
      } catch (problem: any) {
        this.failed.set(problem?.message ?? String(problem));
      }
    }
    if (!this.gone) this.timer = setTimeout(() => this.look(), EVERY);
  }

  say(text: string) {
    void this.do(() => this.stats.say(text)).then(done => { if (done) this.message.set(''); });
  }

  turn(what: OwnerSwitch, on: boolean) {
    void this.do(() => this.stats.turn(what, on));
  }

  async close(room: OpenRoom) {
    const sure = await AskComponent.ask(this.dialog, {
      title: `Close this room?`, yes: 'Close the room',
      text: `${room.title ? `“${room.title}”` : 'A room without a game'} with ${count(room.people, 'person', 'people')} in it ends at once, and they are told that you closed it.`,
    });
    if (sure) void this.do(() => this.stats.closeRoom(room.number));
  }

  /** Does it, then looks again. */
  private async do(change: () => Promise<unknown>): Promise<boolean> {
    this.busy.set(true);
    let problem: string | null = null;
    try {
      await change();
    } catch (e: any) {
      problem = e?.message ?? String(e);
    }
    clearTimeout(this.timer);
    await this.look();
    if (problem) this.failed.set(problem);
    this.busy.set(false);
    return !problem;
  }

  since(room: OpenRoom): string {
    return `open for ${lasting((Date.now() - Date.parse(room.since)) / 1000)}`;
  }

  /** What the game in this room is at. */
  state(room: OpenRoom): string {
    return room.playing ? 'Playing' : room.ended ? 'Game over' : room.title ? 'In the lobby' : 'Being built';
  }

  counted(since: number | null): string {
    return since ? `Counted since ${whenText(since * 1000)}` : '';
  }
}
