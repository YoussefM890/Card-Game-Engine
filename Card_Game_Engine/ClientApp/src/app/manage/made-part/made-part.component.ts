import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {RouterLink} from '@angular/router';
import {count} from '../../shared/functions/stats-words';
import {whenText} from '../../shared/functions/when-text';
import {MadeGame, MadeSource, OwnerStatsService, StatsFile} from '../../shared/services/owner-stats.service';
import {AskComponent} from '../ask.component';
import {OpenMadeService} from '../open-made.service';
import {StatsFileComponent} from '../stats-file.component';

const MORE = 50;

/** v0.62: the games people made here and put at a table. */
@Component({
  selector: 'app-made-part',
  imports: [MatIcon, MatProgressSpinner, RouterLink, StatsFileComponent],
  templateUrl: './made-part.component.html',
  styleUrls: ['../manage.scss', '../stats.scss', './made-part.component.scss'],
})
export class MadePartComponent implements OnInit {
  private stats = inject(OwnerStatsService);
  private dialog = inject(MatDialog);
  private opener = inject(OpenMadeService);
  readonly sources: { source: MadeSource | null, name: string }[] = [
    {source: null, name: 'All'}, {source: 'ai', name: 'With AI'}, {source: 'built', name: 'By hand'}, {source: 'import', name: 'From a file'}, {source: 'copy', name: 'From a Library game'}];
  readonly source = signal<MadeSource | null>(null);
  readonly games = signal<MadeGame[] | null>(null);
  readonly all = signal(0);
  private readonly from = signal<Record<string, string>>({});
  readonly file = signal<StatsFile | null>(null);
  readonly failed = signal<string | null>(null);
  readonly busy = signal(false);
  /** The game whose findings are shown. */
  readonly open = signal<string | null>(null);
  readonly more = computed(() => this.all() > (this.games()?.length ?? 0));
  private most = MORE;
  readonly count = count;
  readonly when = (at: number) => whenText(at * 1000);

  ngOnInit() {
    void this.show(null);
  }

  show(source: MadeSource | null) {
    this.source.set(source);
    this.most = MORE;
    return this.look();
  }

  showMore() {
    this.most += MORE;
    return this.look();
  }

  private async look() {
    const source = this.source();
    try {
      const {games, from, all, file} = await this.stats.made(this.most, source);
      if (source !== this.source()) return;
      this.games.set(games);
      this.from.set(from);
      this.all.set(all);
      this.file.set(file);
      this.failed.set(null);
    } catch (problem: any) {
      this.failed.set(problem?.message ?? String(problem));
    }
  }

  /** "Made with AI", "From Mau". */
  madeFrom(game: MadeGame): string {
    return {ai: 'Made with AI', built: 'Built by hand', import: 'From a file', copy: `Made from ${this.from()[game.library ?? ''] ?? 'a Library game'}`}[game.source] ?? '';
  }

  /** What was left out of it. */
  leftOut(game: MadeGame): string {
    const parts = [game.pictures && count(game.pictures, 'picture'), game.sounds && count(game.sounds, 'sound')].filter(Boolean);
    return parts.length ? `${parts.join(' and ')} of its own, not kept` : '';
  }

  /** What the checker says of it. */
  checked(game: MadeGame): string {
    const parts = [game.errors && count(game.errors, 'mistake'), game.warnings && count(game.warnings, 'warning')].filter(Boolean);
    return parts.join(', ');
  }

  play(game: MadeGame, play: boolean) {
    return this.doing(() => this.opener.open(game.hash, play));
  }

  async remove(game: MadeGame) {
    const sure = await AskComponent.ask(this.dialog, {
      title: `Delete this copy of “${game.title}”?`, yes: 'Delete it',
      text: 'It is gone from the server for good. The one in the browser of who made it stays, and how often it was played stays counted.',
    });
    if (sure) await this.doing(async () => {
      await this.stats.deleteMade(game.hash);
      await this.look();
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
