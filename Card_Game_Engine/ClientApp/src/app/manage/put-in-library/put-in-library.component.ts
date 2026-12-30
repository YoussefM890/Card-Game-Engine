import {NgTemplateOutlet} from '@angular/common';
import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {toSignal} from '@angular/core/rxjs-interop';
import {FormControl, ReactiveFormsModule} from '@angular/forms';
import {MatButton} from '@angular/material/button';
import {MAT_DIALOG_DATA, MatDialog, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef} from '@angular/material/dialog';
import {MatFormField, MatHint, MatLabel} from '@angular/material/form-field';
import {MatIcon} from '@angular/material/icon';
import {MatInput} from '@angular/material/input';
import {RouterLink} from '@angular/router';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {GameThumbComponent} from '../../shared/components/game-thumb/game-thumb.component';
import {filterDictBySize} from '../../shared/functions/global';
import {whenText} from '../../shared/functions/when-text';
import {GameVariantsService} from '../../shared/services/game-variants.service';
import {LibraryService} from '../../shared/services/library.service';
import {MyGamesService} from '../../shared/services/my-games.service';
import {currentOf, LibraryVersion, OwnedGame, OwnerLibraryService} from '../../shared/services/owner-library.service';
import {SignalRService} from '../../shared/services/signalr.service';
import {WhoSeesComponent} from '../who-sees.component';

/** A game that comes from elsewhere than the builder. */
export interface GameToPutIn {
  game: any;
  /** The version of the app that wrote its file. */
  madeWith?: string;
  /** What another Library said of it. */
  about?: { id: string, title: string, description: string, tags: string[], pictures: Blob[] };
  /** Only the title, the description and the kinds of this Library game are changed. */
  wordsOf?: OwnedGame;
}

/**
 * v0.62: puts a game in the Library: the one in the builder, or one from a file. As the next version of the game it was made
 * from (the earlier ones stay), or as a game of its own. The server looks at it and says what is wrong when it can't go in.
 */
@Component({
  selector: 'app-put-in-library',
  imports: [DialogHeaderComponent, GameThumbComponent, MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatFormField, MatHint, MatIcon,
    MatInput, MatLabel, NgTemplateOutlet, ReactiveFormsModule, RouterLink, WhoSeesComponent],
  templateUrl: './put-in-library.component.html',
  styleUrl: './put-in-library.component.scss',
})
export class PutInLibraryComponent implements OnInit {
  private ref = inject<MatDialogRef<PutInLibraryComponent, string>>(MatDialogRef);
  private signalr = inject(SignalRService);
  private variants = inject(GameVariantsService);
  private library = inject(LibraryService);
  private myGames = inject(MyGamesService);
  readonly owned = inject(OwnerLibraryService);
  readonly given = inject<GameToPutIn | null>(MAT_DIALOG_DATA, {optional: true});

  readonly game = signal<any>(null);
  readonly ready = signal(false);
  /** The Library game this one can be the next version of. */
  readonly match = signal<OwnedGame | null>(null);
  readonly updates = signal(false);
  readonly everyone = signal(false);
  readonly wordsOpen = signal(false);
  /** The game it was made from has been changed since. */
  readonly older = signal<string | null>(null);

  readonly title = new FormControl('', {nonNullable: true});
  readonly description = new FormControl('', {nonNullable: true});
  readonly kinds = new FormControl('', {nonNullable: true});
  readonly note = new FormControl('', {nonNullable: true});
  private readonly titleNow = toSignal(this.title.valueChanges, {initialValue: ''});

  /** Pictures that come with the game: from the last time it was played here, or out of its file. */
  private readonly fresh = signal<Blob[]>([]);
  readonly keepOld = signal(false);
  readonly current = computed<LibraryVersion | null>(() => this.match() && currentOf(this.match()!));
  readonly hasFresh = computed(() => this.fresh().length > 0);
  readonly hasOld = computed(() => this.updates() && !!this.current()?.pictures.length);
  readonly usesFresh = computed(() => this.hasFresh() && !(this.keepOld() && this.hasOld()));
  readonly pictures = computed<(string | Blob)[]>(() => this.usesFresh() ? this.fresh() : this.updates() ? this.library.pictureUrls(this.current() ?? {}) : []);

  /** Another game with this title. */
  readonly taken = computed(() => {
    const title = this.titleNow().trim().toLowerCase();
    return this.owned.games().find(g => currentOf(g).title.toLowerCase() === title && !(this.updates() && g.id === this.match()?.id)) ?? null;
  });
  readonly takenTitle = computed(() => this.taken() && currentOf(this.taken()!).title);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly knownKinds = computed(() => [...new Set(this.owned.games().flatMap(g => currentOf(g).tags))].sort().join(', '));

  static open(dialog: MatDialog, data: GameToPutIn | null = null) {
    return dialog.open<PutInLibraryComponent, GameToPutIn | null, string>(PutInLibraryComponent, {data, autoFocus: false, width: '560px', maxWidth: '94vw'});
  }

