import {Component, OnInit, computed, inject, signal} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {CardComponent} from "../../../_reusable-components/card/card.component";
import {GamePictures, PictureFit} from "../../../_reusable-components/card/card-visuals";
import {DialogHeaderComponent} from "../../../_reusable-components/dialog-header/dialog-header.component";
import {AppPicture, AppPictureSet, AppPicturesService} from "../../../shared/services/app-pictures.service";

/** What the Deck page gives the gallery. */
export interface AppPicturesDialogData {
  /** The addresses of the pictures the game already has: those are shown as taken. */
  have: string[];
}

/** The pictures picked, in the order of the gallery, and how the first picked set's pictures sit best on a card. */
export interface AppPicturesDialogResult {
  pictures: AppPicture[];
  fit: PictureFit;
}

/** A set as the gallery draws it: its pictures drawn on cards with the set's own fit. */
interface SetView {
  set: AppPictureSet;
  look: GamePictures;
}

/**
 * "From the app": the card pictures that ship with the app, in sets and groups. The creator ticks single pictures,
 * a whole group or a whole set; the Deck page adds what was picked to the game's pictures, like uploads.
 */
@Component({
  selector: 'app-app-pictures-dialog',
  imports: [MatDialogContent, MatDialogActions, MatDialogClose, MatButton, MatIcon, CardComponent, DialogHeaderComponent],
  templateUrl: './app-pictures-dialog.component.html',
  styleUrl: './app-pictures-dialog.component.scss'
})
export class AppPicturesDialogComponent implements OnInit {
  readonly library = inject(AppPicturesService);
  private data = inject<AppPicturesDialogData>(MAT_DIALOG_DATA);
  private dialogRef = inject(MatDialogRef<AppPicturesDialogComponent, AppPicturesDialogResult>);

  private readonly have = new Set(this.data.have ?? []);
  /** The addresses of the pictures picked. */
  readonly picked = signal<ReadonlySet<string>>(new Set());

  readonly views = computed<SetView[]>(() => this.library.sets().map(set => ({
    set,
    look: {
      items: Object.fromEntries(set.groups.flatMap(group => group.pictures.map(p => [p.id, p.source]))),
      fit: set.fit, behind: null, background: null, back: null, backBehind: null, showName: true,
    },
  })));

  ngOnInit(): void {
    this.library.load();
  }

  card(picture: AppPicture) {
    return {value: 0, suit: 0, name: picture.id, face: 'pic:' + picture.id, isFaceUp: true};
  }

  inGame(picture: AppPicture): boolean {
    return this.have.has(picture.source);
  }

  isPicked(picture: AppPicture): boolean {
    return this.picked().has(picture.source);
  }

  toggle(picture: AppPicture) {
    if (this.inGame(picture)) return;
    const next = new Set(this.picked());
    next.has(picture.source) ? next.delete(picture.source) : next.add(picture.source);
    this.picked.set(next);
  }

  /** The pictures of a group or a set that can still be added. */
  private free(pictures: AppPicture[]): AppPicture[] {
    return pictures.filter(p => !this.inGame(p));
  }

  all(set: AppPictureSet): AppPicture[] {
    return set.groups.flatMap(group => group.pictures);
  }

  /** Every picture of these that can be added is picked. */
  allPicked(pictures: AppPicture[]): boolean {
    const free = this.free(pictures);
    return free.length > 0 && free.every(p => this.isPicked(p));
  }

  /** Nothing of these is left to add: the game has them all. */
  allInGame(pictures: AppPicture[]): boolean {
    return this.free(pictures).length === 0;
  }

  /** Select all, or clear when all are picked. */
  toggleAll(pictures: AppPicture[]) {
    const free = this.free(pictures);
    const next = new Set(this.picked());
    const clear = free.every(p => next.has(p.source));
    for (const picture of free) clear ? next.delete(picture.source) : next.add(picture.source);
    this.picked.set(next);
  }

  add() {
    const picked = this.picked();
    const sets = this.library.sets();
    const pictures = sets.flatMap(set => this.all(set)).filter(p => picked.has(p.source));
    if (pictures.length === 0) return;
    const first = sets.find(set => this.all(set).some(p => picked.has(p.source)));
    this.dialogRef.close({pictures, fit: first?.fit ?? 'fit'});
  }
}
