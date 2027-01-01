import {InstallService} from '../shared/services/install.service';
import {Component, computed, DestroyRef, inject, OnInit, signal} from '@angular/core';
import {NgTemplateOutlet} from "@angular/common";
import {MatDialog} from "@angular/material/dialog";
import {MatProgressSpinner} from "@angular/material/progress-spinner";
import {MatButton, MatIconButton, MatMiniFabButton} from "@angular/material/button";
import {MatFormField, MatLabel, MatPrefix, MatSuffix} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {FormsModule} from "@angular/forms";
import {AppStateService} from '../shared/services/app-state.service';
import {SignalRService} from "../shared/services/signalr.service";
import {MatIcon} from "@angular/material/icon";
import {RouterLink} from "@angular/router";
import {THEMES, ThemeService} from "../shared/services/theme.service";
import {MatTooltip} from "@angular/material/tooltip";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {MatSnackBar} from "@angular/material/snack-bar";
import {LibraryGame, LibraryService} from "../shared/services/library.service";
import {OwnerService} from "../shared/services/owner.service";
import {ServerMarkComponent} from "../shared/components/server-mark.component";
import {MY_GAMES_KEPT, MyGameEntry, MyGamesService} from "../shared/services/my-games.service";
import {EntryDialogComponent} from "./entry-dialog.component";
import {GameThumbComponent} from "../shared/components/game-thumb/game-thumb.component";
import {SendNoteService} from "../shared/components/send-note/send-note.service";
import {GAME_IS_SAVED} from "../shared/keep-words";
import {LibraryStateComponent} from "../shared/components/library-state/library-state.component";
import {LearnWithSamComponent} from "../tutorial/learn-with-sam.component";
import {findInLibrary, findInSaved, GameFilter, listsShown, playerChoices, searchWords} from "../shared/functions/game-search";

/**
 * The first page: play a ready-made game (the library), create a new one, join a friend's room, and the games
 * saved in this browser (My games).
 */
@Component({
  selector: 'app-home',
  imports: [
    ServerMarkComponent,
    MatButton,
    MatIconButton,
    MatFormField,
    MatInput,
    MatLabel,
    MatPrefix,
    FormsModule,
    MatIcon,
    MatMiniFabButton,
    MatTooltip,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
    MatSuffix,
    MatProgressSpinner,
    NgTemplateOutlet,
    GameThumbComponent,
    LibraryStateComponent,
    LearnWithSamComponent,
    RouterLink,
  ],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss', './home-search.scss', './home-phone.scss']
})
export class HomeComponent implements OnInit {
  private service = inject(SignalRService);
  private snackbar = inject(MatSnackBar);
  private dialog = inject(MatDialog);
  private openingTimer?: ReturnType<typeof setTimeout>;
  themeService = inject(ThemeService);
  library = inject(LibraryService);
  readonly app = inject(AppStateService);
  owner = inject(OwnerService);
  /** The browser's offer to install CGE as an app (the button shows only while it stands). */
  installer = inject(InstallService);
  myGames = inject(MyGamesService);

  readonly kept = MY_GAMES_KEPT;
  readonly gameIsSaved = GAME_IS_SAVED;
  readonly notes = inject(SendNoteService);
  roomId = '';
  name = this.service.playerName;
  /** What is being opened: a game's id, 'new' (Create) or 'join'. Its button shows "Opening…", all wait. */
  opening = signal<string | null>(null);
  readonly themes = THEMES;
  /** Surface and accent of each look, for the dots in the look menu. */
  readonly swatch: Record<string, [string, string]> = {
    felt: ['#140e0a', '#e9c46a'], arcade: ['#140f33', '#2ad4c0'], paper: ['#f4f0e8', '#1f7442'],
  };
  /** Games whose description is shown in full. */
  private openIds = signal<ReadonlySet<string>>(new Set());

  // Search and filters: the words and the players for both lists, the tag for the Library
  search = signal('');
  playerFilter = signal<number | null>(null);
  tagFilter = signal<string | null>(null);

  /** There from the start, so nothing moves down when the Library has been read; gone only when there is nothing to search. */
  readonly canSearch = computed(() => this.library.loading() || this.library.games().length > 0 || this.myGames.games().length > 0);

  private readonly filter = computed<GameFilter>(() =>
    ({words: searchWords(this.search()), players: this.playerFilter(), tag: this.tagFilter()}));

  readonly filteringBoth = computed(() => this.filter().words.length > 0 || this.playerFilter() !== null);

  readonly playerCounts = computed(() => playerChoices([...this.library.games(), ...this.myGames.games()], this.playerFilter()));

  readonly tags = computed(() =>
    [...new Set(this.library.games().flatMap(g => g.tags ?? []))].sort());

  readonly shownGames = computed(() => findInLibrary(this.library.games(), this.filter()));
  readonly shownSaved = computed(() => findInSaved(this.myGames.games(), this.filter()));

  readonly lists = computed(() => listsShown(this.filter(), {saved: this.shownSaved().length, library: this.shownGames().length},
    this.library.loading() ? 'loading' : this.library.loadError() ? 'failed' : null));

  readonly countText = computed(() => this.count(this.shownGames().length, this.library.games().length,
    this.filteringBoth() || this.tagFilter() !== null));
  readonly savedCountText = computed(() => this.count(this.shownSaved().length, this.myGames.games().length, this.filteringBoth()));

