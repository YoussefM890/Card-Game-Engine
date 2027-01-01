import {NgTemplateOutlet} from "@angular/common";
import {Component, OnInit, computed, inject, signal} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {CardComponent} from "../../../_reusable-components/card/card.component";
import {CardLook, GamePictures} from "../../../_reusable-components/card/card-visuals";
import {DialogHeaderComponent} from "../../../_reusable-components/dialog-header/dialog-header.component";
import {DecksService} from "../../../shared/services/decks.service";
import {toGamePictures} from "../../namespace/classes/card-pictures";
import {Deck, GameCards, addDeck, deckOf, deckSample, replaceDeck} from "../../namespace/classes/decks";
import {VariableScopeEnum} from "../../namespace/classes/variable";
import {WholeTextDirective} from "../../../shared/directives/whole-text.directive";

/** What the Deck page gives the gallery. */
export interface DecksDialogData {
  /** The cards of the game being built. */
  cards: GameCards;
  gameName: string;
  /** Opens with "Save as deck" ready to type in. */
  saving?: boolean;
  /** What the checker would newly complain about if the game's cards became these (asked before a deck replaces them). */
  problemsWith?: (cards: GameCards) => Promise<string[]>;
}

/** What the gallery hands back: the game's cards as they are now, and what to tell the creator. */
export interface DecksDialogResult {
  cards: GameCards;
  note: string;
}

/** A deck as the gallery draws it. */
interface DeckTile {
  /** The My decks entry id; null for a ready-made deck. */
  entryId: string | null;
  deck: Deck;
  sample: (CardLook & { isFaceUp: boolean })[];
  pictures: GamePictures;
  about: string;
}