  async ngOnInit() {
    await this.owned.load();
    if (this.owned.loadError()) this.error.set(this.owned.loadError());
    else if (this.owned.closed()) this.error.set(this.owned.closed());
    else await (this.given?.wordsOf ? this.onlyWords(this.given.wordsOf) : this.given ? this.fromFile(this.given) : this.fromBuilder());
    this.ready.set(true);
  }

  private onlyWords(game: OwnedGame) {
    this.game.set(this.given!.game);
    this.match.set(game);
    this.everyone.set(game.everyone);
    this.updates.set(true);
    this.wordsOpen.set(true);
    this.fill(currentOf(game));
  }

  private fromFile({game, about}: GameToPutIn) {
    this.game.set(game);
    this.fresh.set(about?.pictures ?? []);
    const title = about?.title || String(game.name ?? '').trim();
    this.match.set(this.owned.games().find(g => g.id === about?.id) ?? this.sameTitle(title));
    this.fill({title, description: about?.description || String(game.description ?? ''), tags: about?.tags ?? this.current()?.tags ?? []});
    this.choose(!!this.match());
    if (this.match()) this.wordsOpen.set(this.changedWords());
  }

  private async fromBuilder() {
    // The whole file: the game with its variants as differences. Without it nothing is added (the form alone holds the open
    // variant's full game, which is not the game)
    const game = await this.variants.file(this.signalr.createGameForm) as any;
    if (!game) {
      this.error.set('The open way to play could not be saved, so the game can\'t be added now. ' + this.variants.problems().join(' '));
      return;
    }
    game.grid = filterDictBySize(game.grid, game.width * game.height);
    this.game.set(game);
    const saved = this.myGames.currentEntryId ? await this.myGames.get(this.myGames.currentEntryId) : undefined;
    this.fresh.set(saved?.pictures ?? []);

    const from = await this.myGames.currentLibrary();
    const name = String(game.name ?? '').trim();
    const linked = this.owned.games().find(g => g.id === from?.id) ?? null;
    this.match.set(linked ?? this.sameTitle(name));
    const now = this.current();
    // The words stay as the Library has them, unless they were changed in the builder
    const began = linked?.versions.find(v => v.number === from!.version);
    const before = began && await this.owned.gameJson(linked!.id, began.number).catch(() => null);
    const said = String(game.description ?? '').trim();
    const own = said && said !== before?.description?.trim() && said !== began?.description ? said : now?.description ?? said;
    this.fill({title: name || now?.title || '', description: own, tags: now?.tags ?? []});
    // (one with another name is most likely a game of its own: War isn't replaced by what was made from it, unless asked to)
    this.choose(!!now && now.title.toLowerCase() === this.title.value.toLowerCase());
    if (this.updates()) this.wordsOpen.set(this.changedWords());
    if (began && now && began.number !== now.number)
      this.older.set(`You began with the version of ${whenText(began.at)}. ${now.title} was changed after that; those changes aren't in your game.`);
  }

  private sameTitle(title: string): OwnedGame | null {
    return this.owned.games().find(g => currentOf(g).title.toLowerCase() === title.toLowerCase()) ?? null;
  }

  private fill(words: { title: string, description: string, tags: string[] }) {
    this.title.setValue(words.title);
    this.description.setValue(words.description);
    this.kinds.setValue(words.tags.join(', '));
  }

  private changedWords(): boolean {
    const now = this.current();
    return !now || now.title !== this.title.value || now.description !== this.description.value || now.tags.join(', ') !== this.kinds.value;
  }

  choose(updates: boolean) {
    if (updates && this.match()) this.wordsOpen.set(this.changedWords());
    this.updates.set(updates);
    this.everyone.set(updates && !!this.match()?.everyone); // (a new game is seen by nobody else until its owner says so)
    if (!updates) this.wordsOpen.set(true);
    this.error.set(null);
  }

  async save() {
    this.saving.set(true);
    this.error.set(null);
    this.ref.disableClose = true;
    try {
      const updates = this.updates();
      const title = this.title.value.trim();
      const saved = await this.owned.save({
        ...(updates && {id: this.match()!.id, basedOn: this.match()!.current}),
        title, description: this.description.value.trim(), tags: this.kinds.value.split(',').map(t => t.trim()).filter(Boolean),
        note: this.note.value.trim(), everyone: this.everyone(), game: this.game(), madeWith: this.given?.madeWith,
        pictures: this.usesFresh() ? this.fresh() : null,
      });
      if (!this.given) {
        await this.myGames.linkLibrary({id: saved.id, version: saved.current});
        // The game in the builder is that one from now on, so it has its name too: the next time it is an update of it
        this.signalr.createGameForm.get('name')!.setValue(title);
      }
      this.ref.close(`${title} is ${updates ? 'updated' : 'in the Library'}. ${saved.everyone ? 'Everyone sees it now.' : 'Only you see it.'}`);
    } catch (problem: any) {
      this.error.set(problem?.message ?? String(problem));
      // (changed meanwhile: the list is read again, so the next press knows what it replaces)
      void this.owned.load().then(() => this.match.update(m => m && (this.owned.games().find(g => g.id === m.id) ?? null)));
    } finally {
      this.saving.set(false);
      this.ref.disableClose = false;
    }
  }
}