  readonly pinnedCount = computed(() => this.myGames.games().filter(g => g.pinned).length);

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.openingTimer));
  }

  ngOnInit() {
    this.library.reload(); // (its owner may have changed it since)
    this.myGames.refresh();
    // The table's code is only downloaded when it is first opened: fetch it while the home page is idle.
    setTimeout(() => import('../play-game/play-game.component').catch(() => {}), 1500);
  }

  isOpen(id: string): boolean {
    return this.openIds().has(id);
  }

  toggleOpen(id: string) {
    const next = new Set(this.openIds());
    if (!next.delete(id)) next.add(id);
    this.openIds.set(next);
  }

  /**
   * Marks what is opening. It stays set when the call succeeds (this page is gone a moment later, so a second
   * tap can't swap the room); it comes back after a while in case no room could be made (the server only sent an
   * alert).
   */
  private startOpening(what: string) {
    this.opening.set(what);
    clearTimeout(this.openingTimer);
    this.openingTimer = setTimeout(() => this.opening.set(null), 8000);
  }

  private stopOpening() {
    clearTimeout(this.openingTimer);
    this.opening.set(null);
  }

  saveName() {
    this.service.playerName = this.name;
  }

  private count(shown: number, all: number, filtered: boolean): string {
    return filtered ? `${shown} of ${all}` : `${all}`;
  }

  /** The search is done with every letter: Enter only puts a phone's keyboard away, which covers what was found. */
  closeKeyboard(field: HTMLInputElement) {
    if (matchMedia('(pointer: coarse)').matches) field.blur();
  }

  clearFilters() {
    this.search.set('');
    this.playerFilter.set(null);
    this.tagFilter.set(null);
  }

  async createRoom() {
    this.saveName();
    this.startOpening('new');
    try {
      await this.service.createRoom();
    } catch (e: any) {
      this.stopOpening();
      this.snackbar.open(`Could not open a room: ${e?.message ?? e}`, '', {duration: 4000});
    }
  }

  joinRoom() {
    // A pasted invite link works too: take the room id from its end
    const id = this.roomId.trim().split('/').filter(Boolean).pop() ?? '';
    if (!id) return;
    this.saveName();
    this.startOpening('join');
    this.service.joinRoom(id).then(() => {
      // A room that isn't there answers with an alert and stays on this page: the button comes back.
      setTimeout(() => { if (this.opening() === 'join') this.stopOpening(); }, 1500);
    }, () => this.stopOpening());
  }

  // ---- Library ----

  libraryPictures(game: LibraryGame): string[] {
    return this.library.pictureUrls(game);
  }

  async playLibraryGame(game: LibraryGame, play: boolean) {
    this.startOpening(game.id);
    try {
      const json = await this.library.gameJson(game, play);
      this.saveName();
      await this.service.createRoomWith({game: json, play, source: 'library', remember: !play, library: {id: game.id, version: game.version}});
    } catch (e: any) {
      this.stopOpening();
      this.snackbar.open(`Could not open ${game.title}: ${e?.message ?? e}`, '', {duration: 4000});
    }
  }

  playersText(players: number, teams: number, most?: number): string {
    const count = most && most > players ? `${players} to ${most} players` : `${players} player${players === 1 ? '' : 's'}`;
    return `${count}${teams > 0 ? ` · ${teams} teams` : ''}`;
  }

  // ---- My games ----

  async openMyGame(entry: MyGameEntry, play: boolean) {
    this.startOpening(entry.id);
    try {
      this.saveName();
      await this.service.createRoomWith({game: entry.game, play, entryId: entry.id});
    } catch (e: any) {
      this.stopOpening();
      this.snackbar.open(`Could not open ${entry.name}: ${e?.message ?? e}`, '', {duration: 4000});
    }
  }

  sourceText(entry: MyGameEntry): string {
    return {ai: 'Made with AI', import: 'Imported', library: 'From the library', built: 'Built by hand', look: 'From somebody'}[entry.source] ?? '';
  }

  savedText(entry: MyGameEntry): string {
    const minutes = Math.round((Date.now() - entry.savedAt) / 60000);
    if (minutes < 1) return 'saved just now';
    if (minutes < 60) return `saved ${minutes} min ago`;
    const hours = Math.round(minutes / 60);
    if (hours < 24) return `saved ${hours} h ago`;
    return `saved ${new Date(entry.savedAt).toLocaleDateString()}`;
  }

  togglePin(entry: MyGameEntry) {
    this.myGames.setPinned(entry.id, !entry.pinned);
  }

  rename(entry: MyGameEntry) {
    this.dialog.open(EntryDialogComponent, {data: {mode: 'rename', name: entry.name}, width: '460px', maxWidth: '92vw'})
      .afterClosed().subscribe((name: string | undefined) => {
        if (name) this.myGames.rename(entry.id, name);
      });
  }

  async download(entry: MyGameEntry) {
    const missing = await this.myGames.download(entry);
    if (missing) this.snackbar.open(`${missing} of its own pictures and sounds ${missing === 1 ? "isn't" : "aren't"} in this browser, so the file is without ${missing === 1 ? 'it' : 'them'}.`, 'Close', {duration: 8000});
  }

  remove(entry: MyGameEntry) {
    this.dialog.open(EntryDialogComponent, {data: {mode: 'delete', name: entry.name}, width: '460px', maxWidth: '92vw'})
      .afterClosed().subscribe((yes: boolean | undefined) => {
        if (yes) this.myGames.remove(entry.id);
      });
  }
}