const plural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`;

/**
 * The Decks gallery of the Deck page: the app's ready-made decks and My decks. A deck can replace the game's
 * cards or add its cards to them; the game's cards can be saved as a deck, and decks go in and out as files.
 * The gallery only works out the new cards; the Deck page takes them.
 */
@Component({
  selector: 'app-decks-dialog',
  imports: [WholeTextDirective, FormsModule, MatDialogContent, MatButton, MatIcon, MatTooltip, CardComponent, DialogHeaderComponent,
    NgTemplateOutlet],
  templateUrl: './decks-dialog.component.html',
  styleUrl: './decks-dialog.component.scss'
})
export class DecksDialogComponent implements OnInit {
  readonly decks = inject(DecksService);
  readonly data = inject<DecksDialogData>(MAT_DIALOG_DATA);
  private dialogRef = inject(MatDialogRef<DecksDialogComponent, DecksDialogResult>);

  readonly readyMade = computed(() => this.decks.readyMade().map(d => this.tile(d.deck, null)));
  readonly mine = computed(() => this.decks.mine().map(e => this.tile(e.deck, e.id)));

  /** "Save as deck": the name typed, and whether the row is open. */
  saveOpen = false;
  saveName = '';
  /** What the last save, upload or failed step said. */
  readonly note = signal('');
  readonly problem = signal('');

  /** The My decks entry being renamed, and the name typed. */
  renaming: string | null = null;
  renameText = '';

  /** The deck about to replace the game's cards: the gallery asks first. */
  readonly asking = signal<DeckTile | null>(null);
  /** What the checker would newly say after it: null while it is being asked. */
  readonly askProblems = signal<string[] | null>(null);
  private askNo = 0;
  /** How many of them are listed; the rest are counted (the Checks page lists them all afterwards). */
  readonly askShown = 6;

  ngOnInit(): void {
    this.decks.load();
    this.saveName = this.data.gameName?.trim() ? `${this.data.gameName.trim()} cards` : 'My deck';
    this.saveOpen = !!this.data.saving && this.canSave;
  }

  get gameCardCount(): number {
    return this.data.cards.startingDeck.length;
  }

  get canSave(): boolean {
    return this.gameCardCount > 0;
  }

  private tile(deck: Deck, entryId: string | null): DeckTile {
    const pictures = toGamePictures(deck.pictures);
    const sample: (CardLook & { isFaceUp: boolean })[] = deckSample(deck, pictures.back ? 4 : 5);
    if (pictures.back) sample.push({value: 0, suit: 0, name: 'Card back', isFaceUp: false});
    const own = Object.keys(deck.pictures?.items ?? {}).length;
    const about = [plural(deck.startingDeck.length, 'card'), own ? 'own pictures' : '',
      deck.variables.length ? plural(deck.variables.length, 'card variable') : ''].filter(Boolean).join(' · ');
    return {entryId, deck, sample, pictures, about};
  }

  // ---------- using a deck ----------

  /** Use this deck: the game's cards become the deck's. Asks first when the game has cards. */
  use(tile: DeckTile) {
    this.problem.set('');
    if (this.gameCardCount === 0) return this.replace(tile);
    this.asking.set(tile);
    this.askProblems.set(null);
    const askNo = ++this.askNo;
    const check = this.data.problemsWith;
    if (!check) return this.askProblems.set([]);
    check(replaceDeck(this.data.cards, tile.deck).cards)
      .then(problems => askNo === this.askNo && this.askProblems.set(problems))
      .catch(() => askNo === this.askNo && this.askProblems.set([]));
  }

  cancelAsk() {
    this.askNo++;
    this.asking.set(null);
  }

  replace(tile: DeckTile) {
    const change = replaceDeck(this.data.cards, tile.deck);
    this.dialogRef.close({
      cards: change.cards,
      note: [`The game now uses the deck "${tile.deck.name}" (${plural(tile.deck.startingDeck.length, 'card')}).`, ...change.notes].join(' '),
    });
  }

  /** Add its cards: the deck's cards join the game's. */
  add(tile: DeckTile) {
    this.problem.set('');
    try {
      const change = addDeck(this.data.cards, tile.deck);
      this.dialogRef.close({
        cards: change.cards,
        note: [`${plural(tile.deck.startingDeck.length, 'card')} added from the deck "${tile.deck.name}".`, ...change.notes].join(' '),
      });
    } catch (e: any) {
      this.problem.set(e?.message ?? 'The cards could not be added.');
    }
  }

  // ---------- My decks ----------

  get saveReplaces(): boolean {
    return this.decks.has(this.saveName);
  }

  /** What the game's deck holds, said before it is saved. */
  get saveAbout(): string {
    const cards = this.data.cards;
    const variables = cards.variables.filter(v => v.scope === VariableScopeEnum.Card).length;
    const pictures = Object.keys(cards.pictures?.items ?? {}).length;
    return [plural(this.gameCardCount, 'card'), 'their choices', variables ? plural(variables, 'card variable') : '',
      pictures ? 'their pictures' : ''].filter(Boolean).join(', ');
  }

  async save() {
    const name = this.saveName.trim();
    if (!name || !this.canSave) return;
    this.problem.set('');
    try {
      const replaced = this.saveReplaces;
      await this.decks.save(deckOf(this.data.cards, name));
      this.note.set(`${replaced ? 'Updated' : 'Saved'} "${name}" in My decks. It is kept in this browser: download it to keep it elsewhere.`);
      this.saveOpen = false;
    } catch (e: any) {
      this.problem.set(`The deck could not be saved in this browser (${e?.message ?? e}).`);
    }
  }

  async upload(input: HTMLInputElement) {
    const files = Array.from(input.files ?? []);
    input.value = '';
    this.problem.set('');
    this.note.set('');
    const added: string[] = [];
    const problems: string[] = [];
    for (const file of files) {
      try {
        const deck = await this.decks.read(file);
        await this.decks.save(deck);
        added.push(deck.name);
      } catch (e: any) {
        problems.push(`${file.name} ${e?.message ?? 'could not be read'}.`);
      }
    }
    if (added.length) this.note.set(`Added to My decks: ${added.join(', ')}.`);
    this.problem.set(problems.join(' '));
  }

  startRename(tile: DeckTile) {
    this.renaming = tile.entryId;
    this.renameText = tile.deck.name;
  }

  async finishRename(tile: DeckTile) {
    if (this.renaming !== tile.entryId) return;
    this.renaming = null;
    if (tile.entryId && this.renameText.trim() && this.renameText.trim() !== tile.deck.name)
      await this.decks.rename(tile.entryId, this.renameText);
  }

  async remove(tile: DeckTile) {
    if (!tile.entryId || !confirm(`Delete "${tile.deck.name}" from My decks? Games that use its cards keep them.`)) return;
    await this.decks.remove(tile.entryId);
  }
}
