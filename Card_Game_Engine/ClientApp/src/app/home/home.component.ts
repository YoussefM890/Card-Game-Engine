import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatButton, MatIconButton, MatMiniFabButton} from "@angular/material/button";
import {MatFormField, MatLabel, MatPrefix} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {FormsModule} from "@angular/forms";
import {SignalRService} from "../shared/services/signalr.service";
import {MatIcon} from "@angular/material/icon";
import {ThemeService} from "../shared/services/theme.service";
import {MatTooltip} from "@angular/material/tooltip";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {MatSnackBar} from "@angular/material/snack-bar";
import {LibraryGame, LibraryService} from "../shared/services/library.service";
import {MY_GAMES_KEPT, MyGameEntry, MyGamesService} from "../shared/services/my-games.service";
import {GameThumbComponent} from "../shared/components/game-thumb/game-thumb.component";

/**
 * The first page: play a ready-made game (the library), create a new one, join a friend's room, and the games
 * saved in this browser (My games).
 */
@Component({
  selector: 'app-home',
  imports: [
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
    GameThumbComponent,
  ],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent implements OnInit {
  private service = inject(SignalRService);
  private snackbar = inject(MatSnackBar);
  themeService = inject(ThemeService);
  library = inject(LibraryService);
  myGames = inject(MyGamesService);

  readonly kept = MY_GAMES_KEPT;
  roomId = '';
  name = this.service.playerName;
  /** Which game is being opened (its buttons wait). */
  opening = signal<string | null>(null);

  // Library search and filters
  search = signal('');
  playerFilter = signal<number | null>(null);
  tagFilter = signal<string | null>(null);

  readonly playerCounts = computed(() =>
    [...new Set(this.library.games().map(g => g.players))].sort((a, b) => a - b));

  readonly tags = computed(() =>
    [...new Set(this.library.games().flatMap(g => g.tags ?? []))].sort());

  readonly shownGames = computed(() => {
    const words = this.search().toLowerCase().split(/\s+/).filter(Boolean);
    return this.library.games().filter(g =>
      (this.playerFilter() === null || g.players === this.playerFilter()) &&
      (this.tagFilter() === null || g.tags?.includes(this.tagFilter()!)) &&
      words.every(w => `${g.title} ${g.description} ${(g.tags ?? []).join(' ')}`.toLowerCase().includes(w)));
  });

  readonly pinnedCount = computed(() => this.myGames.games().filter(g => g.pinned).length);

  ngOnInit() {
    this.library.load();
    this.myGames.refresh();
  }

  toggleTheme() {
    this.themeService.toggleTheme();
  }

  saveName() {
    this.service.playerName = this.name;
  }

  clearFilters() {
    this.search.set('');
    this.playerFilter.set(null);
    this.tagFilter.set(null);
  }

  createRoom() {
    this.saveName();
    this.service.createRoom();
  }

  joinRoom() {
    // A pasted invite link works too: take the room id from its end
    const id = this.roomId.trim().split('/').filter(Boolean).pop() ?? '';
    if (!id) return;
    this.saveName();
    this.service.joinRoom(id);
  }

  // ---- Library ----

  libraryPictures(game: LibraryGame): string[] {
    return this.library.pictureUrls(game);
  }

  async playLibraryGame(game: LibraryGame, play: boolean) {
    this.opening.set(game.id);
    try {
      const json = await this.library.gameJson(game);
      this.saveName();
      await this.service.createRoomWith({game: json, play, source: 'library', remember: !play});
    } catch (e: any) {
      this.snackbar.open(`Could not open ${game.title}: ${e?.message ?? e}`, '', {duration: 4000});
    } finally {
      this.opening.set(null);
    }
  }

  playersText(players: number, teams: number): string {
    return `${players} player${players === 1 ? '' : 's'}${teams > 0 ? ` · ${teams} teams` : ''}`;
  }

  // ---- My games ----

  async openMyGame(entry: MyGameEntry, play: boolean) {
    this.opening.set(entry.id);
    try {
      this.saveName();
      await this.service.createRoomWith({game: entry.game, play, entryId: entry.id});
    } finally {
      this.opening.set(null);
    }
  }

  sourceText(entry: MyGameEntry): string {
    return {ai: 'Made with AI', import: 'Imported', library: 'From the library', built: 'Built by hand'}[entry.source] ?? '';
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
    const name = prompt('New name for this game', entry.name);
    if (name) this.myGames.rename(entry.id, name);
  }

  download(entry: MyGameEntry) {
    this.myGames.download(entry);
  }

  remove(entry: MyGameEntry) {
    if (confirm(`Delete "${entry.name}" from My games? This can't be undone (download it first to keep a copy).`)) {
      this.myGames.remove(entry.id);
    }
  }
}
