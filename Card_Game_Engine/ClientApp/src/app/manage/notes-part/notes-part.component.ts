import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {MatSlideToggle} from '@angular/material/slide-toggle';
import {PAGE_NAMES} from '../../shared/functions/stats-words';
import {whenLine} from '../../shared/functions/when-text';
import {OwnerStatsService, StatsFile, WrittenNote} from '../../shared/services/owner-stats.service';
import {AskComponent} from '../ask.component';
import {StatsFileComponent} from '../stats-file.component';

/** v0.62: what people wrote with "Send a note", and the switch for it. */
@Component({
  selector: 'app-notes-part',
  imports: [MatIcon, MatProgressSpinner, MatSlideToggle, StatsFileComponent],
  template: `
    <div class="head">
      <h2>Notes</h2>
      <span class="space"></span>
      @if (all(); as list) {
        <div aria-label="Which ones" class="chips" role="group">
          <button (click)="showDone.set(false)" [attr.aria-pressed]="!showDone()" [class.on]="!showDone()" type="button">To look at ({{ left().length }})</button>
          <button (click)="showDone.set(true)" [attr.aria-pressed]="showDone()" [class.on]="showDone()" type="button">Done ({{ list.length - left().length }})</button>
        </div>
        <button (click)="look()" aria-label="Look again" class="btn small" title="Look again" type="button"><mat-icon aria-hidden="true">refresh</mat-icon></button>
      }
    </div>

    @if (failed(); as why) {
      <p class="note"><mat-icon aria-hidden="true">warning_amber</mat-icon><span>{{ why }}</span></p>
    }
    <app-stats-file [file]="file()"/>
    @if (all()) {
      <div class="entry switch">
        <div class="text"><h3>Send a note</h3>
          <span class="hint">
            @if (takes()) { Everybody has a button to write to you, on the first page, in the builder and at the table. Nobody's name comes with a note. }
            @else { Nobody can write to you now: the button isn't there. The notes below stay. }
          </span></div>
        <mat-slide-toggle (change)="turn($event.checked)" [checked]="takes()" [disabled]="busy()" aria-label="Send a note"></mat-slide-toggle>
      </div>
      @for (note of shown(); track note.id) {
        <article class="entry">
          <div class="text">
            <p class="words">{{ note.text }}</p>
            <div class="meta">
              <span>{{ when(note.at) }}</span>
              <span>{{ pages[note.page] ?? note.page }}</span>
              @if (note.game; as game) { <span>{{ game }}</span> }
              <span>{{ note.phone ? 'Phone or tablet' : 'Computer' }}</span>
              <span>v{{ note.app }}</span>
            </div>
          </div>
          <button (click)="done(note, !note.done)" class="btn small" type="button">{{ note.done ? 'Not done' : 'Done' }}</button>
          <button (click)="remove(note)" aria-label="Delete this note" class="btn small bare" title="Delete this note" type="button"><mat-icon aria-hidden="true">delete</mat-icon></button>
        </article>
      } @empty {
        <p class="none">{{ showDone() ? 'Nothing is marked as done.' : 'No new notes.' }}</p>
      }
    } @else if (!failed()) {
      <mat-spinner diameter="36"></mat-spinner>
    }
  `,
  styleUrls: ['../manage.scss', '../stats.scss'],
  styles: `
    .switch { margin: var(--space-3) 0 var(--space-5); }
    .words { margin: 0 0 var(--space-1); overflow-wrap: anywhere; white-space: pre-wrap; }
    @media (max-width: 559px) { article.entry > .text { flex-basis: 100%; } }
  `,
})
export class NotesPartComponent implements OnInit {
  private stats = inject(OwnerStatsService);
  private dialog = inject(MatDialog);
  readonly all = signal<WrittenNote[] | null>(null);
  readonly file = signal<StatsFile | null>(null);
  readonly failed = signal<string | null>(null);
  readonly showDone = signal(false);
  readonly takes = signal(false);
  readonly busy = signal(false);
  readonly left = computed(() => (this.all() ?? []).filter(n => !n.done));
  readonly shown = computed(() => this.showDone() ? (this.all() ?? []).filter(n => n.done) : this.left());
  readonly pages: Record<string, string> = PAGE_NAMES;
  readonly when = (at: number) => whenLine(at * 1000);

  ngOnInit() {
    void this.look();
  }

  look() {
    return this.doing(async () => {
      const {notes, takes, file} = await this.stats.notes();
      this.all.set(notes);
      this.takes.set(takes);
      this.file.set(file);
    });
  }

  turn(on: boolean) {
    return this.doing(async () => {
      this.takes.set((await this.stats.turn('take-notes', on)).notes);
    });
  }

  done(note: WrittenNote, is: boolean) {
    return this.doing(async () => {
      await this.stats.noteDone(note.id, is);
      this.all.update(all => all!.map(n => n.id === note.id ? {...n, done: is} : n));
    });
  }

  async remove(note: WrittenNote) {
    const sure = await AskComponent.ask(this.dialog, {title: 'Delete this note?', yes: 'Delete it', text: 'It is gone from the server for good.'});
    if (sure) await this.doing(async () => {
      await this.stats.deleteNote(note.id);
      this.all.update(all => all!.filter(n => n.id !== note.id));
    });
  }

  private async doing(what: () => Promise<void>) {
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
