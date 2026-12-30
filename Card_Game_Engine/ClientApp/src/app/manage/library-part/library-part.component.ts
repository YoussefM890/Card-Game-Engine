import {Component, inject, OnInit, signal} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {MatSnackBar} from '@angular/material/snack-bar';
import {firstValueFrom} from 'rxjs';
import {AiGameService} from '../../create-game/ai-chat/ai-game.service';
import {parseGameJson, readGameJson} from '../../create-game/import-rules/game-json';
import {GameThumbComponent} from '../../shared/components/game-thumb/game-thumb.component';
import {base64, picturesOf, takeFileData} from '../../shared/files/file-data';
import {GameFilesService} from '../../shared/files/game-files.service';
import {whenLine, whenText} from '../../shared/functions/when-text';
import {LibraryService} from '../../shared/services/library.service';
import {MyGamesService} from '../../shared/services/my-games.service';
import {currentOf, LibraryVersion, OwnedGame, OwnerLibraryService} from '../../shared/services/owner-library.service';
import {SignalRService} from '../../shared/services/signalr.service';
import {AskComponent} from '../ask.component';
import {PutBackComponent} from '../put-back/put-back.component';
import {PutInLibraryComponent} from '../put-in-library/put-in-library.component';
import {WhoSeesComponent} from '../who-sees.component';

/** v0.62: the Library as its owner sees it: who sees each game, its earlier versions, and the ways in and out. */
@Component({
  selector: 'app-library-part',
  imports: [GameThumbComponent, MatIcon, MatMenu, MatMenuItem, MatMenuTrigger, MatProgressSpinner, WhoSeesComponent],
  templateUrl: './library-part.component.html',
  styleUrls: ['../manage.scss', './library-part.component.scss'],
})
export class LibraryPartComponent implements OnInit {
  readonly owned = inject(OwnerLibraryService);
  private library = inject(LibraryService);
  private myGames = inject(MyGamesService);
  private files = inject(GameFilesService);
  private aiGame = inject(AiGameService);
  private signalr = inject(SignalRService);
  private dialog = inject(MatDialog);
  private snackbar = inject(MatSnackBar);

  /** The game whose versions are shown. */
  readonly open = signal<string | null>(null);
  /** The game something is being done with. */
  readonly busy = signal<string | null>(null);
  readonly downloading = signal(false);
  readonly currentOf = currentOf;
  readonly whenLine = whenLine;
  readonly whenText = whenText;

  ngOnInit() {
    this.owned.load();
  }

  get forEveryone(): number {
    return this.owned.games().filter(g => g.everyone).length;
  }

  get inRoom(): boolean {
    return !!this.signalr.userInfo;
  }

  pictures(version: LibraryVersion): string[] {
    return this.library.pictureUrls(version);
  }

  players({players, playersMax, teams}: LibraryVersion): string {
    const count = playersMax && playersMax > players ? `${players} to ${playersMax} players` : `${players} ${players === 1 ? 'player' : 'players'}`;
    return teams ? `${count}, ${teams} teams` : count;
  }

  /** Where the version in the Library is from. */
  origin(game: OwnedGame): string {
    const now = currentOf(game);
    if (now.source === 'App') return 'From the app';
    return `${game.versions.every(v => v.number >= now.number) ? 'Added' : 'Changed'} by you ${whenText(now.at)}`;
  }

  versionText(version: LibraryVersion): string {
    return version.note ?? (version.source === 'App' ? `From the app, v${version.app}` : 'No note');
  }

  offeredApp(game: OwnedGame): string {
    return game.versions.find(v => v.number === game.offered)?.app ?? this.owned.app();
  }

  /** Does something with a game and says how it went. */
  private async doing(game: OwnedGame, work: () => Promise<string | undefined | void>) {
    if (this.busy()) return;
    this.busy.set(game.id);
    try {
      const said = await work();
      if (said) this.snackbar.open(said, '', {duration: 4000});
    } catch (problem: any) {
      this.snackbar.open(problem?.message ?? String(problem), 'Close', {duration: 10000});
      void this.owned.load();
    } finally {
      this.busy.set(null);
    }
  }

  show(game: OwnedGame, everyone: boolean) {
    const title = currentOf(game).title;
    return this.doing(game, async () => {
      await this.owned.show(game, everyone);
      return everyone ? `Everyone sees ${title} now.` : `Only you see ${title} now.`;
    });
  }

  putBack(game: OwnedGame, version: LibraryVersion) {
    return this.doing(game, async () => {
      await this.owned.use(game, version.number);
      return `${version.title}: the version of ${whenText(version.at)} is in the Library now.`;
    });
  }

  useNew(game: OwnedGame) {
    return this.doing(game, async () => {
      await this.owned.use(game, game.offered!);
      return `The app's ${currentOf(game).title} is in the Library now. Yours is under its versions.`;
    });
  }

