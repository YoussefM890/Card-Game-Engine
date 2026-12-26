import {AfterViewInit, Component, DestroyRef, ElementRef, computed, inject, signal} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {CardComponent} from "../../../../_reusable-components/card/card.component";
import {DialogHeaderComponent} from "../../../../_reusable-components/dialog-header/dialog-header.component";
import {LibraryPart, LibraryTile, libraryOf, longChange, sampleOf, toggled} from "../../../../shared/card-values/library";
import {CardShow, MOST_EFFECTS, ShownValue} from "../../../../shared/card-values/model";
import {readyShow, settingsOf, withSettings} from "../../../../shared/card-values/settings";
import {ThemeService} from "../../../../shared/services/theme.service";

/** What the Deck page gives the library: the value, the card it is tried on, and what that card shows. */
export interface LookLibraryData {
  part: LibraryPart;
  title: string;
  show: CardShow;
  card: { value: number, suit: number, name: string, face?: string | null };
  value: ShownValue;
  /** A choice or a yes/no: nothing to count. */
  word: boolean;
}

/** How often the tiles move on, and how many of those a tile waits between its changes. */
const BEAT_MS = 550, BEATS = 4;

/**
 * The library a value on the cards is picked from, like a gallery: every tile is the maker's own card with that look (or
 * change), playing by itself while it is on screen. A look closes the library; effects are ticked, a few together.
 */
@Component({
  selector: 'app-look-library',
  imports: [MatDialogContent, MatDialogActions, MatButton, MatIcon, CardComponent, DialogHeaderComponent],
  templateUrl: './look-library.component.html',
  styleUrl: './look-library.component.scss'
})
export class LookLibraryComponent implements AfterViewInit {
  readonly data = inject<LookLibraryData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<LookLibraryComponent, CardShow>);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly destroyRef = inject(DestroyRef);
  private readonly still = inject(ThemeService).current.reduceMotion;

  readonly most = MOST_EFFECTS;
  /** Several can be ticked together. */
  readonly many = this.data.part === 'down' || this.data.part === 'up';
  private readonly show = signal(this.data.show);
  readonly picked = computed(() => this.many ? settingsOf(this.show())[this.data.part as 'down' | 'up'] : []);

  /** The tiles as they are drawn; ticking one never makes them anew (their changes would start over). */
  readonly groups = libraryOf(this.data.part, this.data.show, this.data.word).map(group => ({
    name: group.name, tiles: group.tiles.map(tile => {
      const {name} = this.data.card;
      const changes = this.data.part === 'travel' ? longChange(this.data.value)
        : this.data.part === 'state' ? [this.data.value, {...this.data.value, text: 'No'}] : sampleOf(this.data.value, !tile.up);
      const cards = changes.map(value => ({...this.data.card, isFaceUp: true, shows: [{...value, id: tile.show.id}]}));
      return {tile, cards, shows: [readyShow({show: tile.plays ?? tile.show, name})]};
    }),
  }));

  private readonly beat = signal(0);
  private readonly seen = signal<ReadonlySet<string>>(new Set());

  constructor() {
    if (this.still) return;
    const timer = setInterval(() => this.beat.update(beat => beat + 1), BEAT_MS);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  ngAfterViewInit() {
    // Only what is on screen plays: a long library must stay smooth on a phone
    const watcher = new IntersectionObserver(entries => this.seen.update(seen => {
      const now = new Set(seen);
      for (const {target, isIntersecting} of entries) {
        const id = (target as HTMLElement).dataset['tile']!;
        if (isIntersecting) now.add(id); else now.delete(id);
      }
      return now;
    }));
    this.host.querySelectorAll('[data-tile]').forEach(tile => watcher.observe(tile));
    this.destroyRef.onDestroy(() => watcher.disconnect());
  }

  /** The card of a tile now: its two amounts by turns, not all the tiles at the same moment (ways to get there are compared: they are). */
  cardOf(entry: { tile: LibraryTile, cards: object[] }, index: number) {
    const wait = this.data.part === 'travel' ? 0 : index % BEATS;
    return entry.cards[this.seen().has(entry.tile.id) ? Math.floor((this.beat() + wait) / BEATS) % 2 : 0];
  }

  /** To this group, in a library that is long. */
  jump(index: number) {
    this.host.querySelectorAll('.group')[index].scrollIntoView({behavior: this.still ? 'auto' : 'smooth', block: 'start'});
  }

  isPicked(tile: LibraryTile): boolean {
    return this.many ? this.picked().includes(tile.id) : tile.picked;
  }

  isFull(tile: LibraryTile): boolean {
    return this.many && this.picked().length >= MOST_EFFECTS && !this.isPicked(tile);
  }

  pick(tile: LibraryTile) {
    if (!this.many) {
      this.dialogRef.close(tile.show);
      return;
    }
    const part = this.data.part as 'down' | 'up';
    this.show.update(show => withSettings(show, {[part]: toggled(this.picked(), tile.id)}));
  }

  done() {
    this.dialogRef.close(this.many ? this.show() : undefined);
  }
}
