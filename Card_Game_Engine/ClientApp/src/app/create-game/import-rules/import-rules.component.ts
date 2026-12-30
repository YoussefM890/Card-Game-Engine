import {saysMoreThanTheGame, takeFileData} from '../../shared/files/file-data';
import {partsLostText} from '../../shared/files/kept-parts';
import {GameFilesService} from '../../shared/files/game-files.service';
import {MatSnackBar} from '@angular/material/snack-bar';
import {AiGameService} from "../ai-chat/ai-game.service";
import {Component, OnInit, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {FormBuilder, FormGroup, FormsModule} from "@angular/forms";
import {HttpClient} from "@angular/common/http";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {MatCheckbox} from "@angular/material/checkbox";
import {gameJson} from "./dummy-rules";
import {SignalRService} from "../../shared/services/signalr.service";
import {MyGamesService} from "../../shared/services/my-games.service";
import {applyGameToForm, parseGameJson, readGameJson} from "./game-json";
import {CatalogService, dropDefaultParameters} from "../../shared/services/catalog.service";
import {GameCheckService} from "../../shared/services/game-check.service";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";

/** A ready-made game in assets/sample-games (index.json lists them, newest version first). */
interface SampleGame {
  file: string;
  version: string;
  title: string;
  description: string;
}

/**
 * Loads a game into the builder: one of the sample games (each CGE version adds one that shows off what's new),
 * a .json file, or pasted JSON. The JSON is checked as you type.
 */
@Component({
  selector: 'app-import-rules',
  imports: [FormsModule, MatIcon, MatTooltip, MatCheckbox, DialogHeaderComponent],
  templateUrl: './import-rules.component.html',
  styleUrls: ['./import-rules.component.scss']
})
export class ImportRulesComponent implements OnInit {
  data = inject(MAT_DIALOG_DATA, { optional: true });
  dialogRef = inject<MatDialogRef<ImportRulesComponent>>(MatDialogRef);
  private fb = inject(FormBuilder);
  private service = inject(SignalRService);
  private catalog = inject(CatalogService);
  private http = inject(HttpClient);
  private myGames = inject(MyGamesService);
  private gameFiles = inject(GameFilesService);
  private snackBar = inject(MatSnackBar);
  checker = inject(GameCheckService);
  private aiGame = inject(AiGameService);

  gameJson: string = gameJson;
  form: FormGroup = this.service.createGameForm;
  samples: SampleGame[] = [];
  /** The sample whose JSON is in the box (null = something else). */
  loadedSample: string | null = null;
  error = '';
  /** "2 players · 10 rules · 52 cards" when the JSON reads as a game, else the problem. */
  summary: { ok: boolean, text: string } = {ok: false, text: ''};

  ngOnInit(): void {
    this.aiGame.load().then(() => this.refreshSummary());
    this.refreshSummary();
    this.http.get<SampleGame[]>('assets/sample-games/index.json').subscribe({
      next: samples => {
        this.samples = samples ?? [];
        // The box starts with this version's sample.
        if (this.samples.length) this.useSample(this.samples[0]);
      },
      error: () => this.samples = [],
    });
  }

  /** Puts a sample's JSON in the box (Import then loads it). */
  useSample(sample: SampleGame) {
    this.http.get(`assets/sample-games/${sample.file}`, {responseType: 'text'}).subscribe(text => {
      this.gameJson = text;
      this.loadedSample = sample.file;
      this.error = '';
      this.refreshSummary();
    });
  }

  /** Reads a .json file the player picked into the box. */
  onFile(event: Event) {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    file.text().then(async text => {
      this.gameJson = await this.withoutBytes(text);
      this.loadedSample = null;
      this.error = '';
      this.refreshSummary();
    });
    (event.target as HTMLInputElement).value = '';
  }

  /**
   * v0.57: a downloaded game carries its own pictures, sounds and music: they are kept in this browser at once and the box
   * shows the game without them (it would hold millions of letters).
   */
  private async withoutBytes(text: string): Promise<string> {
    if (!saysMoreThanTheGame(text)) return text;
    try {
      const {game, problem} = await takeFileData(readGameJson(text));
      this.gameFiles.lookAgain();
      if (problem) this.snackBar.open(problem, 'Close', {duration: 9000});
      return JSON.stringify(game, null, 2);
    } catch {
      return text; // not JSON: the box says so
    }
  }

  onEdit(text: string) {
    this.gameJson = text;
    this.loadedSample = null;
    this.error = '';
    this.refreshSummary();
  }

  private refreshSummary() {
    this.summary = this.describe();
  }

  private describe(): { ok: boolean, text: string } {
    if (!this.gameJson?.trim()) return {ok: false, text: 'Paste a game, open a file or pick a sample.'};
    try {
      const data = this.aiGame.withDeck(parseGameJson(this.gameJson)); // a game may name a ready-made deck
      const parts = [
        data.name ? `“${data.name}”` : null,
        `${data.players?.length ?? 0} players`,
        `${data.rules?.length ?? 0} rules`,
        `${data.startingDeck?.length ?? 0} cards`,
        data.width && data.height ? `${data.width} × ${data.height} board` : null,
      ].filter(Boolean);
      return {ok: true, text: parts.join(' · ')};
    } catch (e: any) {
      return {ok: false, text: e?.message ?? String(e)};
    }
  }

  async onSubmit() {
    try {
      this.gameJson = await this.withoutBytes(this.gameJson); // (pasted, not picked as a file)
      const data = this.aiGame.withDeck(parseGameJson(this.gameJson)); // a game may name a ready-made deck
      const lost = partsLostText(this.form, data);
      if (lost) this.snackBar.open(lost, 'Close', {duration: 9000});
      applyGameToForm(this.form, this.fb,
        this.checker.removeDefaultsOnImport ? dropDefaultParameters(data, this.catalog.latest) : data);
      this.myGames.startNew('import');
      this.dialogRef.close('imported');
    } catch (e: any) {
      this.error = e?.message ?? String(e);
    }
  }
}