  keepMine(game: OwnedGame) {
    return this.doing(game, async () => {
      await this.owned.keepMine(game);
      return `Your ${currentOf(game).title} stays. The app's is under its versions.`;
    });
  }

  /** To the table (`play`) or into the builder, in a room of its own, or in the one that is open. */
  openGame(game: OwnedGame, version: LibraryVersion, play: boolean) {
    return this.doing(game, async () => {
      const room = this.signalr.userInfo;
      if (room && !room.isRoomOwner) throw new Error('You sit in somebody\'s room. Leave it first.');
      const json = await this.owned.gameJson(game.id, version.number);
      if (!json.description) json.description = version.description;
      await this.library.bringFiles(json, {all: !play, first: !game.everyone || version.number !== game.current});
      const opened = {game: json, play, source: 'library' as const, remember: !play, library: {id: game.id, version: version.number}};
      if (room) this.signalr.openGameInRoom(opened); else await this.signalr.createRoomWith(opened);
    });
  }

  /** One file with the game, its pictures, sounds and words: another CGE takes it in with "Add from a file". */
  download(game: OwnedGame) {
    return this.doing(game, async () => {
      const {title, description, tags, pictures, number} = currentOf(game);
      const json = await this.owned.gameJson(game.id, number);
      const shown = await Promise.all(this.library.pictureUrls({pictures}).map(async url => {
        const answer = await fetch(url);
        if (!answer.ok) throw new Error('A picture of the game could not be read, so nothing was downloaded.');
        return base64(await answer.blob());
      }));
      const missing = await this.myGames.downloadGame(json, title, {id: game.id, title, description, tags, pictures: shown});
      if (missing) return `${missing} of its own pictures and sounds could not be read, so the file is without ${missing === 1 ? 'it' : 'them'}.`;
      return `${title} is downloaded.`;
    });
  }

  async downloadEverything() {
    if (this.downloading()) return;
    this.downloading.set(true);
    try {
      await this.owned.downloadEverything();
      this.snackbar.open('Everything is downloaded. Keep the file somewhere safe: the games only you see are in it too.', 'OK', {duration: 8000});
    } catch (problem: any) {
      this.snackbar.open(problem?.message ?? String(problem), 'Close', {duration: 10000});
    } finally {
      this.downloading.set(false);
    }
  }

  /** Why it is time to download everything again. */
  get remind(): string {
    const {last, changed} = this.owned.downloads();
    const games = `${changed} ${changed === 1 ? 'game was' : 'games were'} changed`;
    return last ? `You last downloaded everything ${whenText(last)}, and ${games} since.` : `${games} here, and you have never downloaded everything.`;
  }

  words(game: OwnedGame) {
    return this.doing(game, async () => {
      const json = await this.owned.gameJson(game.id, game.current);
      return firstValueFrom(PutInLibraryComponent.open(this.dialog, {game: json, wordsOf: game}).afterClosed());
    });
  }

  remove(game: OwnedGame) {
    const title = currentOf(game).title;
    return this.doing(game, async () => {
      const sure = await AskComponent.ask(this.dialog, {
        title: `Delete ${title} for good?`, yes: 'Delete for good',
        text: `${game.versions.length === 1 ? 'The game' : `All ${game.versions.length} versions of it`} and its pictures are deleted, and you can't put ` +
          'them back here. Download it first if you may want it again.',
      });
      if (!sure) return undefined;
      await this.owned.remove(game);
      return `${title} is deleted.`;
    });
  }

  async addFiles(event: Event) {
    const field = event.target as HTMLInputElement;
    const files = [...field.files ?? []];
    field.value = '';
    await this.aiGame.load(); // (a game may name a ready-made deck)
    for (const file of files) {
      try {
        // A zip begins with these two letters: that is a file of the whole Library
        if (await file.slice(0, 2).text() === 'PK') {
          const done = await firstValueFrom(PutBackComponent.open(this.dialog, file).afterClosed());
          if (done) this.snackbar.open(done, '', {duration: 4000});
          continue;
        }

        const {game, problem, beside} = await takeFileData(readGameJson(await file.text()));
        this.files.lookAgain();
        if (problem) this.snackbar.open(problem, 'Close', {duration: 9000});
        const whole = this.aiGame.withDeck(parseGameJson(JSON.stringify(game)));
        const about = beside.inLibrary && {...beside.inLibrary, pictures: picturesOf(beside.inLibrary.pictures)};
        const said = await firstValueFrom(PutInLibraryComponent.open(this.dialog, {game: whole, madeWith: beside.madeWith, about}).afterClosed());
        if (said) this.snackbar.open(said, '', {duration: 4000});
      } catch (problem: any) {
        this.snackbar.open(`${file.name} is no game file: ${problem?.message ?? problem}`, 'Close', {duration: 10000});
      }
    }
  }
}
