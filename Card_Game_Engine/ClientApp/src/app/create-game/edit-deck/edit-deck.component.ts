import {NameFormDirective} from "../../shared/directives/name-form.directive";
import {NgTemplateOutlet} from "@angular/common";
import {afterNextRender, Component, DestroyRef, ElementRef, Injector, OnChanges, computed, effect, inject, input, output, signal, SimpleChanges, untracked, viewChild} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {FormGroup, FormsModule} from "@angular/forms";
import {CdkDragDrop, DragDropModule, moveItemInArray} from "@angular/cdk/drag-drop";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatCheckbox} from "@angular/material/checkbox";
import {MatDialog} from "@angular/material/dialog";
import {MatFormField, MatHint, MatLabel, MatSuffix} from "@angular/material/form-field";
import {MatIcon} from "@angular/material/icon";
import {MatInput} from "@angular/material/input";
import {MatOption, MatSelect} from "@angular/material/select";
import {MatTooltip} from "@angular/material/tooltip";
import {debounceTime, Subject} from "rxjs";
import {CardComponent} from "../../_reusable-components/card/card.component";
import {behindFace, cardPicture, isEmptyFace, nameShown, NOTHING_BEHIND, PictureFit, standardFace} from "../../_reusable-components/card/card-visuals";
import {LOOKS} from "../../shared/card-values/looks";
import {CardShow, MOST_STATES, MOST_VALUES, ShownValue} from "../../shared/card-values/model";
import {Picks, followCards, isOnCard, isState, leftOutOn, putOn, withRoom} from "../../shared/card-values/picked-cards";
import {ReadyShow, normalizeCardShows, readyShow, settingsOf} from "../../shared/card-values/settings";
import {CardShowsResult, GameCheck, GameCheckService} from "../../shared/services/game-check.service";
import {NotShuffledComponent} from "./not-shuffled.component";
import {Card as DeckCard} from "../namespace/classes/card";
import {
  CardColumnSettings, CardOption, ColumnKey, COLUMN_KEYS, FIRST_OWN_OPTION_ID, JOKER_ID, NO_SUIT_ID, ResolvedColumn,
  ResolvedColumns, STANDARD_COLOR_RULE, STANDARD_OPTIONS, cardNameOf, columnsToSettings, resolveColumn, resolveColumns,
} from "../namespace/classes/card-columns";
import {
  GamePictureSettings, PICTURE_LIMITS, PictureCard, PictureMatch, pictureFor, pictureSlug, picturesSize, readPictureFile, tidyPictures, toGamePictures
} from "../namespace/classes/card-pictures";
import {CardGroup, MOST_CARDS, keptCard, sameText, shownGroups, withCount} from "../namespace/classes/card-groups";
import {GameCards} from "../namespace/classes/decks";
import {
  AppPicturesDialogComponent, AppPicturesDialogData, AppPicturesDialogResult
} from "./app-pictures-dialog/app-pictures-dialog.component";
import {CardShowsComponent, ShowSource} from "./card-shows/card-shows.component";
import {DecksDialogComponent, DecksDialogData, DecksDialogResult} from "./decks-dialog/decks-dialog.component";
import {
  AudienceEnum, VariableDefinition, VariableOption, VariableScopeEnum, VariableTypeEnum, variableTypeOptions
} from "../namespace/classes/variable";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {NameUsesService} from "../../shared/services/name-uses.service";
import {MakerFilesService} from "../../shared/files/maker-files.service";
import {Appearance, ThemeService} from "../../shared/services/theme.service";
import {TableLookDirective} from "../../shared/table-look/table-look.directive";
import {BehindPickComponent} from "./behind-pick/behind-pick.component";
import {NamePickComponent} from "./name-pick/name-pick.component";
import {BuilderFeaturesService} from "../features/builder-features.service";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";

/** The page is at least this wide (px): the form of a clicked card has its place beside the cards. */
const FORM_BESIDE = 860;
/** So much of a form (px) must be in view where it opens under the cards. */
const FORM_SEEN = 280;
/** v0.61: "off" when this browser shows every card of a deck by itself. */
const GROUPING = 'cge.groupCards';
const MOST = MOST_CARDS.toLocaleString('en');

/** What the Deck page reads when it opens. */
export interface EditDeckData {
  startingDeck: DeckCard[];
  cardColumns: CardColumnSettings | null;
  /** Every variable of the game: the page edits the ones that belong to each card and leaves the rest alone. */
  variables: VariableDefinition[];
  players: { id: number, role: string }[];
  pictures: GamePictureSettings | null;
  /** v0.55: the values drawn on the cards. */
  cardShows: CardShow[] | null;
  /** The game's name: what "Save as deck" suggests calling its cards. */
  name?: string;
  /** v0.57: the game's look: a card with nothing behind it is shown on its table. */
  look?: Appearance | null;
}

/** What it hands back after every change (the page has no Apply: it is kept as you edit, like rules). */
export interface EditDeckResult {
  startingDeck: DeckCard[];
  cardColumns: CardColumnSettings | null;
  variables: VariableDefinition[];
  pictures: GamePictureSettings | null;
  cardShows: CardShow[] | null;
}

/** A deck card as the page draws it. */
interface CardView {
  value: number;
  suit: number;
  name: string;
  face?: string | null;
  behind?: string | null;
  showName?: boolean | null;
  isFaceUp: true;
  /** What it shows on its face when the game starts. */
  shows?: ShownValue[];
  /** v0.61: its rank and suit in words, to find it by. */
  words?: string;
}

/** One of the game's own pictures as the page lists it. */
interface PictureView {
  id: string;
  /** How many deck cards show it. */
  cards: number;
  card: CardView;
}

/** A picture the card being edited can show, drawn on that card so it can be picked by eye. */
interface PictureOption {
  /** "standard", "none", or the picture itself ("pic:crimson-7"). */
  choice: string;
  label: string;
  hint: string;
  card: CardView;
}

/** v0.61: what stands once among the cards: a card, or all that are the same as it. */
interface CardTile extends CardGroup {
  /** The first of them: the tile stays its own while the others come and go. */
  card: DeckCard;
  view: CardView;
  count: number;
  /** Its name, and how many there are: "Body, 101 cards". */
  said: string;
}

/** One row of the card values table: one copy of a card in the deck. */
interface CardRow {
  card: DeckCard;
  name: string;
  values: Record<number, string>;
}

type DeckTab = 'cards' | 'values' | 'on' | 'pictures';

const COLUMN_HELP: Record<ColumnKey, string> = {
  rank: 'What the card is: Ace, 7, King, or a value of your own like Skip. Each choice counts as a number in formulas.',
  suit: 'The group the card belongs to: Hearts, Spades, or groups of your own like colours.',
  color: 'Red for Hearts and Diamonds, Black for Clubs and Spades, None for the rest.',
};

/**
 * The Deck page: everything about the game's cards. What a card has (Rank, Suit and Color, which every game starts
 * with and may change, plus the game's own card variables), and the cards themselves: add them by ticking suits and
 * clicking a value, click a card to give it its own name and values.
 */
@Component({
  selector: 'app-edit-deck',
  imports: [WholeTextDirective, FormulaInkDirective, NameFormDirective,
    FormsModule, DragDropModule, MatButton, MatIconButton, MatCheckbox, MatFormField, MatHint, MatLabel, MatSuffix, MatIcon,
    MatInput, MatSelect, MatOption, MatTooltip, CardComponent, CardShowsComponent, NgTemplateOutlet, BehindPickComponent, NamePickComponent, TableLookDirective,
    NotShuffledComponent,
  ],
  templateUrl: './edit-deck.component.html',
  styleUrls: ['./edit-deck.component.scss', './edit-deck-tabs.component.scss', './edit-deck-pictures.component.scss', './edit-deck-form.component.scss']
})
export class EditDeckComponent implements OnChanges {
  private checker = inject(GameCheckService);
  private destroyRef = inject(DestroyRef);
  private dialog = inject(MatDialog);
  private uses = inject(NameUsesService);
  private features = inject(BuilderFeaturesService);

  /** The game to edit. A new object loads it again (opening the page, an import, the AI loading a game). */
  readonly data = input.required<EditDeckData>();
  readonly changed = output<EditDeckResult>();
  /**
   * What the checker would newly say about the game if its cards became these: asked before a ready-made or saved
   * deck replaces the cards. Left out: the Decks gallery replaces without that list.
   */
  readonly problemsWith = input<((cards: GameCards) => Promise<string[]>) | null>(null);

  /** v0.63: the game itself and what the checker says about it: a deck nobody shuffles is said among the cards. */
  readonly game = input.required<FormGroup>();
  readonly checks = input<GameCheck[] | null>(null);

  /** What the cards would show, worked out on the whole game (a shown value may read the table). */
  readonly shownBy = input<((cards: GameCards) => Promise<CardShowsResult | null>) | null>(null);

  readonly keys = COLUMN_KEYS;
  readonly help = COLUMN_HELP;
  readonly types = VariableTypeEnum;
  /** A card holds a number, a yes/no or a choice; players, player lists, cards and cells make no sense for a card. */
  readonly typeOptions = variableTypeOptions.filter(o =>
    [VariableTypeEnum.Number, VariableTypeEnum.Boolean, VariableTypeEnum.Enum].includes(o.value));

  columns: ResolvedColumns = resolveColumns(null);
  cardVariables: VariableDefinition[] = [];
  deck: DeckCard[] = [];
  views: CardView[] = [];
  /** v0.61: the same cards stand together, once and with their number. How it is looked at only: the deck stays as it is. */
  grouping = localStorage.getItem(GROUPING) !== 'off';
  /** What stands among the cards. */
  tiles: CardTile[] = [];
  /** How many different cards the deck has. */
  different = 0;
  /** The cards being edited (all the same, one when they aren't grouped): a change in the form is made to each. */
  private editing: ReadonlySet<DeckCard> = new Set();
  /** Their tile. */
  selected: CardTile | null = null;
  /** Its form stays beside the cards (a wide page) instead of opening under the card's row. */
  readonly beside = signal(false);

  /** The game's own card pictures. */
  pictures: GamePictureSettings = {items: {}};
  pictureViews: PictureView[] = [];
  /** The pictures the card being edited can show, its own kind first. */
  pictureOptions: PictureOption[] = [];
  pictureFilter = '';
  /** The picker also offers every standard card's picture (not only the one of the card's own value and suit). */
  showStandardPictures = false;
  /** Said under the card being edited when its picture took the card's name. */
  editorNote = '';
  /** What the last upload did, and what went wrong with it. */
  pictureNote = '';
  pictureProblems: string[] = [];
  /** v0.57: the game's own files, for a table that is one of its pictures. */
  readonly maker = inject(MakerFilesService);
  /** The table of the game, for cards the table shows through. */
  readonly table = computed(() => ThemeService.resolveFor(this.data().look));
  readonly fits: { value: PictureFit, name: string, help: string }[] = [
    {value: 'fit', name: 'Fit', help: 'The whole picture is shown; a colour fills what it leaves free.'},
    {value: 'fill', name: 'Fill', help: 'The picture covers the card; what sticks out is cut off.'},
    {value: 'stretch', name: 'Stretch', help: 'The picture is pulled to the card\'s shape.'},
  ];
  /** A face-down card, to show the game's own back. */
  readonly backView = {value: 0, suit: 0, name: 'Card back', isFaceUp: false};

  /** What using a deck just did (said under the Decks button). */
  deckNote = '';

  /** Suits ticked in "Add cards". */
  tickedSuits = new Set<number>();
  /** Choices ticked in "Add cards" for the game's own Choice card variables: variable id → option ids. */
  tickedChoices: Record<number, Set<number>> = {};
  addHint = '';

  /** The card values table: every deck card's value of every card variable, worked out by the server. */
  cardTable = {
    loading: false,
    columns: [] as { id: number, name: string }[],
    rows: [] as CardRow[],
    problems: [] as string[],
  };
  /** v0.61: a card's row, whatever place of the deck it has by now. */
  private rowOf = new Map<DeckCard, CardRow>();

  /** What is being typed in a card's own value box, by variable id (checked while typing). */
  typing: Record<number, string | undefined> = {};

  // ---- v0.55: the page in four parts, one at a time (all of them stay in the page, so nothing half done is lost)
  private readonly allTabs: { id: DeckTab, name: string, feature?: string }[] = [
    {id: 'cards', name: 'Cards'}, {id: 'values', name: 'Values', feature: 'cardValues'}, {id: 'on', name: 'On the card', feature: 'cardValues'},
    {id: 'pictures', name: 'Pictures'},
  ];
  /** v0.63: the two about values come with "Values on cards". */
  readonly tabs = computed(() => this.allTabs.filter(tab => this.features.isOn(tab.feature)));
  tab: DeckTab = 'cards';
  /** The tools that add cards are open (always while there are none). */
  adding = false;
  /** The value whose settings are open, by what a link to it is marked with: "cardColumn:rank", "variable:12". */
  openValue: string | null = null;
  showTable = false;
  /** The values with something wrong, so a closed one says it too. */
  wrongValues = new Set<string>();

  // ---- v0.55: the values on the cards
  cardShows: CardShow[] = [];
  showFacts: CardShowsResult | null = null;
  showSources: ShowSource[] = [];
  /** The values as the deck's cards on this page draw them. */
  deckShows: ReadyShow[] = [];
  private readonly showsPart = viewChild(CardShowsComponent);
  /** The name each card variable has in the formulas of the values on the cards: they follow a new one. */
  private shownNames = new Map<object, string>();

  private otherVariables: VariableDefinition[] = [];
  private players: { id: number, role: string }[] = [];
  private readonly refreshes = new Subject<void>();
  private requestNo = 0;

  private host: HTMLElement = inject(ElementRef).nativeElement;
  private injector = inject(Injector);

  constructor() {
    const width = new ResizeObserver(() => this.beside.set(this.host.clientWidth >= FORM_BESIDE));
    width.observe(this.host);
    this.destroyRef.onDestroy(() => width.disconnect());
    this.refreshes.pipe(debounceTime(400), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.refreshCardValues());
    // A link to a place on this page (a check, a name in a formula, Back) opens the part that shows it
    effect(() => {
      const place = this.uses.focus();
      if (place) untracked(() => this.openPlace(place.pointer, place.key));
    });
    effect(() => {
      if (this.features.isShown('cardValues')) untracked(() => this.openTab('values'));
    });
  }

  /** "Show a value on the cards", also while that feature is off: it is asked for here. */
  showOnCards() {
    if (!this.features.isOn('cardValues')) this.features.turnOn('cardValues');
    this.openTab('on');
  }

  private openPlace(pointer: string, key: string) {
    if (pointer.startsWith('/startingDeck')) this.openTab('cards');
    if (pointer.startsWith('/pictures')) this.openTab('pictures');
    if (/^(cardColumn|variable):/.test(key)) {
      this.openTab('values');
      this.openValue = key;
    }
    if (key === 'cardShows') {
      this.openTab('on');
      const show = this.cardShows[Number(pointer.split('/')[2])];
      if (show) this.showsPart()?.select(show.id);
    }
  }

  openTab(tab: DeckTab) {
    if (tab !== this.tab) this.followTiles(true);
    this.tab = tab;
  }

  countOf(tab: DeckTab): number {
    return {
      cards: this.deck.length, values: this.cardVariables.length + this.keys.filter(key => !this.columns[key].off).length,
      on: this.cardShows.length, pictures: this.pictureViews.length,
    }[tab];
  }

  toggleValue(key: string) {
    this.openValue = this.openValue === key ? null : key;
  }

  /** What a card variable holds, in a few words: "Number, 1 to 5". */
  kindOf(variable: VariableDefinition): string {
    if (variable.type === VariableTypeEnum.Boolean) return 'Yes or no';
    if (variable.type === VariableTypeEnum.Enum) return `${variable.options.length} choices`;
    const numbers = this.cardTable.rows.map(row => Number(row.values[variable.id])).filter(n => Number.isFinite(n));
    if (!numbers.length) return 'Number';
    const [least, most] = [Math.min(...numbers), Math.max(...numbers)];
    return least === most ? `Number, ${least} on every card` : `Number, ${least} to ${most}`;
  }

  ngOnChanges(changes: SimpleChanges): void {
    // (a new answer of the checker must not put the cards back as they were when the page opened)
    if (!changes['data']) return;
    this.players = this.data().players ?? [];
    this.deckNote = '';
    this.load(this.data());
  }

  /** Shows these cards: the game's when the page opens, a deck's when one was just used. */
  private load(data: GameCards) {
    const copy = <T>(value: T): T => JSON.parse(JSON.stringify(value ?? null));
    this.columns = resolveColumns(copy(data.cardColumns));
    const variables: VariableDefinition[] = copy(data.variables) ?? [];
    this.cardVariables = variables.filter(v => v.scope === VariableScopeEnum.Card);
    this.otherVariables = variables.filter(v => v.scope !== VariableScopeEnum.Card);
    for (const variable of this.cardVariables) {
      variable.options ??= [];
      variable.exceptions ??= [];
      variable.visibility ??= {audiences: [AudienceEnum.All], playerIds: [], teamIds: []};
    }
    this.deck = copy(data.startingDeck) ?? [];
    // The pictures are long texts that never change in place: share them instead of copying
    this.pictures = {...(data.pictures ?? {}), items: {...(data.pictures?.items ?? {})}};
    this.cardShows = normalizeCardShows(copy(data.cardShows)) ?? [];
    this.showFacts = null;
    this.pictureNote = '';
    this.pictureProblems = [];
    this.closeForm();
    this.pictureFilter = '';
    this.tickedSuits = new Set(this.columns.suit.options.filter(o => o.id !== NO_SUIT_ID).map(o => o.id));
    this.tickedChoices = {};
    this.freeNames.clear();
    this.shownNames.clear();
    for (const thing of [...this.cardVariables, this.columns.rank, this.columns.suit, this.columns.color]) {
      this.freeNames.set(thing, thing.name);
      this.shownNames.set(thing, thing.name);
    }
    this.picks.clear();
    this.followCards();
    this.rebuildViews();
    this.refreshCardValues();
  }

  // ---------- v0.49: one name, one thing ----------

  /**
   * The name each card variable and Rank, Suit and Color last had while no other thing of the game had it (or as
   * loaded). A name that clashes is refused where it is typed: the field shows it with what has it, and the game
   * keeps this one meanwhile.
   */
  private freeNames = new Map<object, string>();

  /** What already has this card variable's (or Rank's, Suit's, Color's) name: "The game variable Side already has this name." */
  nameClash(thing: VariableDefinition | ResolvedColumn): string | null {
    const index = this.cardVariables.indexOf(thing as VariableDefinition);
    const place = index >= 0 ? `/variables/${this.otherVariables.length + index}` : `/cardColumns/${(thing as ResolvedColumn).key}`;
    return this.uses.nameTakenBy(thing.name, place, this.layNames);
  }

  /** v0.50: what players see when "Shown as" is empty: the name, with _ as spaces. */
  shownPlaceholder(name: string | null | undefined): string {
    return (name ?? '').replace(/_/g, ' ');
  }

  /** Lays the page's card variables and Rank, Suit and Color over the game, for the name rule. */
  private readonly layNames = (game: any) => {
    game.variables = [...this.otherVariables, ...this.cardVariables];
    game.cardColumns = columnsToSettings(this.columns);
  };

  /** The name the game gets: the one typed when it is free, else the last free one. */
  private freeName<T extends { name: string }>(thing: T): string {
    if (!this.nameClash(thing as any)) {
      this.freeNames.set(thing, thing.name);
      return thing.name;
    }
    return this.freeNames.get(thing) ?? thing.name;
  }

  private withFreeName<T extends { name: string }>(thing: T): T {
    const name = this.freeName(thing);
    return name === thing.name ? thing : {...thing, name};
  }

  // ---------- decks: ready-made, My decks ----------

  /** Opens the Decks gallery. What it hands back becomes the game's cards. */
  openDecks(saving = false) {
    const data: DecksDialogData = {
      cards: this.result(), gameName: this.data().name ?? '', saving, problemsWith: this.problemsWith() ?? undefined,
    };
    this.dialog.open<DecksDialogComponent, DecksDialogData, DecksDialogResult>(DecksDialogComponent, {data, autoFocus: false})
      .afterClosed().subscribe(result => {
      if (!result) return;
      this.load(result.cards);
      this.deckNote = result.note;
      this.emit();
    });
  }

  // ---------- what a card has: Rank, Suit, Color ----------

  column(key: ColumnKey): ResolvedColumn {
    return this.columns[key];
  }

  /** Nothing about the column differs from what every game starts with. */
  isStandard(key: ColumnKey): boolean {
    return columnsToSettings({...resolveColumns(null), [key]: this.columns[key]} as ResolvedColumns) === null;
  }

  resetColumn(key: ColumnKey) {
    const column = this.columns[key];
    if (key !== 'color') {
      const standard = new Set(STANDARD_OPTIONS[key].map(o => o.id));
      const lost = this.deck.filter(card => !standard.has(key === 'rank' ? card.value : card.suit)).length;
      if (lost > 0 && !confirm(`${lost} ${lost === 1 ? 'card uses' : 'cards use'} a choice of your own. ` +
        `Go back to the standard ${column.standardName} and remove ${lost === 1 ? 'that card' : 'those cards'}?`)) return;
      this.deck = this.deck.filter(card => standard.has(key === 'rank' ? card.value : card.suit));
      this.closeForm();
    }
    this.columns[key] = resolveColumn(key, null);
    this.afterOptionsChange(key);
  }

  /** Rank choices show their number; Suit and Color choices simply count by their place in the list. */
  showsNumbers(key: ColumnKey): boolean {
    return key === 'rank';
  }

  /** Color worked out by the game's own value and exceptions (not the standard way). */
  get ownColor(): boolean {
    const color = this.columns.color;
    return !!color.initialValue?.trim() || color.exceptions.length > 0;
  }

  /** Writes the standard Color out as a value and exceptions the creator can then change. */
  customizeColor() {
    const color = this.columns.color;
    color.initialValue = STANDARD_COLOR_RULE.initialValue;
    color.exceptions = STANDARD_COLOR_RULE.exceptions.map(e => ({...e}));
    this.emit();
  }

  cardsUsing(key: ColumnKey, option: CardOption): number {
    if (key === 'color') return 0;
    return this.deck.filter(card => (key === 'rank' ? card.value : card.suit) === option.id).length;
  }

  addOption(key: ColumnKey) {
    const column = this.columns[key];
    const id = Math.max(FIRST_OWN_OPTION_ID - 1, ...column.options.map(o => o.id)) + 1;
    const taken = new Set(column.options.map(o => o.name.toLowerCase()));
    let n = column.options.length + 1;
    while (taken.has(`choice ${n}`)) n++;
    column.options.push({id, name: `Choice ${n}`, number: Math.max(0, ...column.options.map(o => o.number ?? 0)) + 1});
    this.afterOptionsChange(key);
  }

  /** Standard choices the game removed, offered to add back (they keep their standard id and picture). */
  missingStandard(key: ColumnKey): CardOption[] {
    const have = new Set(this.columns[key].options.map(o => o.id));
    return STANDARD_OPTIONS[key].filter(o => !have.has(o.id));
  }

  addStandardBack(key: ColumnKey, option: CardOption) {
    const column = this.columns[key];
    const taken = column.options.some(o => o.name.toLowerCase() === option.name.toLowerCase());
    column.options.push({...option, name: taken ? `${option.name} (standard)` : option.name});
    this.afterOptionsChange(key);
  }

  removeOption(key: ColumnKey, index: number) {
    const column = this.columns[key];
    const option = column.options[index];
    const used = this.cardsUsing(key, option);
    if (used > 0) {
      if (!confirm(`${used} ${used === 1 ? 'card' : 'cards'} in the deck ${used === 1 ? 'is' : 'are'} ` +
        `"${option.name}". Remove the choice and ${used === 1 ? 'that card' : 'those cards'}?`)) return;
      this.deck = this.deck.filter(card => (key === 'rank' ? card.value : card.suit) !== option.id);
      this.closeForm();
    }
    column.options.splice(index, 1);
    this.afterOptionsChange(key);
  }

  dropOption(key: ColumnKey, event: CdkDragDrop<unknown>) {
    if (event.previousIndex === event.currentIndex) return;
    moveItemInArray(this.columns[key].options, event.previousIndex, event.currentIndex);
    this.afterOptionsChange(key);
  }

  private afterOptionsChange(key: ColumnKey) {
    const column = this.columns[key];
    // Suit and Color choices count by their place in the list (what sorting by them follows).
    if (!this.showsNumbers(key)) column.options.forEach((o, i) => o.number = i + 1);
    if (key === 'suit') {
      const have = new Set(column.options.map(o => o.id));
      this.tickedSuits = new Set([...this.tickedSuits].filter(id => have.has(id)));
    }
    this.emit();
  }

  setOff(key: ColumnKey, off: boolean) {
    this.columns[key].off = off;
    this.emit();
  }

  // ---------- what a card has: the game's own card variables ----------

  addVariable() {
    const ids = [...this.cardVariables, ...this.otherVariables].map(v => v.id);
    const id = ids.length ? Math.max(...ids) + 1 : 1;
    // A name nothing else of the game has (v0.49: one name, one thing)
    const taken = (name: string) => !!this.uses.nameTakenBy(name, '/variables/-', this.layNames, VariableScopeEnum.Card);
    let name = 'Points';
    for (let n = 2; taken(name); n++) name = `Points_${n}`;
    this.cardVariables.push({
      id, name, type: VariableTypeEnum.Number, scope: VariableScopeEnum.Card, initialValue: '0', options: [],
      exceptions: [], visibility: {audiences: [AudienceEnum.All], playerIds: [], teamIds: []},
    });
    this.openValue = `variable:${id}`;
    this.emit();
    setTimeout(() => document.querySelector(`[data-focus="variable:${id}"]`)?.scrollIntoView({block: 'nearest', behavior: 'smooth'}));
  }

  removeVariable(index: number) {
    const [removed] = this.cardVariables.splice(index, 1);
    for (const card of this.deck) if (card.values) delete card.values[removed.id];
    delete this.tickedChoices[removed.id];
    this.emit();
  }

  onTypeChange(variable: VariableDefinition) {
    switch (variable.type) {
      case VariableTypeEnum.Number:
        variable.initialValue = '0';
        break;
      case VariableTypeEnum.Boolean:
        variable.initialValue = 'false';
        break;
      case VariableTypeEnum.Enum:
        if (variable.options.length === 0) {
          this.addChoice(variable, false);
          this.addChoice(variable, false);
        }
        variable.initialValue = variable.options[0].name;
        break;
    }
    this.emit();
  }

  addChoice(variable: VariableDefinition, emit = true) {
    const id = Math.max(0, ...variable.options.map(o => o.id)) + 1;
    variable.options.push({id, name: 'Choice ' + id});
    if (emit) this.emit();
  }

  /** A renamed choice keeps the cards that were given it by hand. */
  renameChoice(variable: VariableDefinition, option: VariableOption, name: string) {
    const before = option.name;
    option.name = name;
    for (const card of this.deck) if (card.values?.[variable.id] === before) card.values[variable.id] = name;
    if (variable.initialValue === before) variable.initialValue = name;
    this.emit();
  }

  removeChoice(variable: VariableDefinition, index: number) {
    const [removed] = variable.options.splice(index, 1);
    this.tickedChoices[variable.id]?.delete(removed.id);
    this.emit();
  }

  dropChoice(variable: VariableDefinition, event: CdkDragDrop<unknown>) {
    if (event.previousIndex === event.currentIndex) return;
    moveItemInArray(variable.options, event.previousIndex, event.currentIndex);
    this.emit();
  }

  addException(target: { exceptions?: { when: string, value: string }[] }) {
    (target.exceptions ??= []).push({when: '', value: ''});
    this.emit();
  }

  /** Which one it is in the game (the first: 1). One that doesn't say yet for which cards it is isn't in the game: "new". */
  whichException(target: { exceptions?: { when: string }[] }, index: number): number | 'new' {
    const written = (it: { when: string }) => !!it.when.trim();
    return written(target.exceptions[index]) ? target.exceptions.slice(0, index + 1).filter(written).length : 'new';
  }

  removeException(target: { exceptions?: { when: string, value: string }[] }, index: number) {
    target.exceptions.splice(index, 1);
    this.emit();
  }

  playersSee(variable: VariableDefinition): boolean {
    return (variable.visibility?.audiences ?? []).includes(AudienceEnum.All);
  }

  setPlayersSee(variable: VariableDefinition, see: boolean) {
    variable.visibility = {audiences: see ? [AudienceEnum.All] : [], playerIds: [], teamIds: []};
    this.emit();
  }

  /** How many cards have a value typed by hand for this variable. */
  pinCount(variable: VariableDefinition): number {
    return this.deck.filter(card => card.values?.[variable.id] !== undefined).length;
  }

  // ---------- the cards ----------

  /** The game's own Choice card variables: their choices can be ticked when adding cards. */
  get choiceVariables(): VariableDefinition[] {
    return this.cardVariables.filter(v => v.type === VariableTypeEnum.Enum && v.options.length > 0);
  }

  toggleSuit(id: number, on: boolean) {
    on ? this.tickedSuits.add(id) : this.tickedSuits.delete(id);
  }

  isChoiceTicked(variable: VariableDefinition, option: VariableOption): boolean {
    return this.tickedChoices[variable.id]?.has(option.id) ?? false;
  }

  toggleChoice(variable: VariableDefinition, option: VariableOption, on: boolean) {
    const ticked = this.tickedChoices[variable.id] ??= new Set<number>();
    on ? ticked.add(option.id) : ticked.delete(option.id);
  }

  /**
   * Adds the cards of one value: one per ticked suit (a Joker, or any value when no suit is ticked, is a card
   * without a suit), times every combination of the ticked choices of the game's own Choice card variables.
   */
  addCards(rank: CardOption | null) {
    this.adding = true; // open so far because there were no cards: the first one must not close it
    this.addHint = '';
    const value = rank?.id ?? 1;
    const suitColumn = this.columns.suit;
    const hasNoSuit = suitColumn.off || suitColumn.options.some(o => o.id === NO_SUIT_ID);
    let suits = suitColumn.off ? [] : suitColumn.options.filter(o => this.tickedSuits.has(o.id)).map(o => o.id);
    if (rank?.id === JOKER_ID && hasNoSuit) suits = [NO_SUIT_ID];
    if (suits.length === 0) {
      if (!hasNoSuit) {
        this.addHint = `Tick at least one ${suitColumn.name.toLowerCase()} first.`;
        return;
      }
      suits = [NO_SUIT_ID];
    }

    let combos: Record<number, string>[] = [{}];
    for (const variable of this.choiceVariables) {
      const ticked = variable.options.filter(o => this.isChoiceTicked(variable, o));
      if (ticked.length === 0) continue;
      combos = combos.flatMap(combo => ticked.map(o => ({...combo, [variable.id]: o.name})));
    }

    for (const suit of suits)
      for (const combo of combos) {
        const card = new DeckCard(value, suit);
        // With Rank switched off a card has no rank to show: it gets no standard picture (that would be an Ace,
        // the first rank, which every card still stores underneath) and shows its name until it gets a picture.
        const face = this.pictureForNew(card) ?? (rank ? undefined : 'none');
        if (face) card.face = face;
        const twins = this.deck.filter(other => other.value === card.value && other.suit === card.suit);
        if (twins.length && twins[0].behind && twins.every(other => other.behind === twins[0].behind)) card.behind = twins[0].behind;
        if (twins[0]?.showName !== undefined && twins.every(other => other.showName === twins[0].showName)) card.showName = twins[0].showName;
        if (Object.keys(combo).length) card.values = {...combo};
        this.deck.push(card);
      }
    this.emit(true);
  }

  /**
   * The picture a card just added starts with, so it isn't a blank card when its kind already has one: what the
   * cards like it in the deck show (same rank, suit and name; most of them, so one card changed by hand doesn't
   * decide), else the game's picture named like it. Undefined: its standard picture.
   */
  private pictureForNew(card: DeckCard): string | undefined {
    const named = this.pictureMatch(card).id;
    const twins = this.deck.filter(other => other.value === card.value && other.suit === card.suit
      && (other.name?.trim() ?? '') === (card.name?.trim() ?? ''));
    if (twins.length === 0) return named ? 'pic:' + named : undefined;
    const counts = new Map<string, number>();
    for (const twin of twins) counts.set(twin.face ?? '', (counts.get(twin.face ?? '') ?? 0) + 1);
    const most = Math.max(...counts.values());
    const leading = [...counts].filter(([, count]) => count === most).map(([face]) => face);
    return (named && leading.includes('pic:' + named) ? 'pic:' + named : leading[0]) || undefined;
  }

  // ---- v0.61: the same cards as one

  select(tile: CardTile, click?: Event) {
    if (!this.beside() && click) this.keepInPlace((click.currentTarget as HTMLElement).closest<HTMLElement>('.deck-card')!);
    this.edit(this.selected === tile ? null : tile.card);
    this.pictureFilter = '';
    this.rebuildPictureOptions();
  }

  /** Opens the form of this card and the ones shown with it, or closes it. */
  edit(card: DeckCard | null) {
    this.closeForm();
    this.editing = new Set(card ? [card] : []);
    this.followTiles(true);
  }

  private closeForm() {
    this.editing = new Set();
    this.selected = null;
    this.editorNote = '';
  }

  /** Works out the tiles again; the same cards are edited as before (without those that are gone). joined: their form is left. */
  private followTiles(joined = false) {
    const {groups, different, edited, twins} = shownGroups(this.deck, this.variableIds(), this.grouping, this.editing, joined);
    this.different = different;
    this.sameAsNow = twins;
    this.tiles = groups.map(group => {
      const view = this.views[group.places[0]], count = group.cards.length;
      return {...group, card: group.cards[0], view, count, said: count > 1 ? `${view.name}, ${count} cards` : view.name};
    });
    this.selected = edited && this.tiles[groups.indexOf(edited)];
    this.editing = new Set(edited?.cards);
    if (joined) this.manyNote = '';
  }

  /** The checkbox is only there while the deck has the same card twice. */
  get canGroup(): boolean {
    return this.different < this.deck.length;
  }

  /** "511 cards, 31 different". */
  get deckLine(): string {
    const cards = this.deck.length;
    return cards === 1 ? '1 card' : `${cards} cards, ${this.different === 1 ? 'all the same' : this.canGroup ? `${this.different} different` : 'all different'}`;
  }

  setGrouping(on: boolean) {
    this.grouping = on;
    try { localStorage.setItem(GROUPING, on ? 'on' : 'off'); } catch { /* storage full or blocked */ }
    // Of a group its first card stays open, and in view: around it there are many more cards now, or fewer
    this.edit(this.selected?.card ?? null);
    if (this.selected) afterNextRender(() => this.host.querySelector('.deck-card.selected')?.scrollIntoView({block: 'nearest'}), {injector: this.injector});
  }

  /** How many other cards the ones being edited are the same as by now: they join when the form is left. */
  sameAsNow = 0;

  // ---- how many of a card

  /** The number typed for How many can't be. */
  manyNote = '';

  /** What is said under How many. */
  get countNote(): string {
    return this.manyNote || (this.selected!.count >= this.mostOfThis ? `The deck is full: ${MOST} cards at most.` : '');
  }

  /** So many of the cards being edited the deck can hold. */
  get mostOfThis(): number {
    const count = this.selected?.count ?? 0;
    return count + Math.max(0, MOST_CARDS - this.deck.length);
  }

  /** What is wrong with a number typed for How many, or nothing. */
  private wrongCount(typed: string): string {
    const number = Number(typed), most = this.mostOfThis;
    if (!typed.trim()) return '';
    if (!Number.isInteger(number) || number < 1) return 'A whole number, 1 or more. Remove takes them out of the deck.';
    return number <= most ? '' : `A deck has ${MOST} cards at most: ${most.toLocaleString('en')} of this one fit.`;
  }

  typeCount(typed: string) {
    this.manyNote = this.wrongCount(typed);
  }

  /** The number is typed: the deck gets so many of this card. A wrong one is said, and the field shows the real one again. */
  setCount(field: HTMLInputElement) {
    this.manyNote = this.wrongCount(field.value);
    if (field.value.trim() && !this.manyNote) this.makeCount(Number(field.value));
    field.value = `${this.selected?.count ?? ''}`;
  }

  makeCount(count: number) {
    const tile = this.selected;
    if (!tile || count === tile.count || count < 1 || count > this.mostOfThis) return;
    const {deck, added} = withCount(this.deck, tile, count);
    this.deck = deck;
    this.editing = new Set([...tile.cards, ...added]);
    this.manyNote = '';
    this.emit();
  }

  /**
   * A form open further up closes when another card is clicked, and everything under it moves up: the page follows, so the
   * clicked card stays under the finger. Where its own form would open out of sight, the card goes to the top.
   */
  private keepInPlace(card: HTMLElement) {
    const page = this.host.closest<HTMLElement>('.page');
    if (!page) return;
    const before = card.getBoundingClientRect().top;
    afterNextRender(() => {
      page.scrollTop += card.getBoundingClientRect().top - before;
      const form = this.host.querySelector('.card-editor')?.getBoundingClientRect();
      const seen = page.getBoundingClientRect();
      if (form && form.top + Math.min(form.height, FORM_SEEN) > seen.bottom) card.scrollIntoView({block: 'start', behavior: 'smooth'});
    }, {injector: this.injector});
  }

  /** The card the form shows: the first of those being edited. */
  get selectedCard(): DeckCard | null {
    return this.selected?.card ?? null;
  }

  /** Changes every card being edited. */
  private change(what: (card: DeckCard) => void) {
    this.editing.forEach(what);
    this.emit();
  }

  /** Nothing brings a card back, so more than one are asked about first. */
  removeTile(tile: CardTile, event?: Event) {
    event?.stopPropagation();
    if (tile.count > 1 && !confirm(`Remove all ${tile.count} cards "${tile.view.name}" from the deck?`)) return;
    const gone = new Set(tile.cards);
    this.deck = this.deck.filter(card => !gone.has(card));
    this.emit();
  }

  /** (Where the same cards are one, How many does this.) */
  duplicateSelected() {
    const tile = this.selected;
    if (!tile) return;
    const {deck, added} = withCount(this.deck, tile, 2);
    this.deck = deck;
    this.editing = new Set(added);
    this.emit();
  }

  clearDeck() {
    if (!confirm(`Remove all ${this.deck.length} cards from the deck?`)) return;
    this.deck = [];
    this.emit();
  }

  /** The name a card gets when it has none of its own. */
  autoName(card: DeckCard): string {
    return cardNameOf({value: card.value, suit: card.suit}, this.columns);
  }

  setName(name: string) {
    this.change(card => {
      if (name.trim()) card.name = name;
      else delete card.name;
    });
  }

  /**
   * Changes a card's rank or suit. Its picture has nothing to do with its values, so a card that showed a
   * standard picture keeps that picture.
   */
  setValue(field: 'value' | 'suit', id: number) {
    this.change(card => {
      if (card.face === undefined || card.face === null) {
        const picture = standardFace(card.value, card.suit);
        if (picture) card.face = picture;
      }
      card[field] = id;
    });
  }

  // ---------- the game's own pictures ----------

  get hasPictures(): boolean {
    return this.pictureViews.length > 0;
  }

  /** "850 KB of 3 MB": how much room the pictures kept in the game take. */
  get picturesRoom(): string {
    const used = picturesSize(this.pictures.items);
    return `${used >= 1_000_000 ? (used / 1_000_000).toFixed(1) + ' MB' : Math.round(used / 1000) + ' KB'} of ${this.picturesMaxMb} MB`;
  }

  readonly picturesMaxMb = PICTURE_LIMITS.total / 1_000_000;

  /** The first card that shows one of the game's pictures (else the first picture): what Fit, Fill and Stretch are tried on. */
  get previewCard(): CardView | null {
    return this.views.find(v => v.face?.startsWith('pic:') && this.pictures.items[v.face.slice(4)])
      ?? this.pictureViews[0]?.card ?? this.views[0] ?? null;
  }

  /**
   * Adds picture files. A file named like a card goes on every card of that name ("crimson-7.svg" on Crimson 7),
   * one named "back" becomes the back of every card; a file named like a picture the game has replaces it.
   */
  async addPictureFiles(input: HTMLInputElement) {
    const files = Array.from(input.files ?? []);
    input.value = '';
    if (files.length === 0) return;
    const problems: string[] = [];
    const added: string[] = [];
    for (const file of files) {
      const id = pictureSlug(file.name);
      try {
        if (!id) throw new Error('needs a name made of letters or digits');
        const source = await readPictureFile(file);
        const others = picturesSize(this.pictures.items) - (this.pictures.items[id]?.length ?? 0);
        if (others + source.length > PICTURE_LIMITS.total)
          throw new Error(`doesn't fit any more: a game's pictures may be ${this.picturesMaxMb} MB together`);
        if (!this.pictures.items[id] && Object.keys(this.pictures.items).length >= PICTURE_LIMITS.count)
          throw new Error(`is one too many: a game may have ${PICTURE_LIMITS.count} pictures`);
        this.pictures.items[id] = source;
        added.push(id);
      } catch (e: any) {
        problems.push(`${file.name} ${e?.message ?? 'could not be read'}.`);
      }
    }
    this.afterPicturesAdded(added, problems);
  }

  /**
   * Opens "From the app": the card pictures that ship with the app. What is picked joins the game's pictures like
   * uploaded files (on the cards named like them, "back" as the back), but the game keeps only their address.
   */
  openAppPictures() {
    const data: AppPicturesDialogData = {have: Object.values(this.pictures.items)};
    this.dialog.open<AppPicturesDialogComponent, AppPicturesDialogData, AppPicturesDialogResult>(
      AppPicturesDialogComponent, {data, autoFocus: false})
      .afterClosed().subscribe(result => {
      if (!result) return;
      const problems: string[] = [];
      const added: string[] = [];
      const hadPictures = Object.keys(this.pictures.items).length > 0;
      for (const picture of result.pictures) {
        if (Object.values(this.pictures.items).includes(picture.source)) continue;
        if (Object.keys(this.pictures.items).length >= PICTURE_LIMITS.count) {
          problems.push(`Not every picture was added: a game may have ${PICTURE_LIMITS.count} pictures.`);
          break;
        }
        // A name the game already uses for another picture: this one gets a number
        let id = picture.id;
        for (let n = 2; this.pictures.items[id] !== undefined; n++) id = `${picture.id.slice(0, 60)}-${n}`;
        this.pictures.items[id] = picture.source;
        added.push(id);
      }
      // How pictures sit on a card is the game's choice; a game without pictures takes the set's
      if (!hadPictures && added.length) this.pictures.fit = result.fit;
      this.afterPicturesAdded(added, problems);
    });
  }

  /** Pictures just joined the game: puts them on the cards named like them and says what happened. */
  private afterPicturesAdded(added: string[], problems: string[]) {
    const matched = this.matchPictures(added);
    if (added.includes('back')) this.pictures.back = 'back';
    const unmatched = added.filter(id => id !== this.pictures.back && !this.deck.some(card => card.face === 'pic:' + id));
    this.pictureProblems = problems;
    this.pictureNote = added.length === 0 ? '' :
      `${added.length} ${added.length === 1 ? 'picture' : 'pictures'} added` +
      (matched ? `, on ${matched} ${matched === 1 ? 'card' : 'cards'} named like ${added.length === 1 ? 'it' : 'them'}` : '') +
      (added.includes('back') ? ', "back" is now the back of every card' : '') + '.' +
      (unmatched.length ? ` No card is named like ${unmatched.slice(0, 6).join(', ')}${unmatched.length > 6 ? ', ...' : ''}: ` +
        'click a card and pick its picture.' : '') + this.tiesNote();
    this.emit();
  }

  /**
   * Puts these pictures on the cards they fit best (`pictureFor`: named exactly like the card, else every word of
   * the picture found on the card, its name first: "recruit.svg" on Recruit $1 ⚔1 ♥2). A card goes by the best of
   * all the game's pictures, so a new picture never replaces a better one it already has. Returns how many cards
   * got one; `pictureTies` says where two pictures fitted equally well (those cards are left for the creator).
   */
  private matchPictures(ids: string[]): number {
    let matched = 0;
    const offered = new Set(ids);
    const ties = new Map<string, string>();
    for (const card of this.deck) {
      const match = this.pictureMatch(card);
      if (match.id && offered.has(match.id)) {
        card.face = 'pic:' + match.id;
        matched++;
      } else if (!match.id && match.tied.some(id => offered.has(id))) {
        ties.set(cardNameOf(card, this.columns), match.tied.join(', '));
      }
    }
    this.pictureTies = [...ties].map(([card, tied]) => `${card}: ${tied}`);
    return matched;
  }

  /** " Two pictures fit Cannon equally well (a, b): pick one." for the note under the buttons. */
  private tiesNote(): string {
    if (!this.pictureTies.length) return '';
    const shown = this.pictureTies.slice(0, 4).join('; ') + (this.pictureTies.length > 4 ? '; ...' : '');
    return ` Pictures that fit equally well, so no card got one: ${shown}. Click the card and pick its picture.`;
  }

  /** Cards two pictures fitted equally well at the last matching ("Cannon: cannon-a, cannon-b"). */
  pictureTies: string[] = [];

  /** The picture this card fits best among the game's faces (its back left out). */
  private pictureMatch(card: DeckCard): PictureMatch {
    const ids = Object.keys(this.pictures.items).filter(id => id !== this.pictures.back);
    return pictureFor(this.pictureCard(card), ids);
  }

  /**
   * What a card tells a picture: its name, and its other values in words (rank and suit names, and every card
   * variable as the Card values table shows it; until that is loaded, the name alone).
   */
  private pictureCard(card: DeckCard): PictureCard {
    const values: string[] = [];
    for (const [column, id] of [[this.columns.rank, card.value], [this.columns.suit, card.suit]] as const)
      if (!column.off) values.push(column.options.find(o => o.id === id)?.name ?? '');
    const row = this.rowOf.get(card);
    if (row) values.push(...Object.values(row.values));
    return {name: cardNameOf(card, this.columns), ownName: !!card.name?.trim(), values: values.filter(v => v)};
  }

  /**
   * A picture is called like the card it is on, so cards of that name added later find it. One that carries
   * another name (a file called anything, a card or a choice renamed since) takes the card's name when that is
   * clear: every card showing it has the same name, no card is named like the picture, and no other picture has
   * that name. A name made of the card's words in another order is left alone: the card finds it as it is.
   * Returns old name → new name.
   */
  private namePicturesLikeTheirCards(): Map<string, string> {
    const renamed = new Map<string, string>();
    const shownOn = new Map<string, Set<string>>();
    const found = new Map<string, boolean>(); // the matcher puts it on every card that shows it
    const ids = this.variableIds(), different = new Map(this.deck.map(card => [sameText(card, ids), card]));
    for (const card of different.values()) {
      const name = pictureSlug(cardNameOf(card, this.columns));
      if (!card.face?.startsWith('pic:')) continue;
      const id = card.face.slice(4);
      if (!shownOn.has(id)) shownOn.set(id, new Set());
      shownOn.get(id)!.add(name);
      found.set(id, (found.get(id) ?? true) && this.pictureMatch(card).id === id);
    }
    for (const [id, names] of shownOn) {
      const [name] = names;
      // A picture its cards find as it is ("recruit" on Recruit $1 ⚔1 ♥2) keeps the name the creator gave it
      if (names.size !== 1 || !name || found.get(id)) continue;
      if (!this.pictures.items[id] || this.pictures.items[name]) continue;
      this.pictures.items[name] = this.pictures.items[id];
      delete this.pictures.items[id];
      if (this.pictures.back === id) this.pictures.back = name;
      for (const card of this.deck) if (card.face === 'pic:' + id) card.face = 'pic:' + name;
      renamed.set(id, name);
    }
    return renamed;
  }

  /** Goes over every picture again: for cards added or renamed after their pictures. */
  matchAllPictures() {
    const matched = this.matchPictures(Object.keys(this.pictures.items));
    this.pictureProblems = [];
    this.pictureNote = `${matched} ${matched === 1 ? 'card has' : 'cards have'} a picture named like ${matched === 1 ? 'it' : 'them'}.` +
      this.tiesNote();
    this.emit();
  }

  /** A picture for the card being edited, and for the other cards of the same name. */
  async addPictureForCard(card: DeckCard, input: HTMLInputElement) {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    const name = cardNameOf(card, this.columns);
    const id = pictureSlug(name) || pictureSlug(file.name) || 'card';
    try {
      const source = await readPictureFile(file);
      const others = picturesSize(this.pictures.items) - (this.pictures.items[id]?.length ?? 0);
      if (others + source.length > PICTURE_LIMITS.total)
        throw new Error(`doesn't fit any more: a game's pictures may be ${this.picturesMaxMb} MB together`);
      this.pictures.items[id] = source;
      for (const other of this.deck) if (cardNameOf(other, this.columns) === name) other.face = 'pic:' + id;
      this.pictureProblems = [];
      this.pictureNote = '';
    } catch (e: any) {
      this.pictureProblems = [`${file.name} ${e?.message ?? 'could not be read'}.`];
    }
    this.emit();
  }

  /** Takes a picture out of the game: the cards that showed it go back to their standard picture or their name. */
  removePicture(id: string) {
    delete this.pictures.items[id];
    for (const card of this.deck) if (card.face === 'pic:' + id) delete card.face;
    if (this.pictures.back === id) this.pictures.back = null;
    this.pictureNote = '';
    this.emit();
  }

  removeAllPictures() {
    if (!confirm(`Remove all ${this.pictureViews.length} pictures from the game?`)) return;
    for (const card of this.deck) if (card.face?.startsWith('pic:')) delete card.face;
    this.pictures = {items: {}, behind: this.pictures.behind, showName: this.pictures.showName, back: this.noBack ? NOTHING_BEHIND : null};
    this.pictureNote = '';
    this.emit();
  }

  setBack(id: string, on: boolean) {
    this.pictures.back = on ? id : null;
    this.emit();
  }

  // ---------- v0.57: what is behind the cards ----------

  /** The game's own back is one of its pictures. */
  get ownBack(): boolean {
    return !!this.pictures.back && !!this.pictures.items[this.pictures.back];
  }

  /** Face-down cards are not seen at all. */
  get noBack(): boolean {
    return this.pictures.back === NOTHING_BEHIND && !this.ownBack;
  }

  /** The table shows through this card as it is now. */
  tableUnder(card: DeckCard | CardView | null): boolean {
    return !!card && behindFace({value: card.value, suit: card.suit, behind: card.behind}, toGamePictures(this.pictures)) === NOTHING_BEHIND;
  }

  /** Cards shown together lie on the game's table as soon as it shows through one of them: so each is seen as the players see it. */
  onTable(cards: { behind?: string | null }[]): boolean {
    return cards.some(card => (card.behind || this.pictures.behind) === NOTHING_BEHIND);
  }

  /** The preview stands on the game's table when something of it shows through. */
  get previewOnTable(): boolean {
    return this.tableUnder(this.previewCard) || this.noBack || (this.ownBack && toGamePictures(this.pictures).backBehind === NOTHING_BEHIND);
  }

  /** "the usual card", "nothing", "a card in a color": what "As the game says" means now. */
  get gameBehind(): string {
    const behind = this.behindCards;
    return !behind ? 'the usual card' : behind === NOTHING_BEHIND ? 'nothing' : 'a card in a color';
  }

  setBehind(behind: string | null) {
    this.change(card => {
      if (behind) card.behind = behind; else delete card.behind;
    });
  }

  /** How many cards say themselves what is behind them (the game's choice does not reach those). */
  get ownBehind(): number {
    return this.deck.filter(card => card.behind).length;
  }

  // ---------- v0.57: names that aren't written on the cards ----------

  /** The cards (their places in the deck) that don't show their name where it would be, and those of them that show nothing at all. */
  nameless = new Set<number>();
  emptyCards: number[] = [];

  private rebuildNames() {
    const pictures = toGamePictures(this.pictures), known = !this.cardShows.length || !!this.showFacts;
    this.nameless = new Set(this.views.flatMap((view, i) => {
      const picture = cardPicture(view, pictures);
      return picture.kind === 'name' && picture.name === null ? [i] : [];
    }));
    this.emptyCards = known ? [...this.nameless].filter(i => isEmptyFace(this.views[i], pictures)) : [];
  }

  /** null: as the game says. */
  setShowName(shown: boolean | null) {
    this.change(card => {
      if (shown === null) delete card.showName; else card.showName = shown;
    });
  }

  setShowNames(shown: boolean | null) {
    this.pictures.showName = shown === false ? false : null;
    this.emit();
    this.rebuildPictureOptions();
  }

  /** How many cards say themselves whether their name shows. */
  get ownShowName(): number {
    return this.deck.filter(card => card.showName !== undefined).length;
  }

  /** What the choice does on this card as it is now. */
  nameNote(card: DeckCard): string {
    const pictures = toGamePictures(this.pictures), {kind} = cardPicture(card, pictures);
    if (kind !== 'name') return `It shows its ${kind === 'own' ? 'picture' : 'rank and suit'}, so its name isn't on it anyway.`;
    return nameShown(card, pictures) ? '' : 'Rules, messages and the lists here still use it.';
  }

  /** "Ghost, Bubble and 4 more show nothing at all": cards nobody would find on the table. */
  get emptyNote(): string {
    const names = [...new Set(this.emptyCards.map(i => this.views[i].name))], more = names.length - 3;
    if (!names.length) return '';
    const said = more > 0 ? `${names.slice(0, 3).join(', ')} and ${more} more show` : names.length === 1 ? `${names[0]} shows`
      : `${names.slice(0, -1).join(', ')} and ${names[names.length - 1]} show`;
    return `${said} nothing at all now: no picture, no value and no name.`;
  }

  setBackBehind(behind: string | null) {
    this.pictures.backBehind = behind;
    this.emit();
  }

  /** Nobody sees a face-down card any more, or each player's own back shows again. */
  hideBacks(on: boolean) {
    this.lastBack = this.ownBack ? this.pictures.back! : this.lastBack;
    this.pictures.back = on ? NOTHING_BEHIND : null;
    this.emit();
  }

  private lastBack: string | null = null;

  /** "Your picture": the back the game had, else the picture called back, else a file is asked for. */
  usePictureAsBack(file: HTMLInputElement) {
    const id = [this.lastBack, 'back'].find(one => one && this.pictures.items[one]);
    if (id) this.setBack(id, true); else file.click();
  }

  async addBack(input: HTMLInputElement) {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    try {
      const source = await readPictureFile(file);
      if (picturesSize(this.pictures.items) + source.length > PICTURE_LIMITS.total)
        throw new Error(`doesn't fit any more: a game's pictures may be ${this.picturesMaxMb} MB together`);
      let id = 'back';
      for (let n = 2; this.pictures.items[id] !== undefined; n++) id = `back-${n}`;
      this.pictures.items[id] = source;
      this.pictures.back = id;
      this.pictureProblems = [];
    } catch (e: any) {
      this.pictureProblems = [`${file.name} ${e?.message ?? 'could not be read'}.`];
    }
    this.emit();
  }

  setFit(fit: PictureFit) {
    this.pictures.fit = fit;
    this.emit();
  }

  /** What is behind the game's cards; in a game from before v0.57 the colour behind its pictures. */
  get behindCards(): string | null {
    return this.pictures.behind ?? this.pictures.background ?? null;
  }

  setBehindCards(behind: string | null) {
    this.pictures.behind = behind;
    this.pictures.background = null;
    this.emit();
  }

  /** "standard" (the picture of its value and suit), "none" (shows its name) or a picture kept from before. */
  pictureChoice(card: DeckCard): string {
    if (card.face === undefined || card.face === null || card.face === '') return 'standard';
    return card.face;
  }

  setPicture(choice: string) {
    for (const card of this.editing)
      if (choice === 'standard') delete card.face;
      else card.face = choice;
    const renamed = this.namePicturesLikeTheirCards();
    this.editorNote = [...renamed].map(([from, to]) =>
      `The picture "${from}" is now called "${to}", like its card: cards of that name added later get it by themselves.`).join(' ');
    this.emit();
  }

  /** Whether a tile of the picture grid is the card's picture now. */
  isPictureChosen(card: DeckCard, choice: string): boolean {
    const current = this.pictureChoice(card);
    if (current === choice) return true;
    // Without a standard picture "standard" and "none" look the same: only "None" is offered
    return choice === 'none' && current === 'standard' && !standardFace(card.value, card.suit);
  }

  /** The tiles shown: all of them, or the game's pictures whose name has the text typed in "Find a picture". */
  get shownPictureOptions(): PictureOption[] {
    const text = this.pictureFilter.trim().toLowerCase();
    if (!text) return this.pictureOptions;
    return this.pictureOptions.filter(option => option.choice === 'standard' || option.choice === 'none'
      || option.label === 'Kept' || option.label.toLowerCase().includes(text)
      || option.label.toLowerCase().replace(/-/g, ' ').includes(text));
  }

  toggleStandardPictures() {
    this.showStandardPictures = !this.showStandardPictures;
    this.rebuildPictureOptions();
  }

  /** The pictures the card being edited can show, each drawn on that card: its own kind first. */
  private rebuildPictureOptions() {
    const card = this.selectedCard;
    if (!card) {
      this.pictureOptions = [];
      return;
    }
    const name = cardNameOf(card, this.columns);
    const view = (face: string | undefined): CardView => ({value: card.value, suit: card.suit, name, face, behind: card.behind, showName: card.showName, isFaceUp: true});
    const options: PictureOption[] = [];
    if (standardFace(card.value, card.suit))
      options.push({choice: 'standard', label: 'Standard', hint: this.standardPictureLabel(card), card: view(undefined)});
    options.push({choice: 'none', label: 'None', hint: nameShown(card, toGamePictures(this.pictures)) ? 'No picture: it shows its name' : 'No picture', card: view('none')});
    const current = this.pictureChoice(card);
    if (this.isOtherPicture(current))
      options.push({choice: current, label: 'Kept', hint: this.pictureLabel(current), card: view(current)});
    const ids = Object.keys(this.pictures.items);
    const own = this.pictureMatch(card).id;
    ids.sort((a, b) => Number(b === own) - Number(a === own) || a.localeCompare(b, undefined, {numeric: true}));
    for (const id of ids)
      options.push({choice: 'pic:' + id, label: id, hint: id === own ? `${id}: the picture that fits this card` : id, card: view('pic:' + id)});
    if (this.showStandardPictures) {
      // Every standard card's picture: a card may show any of them, drawn in each player's own face style
      const offered = new Set(options.map(o => o.choice === 'standard' ? standardFace(card.value, card.suit) : o.choice));
      const suits = STANDARD_OPTIONS.suit.filter(o => o.id !== NO_SUIT_ID);
      const ranks = STANDARD_OPTIONS.rank.filter(o => o.id !== JOKER_ID);
      const all = [...suits.flatMap(suit => ranks.map(rank => ({face: `std:${rank.id}:${suit.id}`, label: `${rank.name} of ${suit.name}`}))),
        {face: `std:${JOKER_ID}:${NO_SUIT_ID}`, label: 'Joker'}];
      for (const {face, label} of all)
        if (!offered.has(face)) options.push({choice: face, label, hint: `Standard picture: ${label}`, card: view(face)});
    }
    this.pictureOptions = options;
  }

  /** What the "standard" choice shows for this card. */
  standardPictureLabel(card: DeckCard): string {
    return standardFace(card.value, card.suit)
      ? 'The standard picture of its value and suit'
      : 'None (it shows its name): no standard picture exists for it';
  }

  /** A picture choice that is neither standard, none nor one of the game's pictures (a standard picture kept). */
  isOtherPicture(choice: string): boolean {
    return choice !== 'standard' && choice !== 'none' && !(choice.startsWith('pic:') && !!this.pictures.items[choice.slice(4)]);
  }

  /** "Queen of Spades" for a kept standard picture ("std:12:4"). */
  pictureLabel(face: string): string {
    const match = /^std:(\d+):(\d+)$/.exec(face);
    if (face.startsWith('pic:')) return `A picture the game no longer has (${face.slice(4)})`;
    if (!match) return face;
    const rank = STANDARD_OPTIONS.rank.find(o => o.id === +match[1])?.name ?? match[1];
    const suit = STANDARD_OPTIONS.suit.find(o => o.id === +match[2])?.name ?? match[2];
    return `Standard picture: ${+match[1] === JOKER_ID ? rank : `${rank} of ${suit}`}`;
  }

  pin(card: DeckCard, variable: VariableDefinition): string {
    return card.values?.[variable.id] ?? '';
  }

  // ---- a card's own values (v0.48, the PO's deck page notes)

  /** Choice and Yes / No values are picked on a card, never typed: a card's own value is one of its answers. */
  isPicked(variable: VariableDefinition | undefined): boolean {
    return variable?.type === VariableTypeEnum.Enum || variable?.type === VariableTypeEnum.Boolean;
  }

  variableOf(id: number): VariableDefinition | undefined {
    return this.cardVariables.find(v => v.id === id);
  }

  /** The answers a card may pick, and a value typed before (a formula, an old spelling) so it is not lost. */
  pickOptions(variable: VariableDefinition, pinned = ''): string[] {
    const answers = variable.type === VariableTypeEnum.Boolean ? ['Yes', 'No']
      : (variable.options ?? []).map(o => o.name.trim()).filter(n => n);
    const typed = this.pickValue(pinned, variable);
    return typed && !answers.includes(typed) ? [...answers, typed] : answers;
  }

  /** A pin as its answer reads ("true" is Yes, "fire" is Fire); '' for none. */
  pickValue(pinned: string, variable: VariableDefinition): string {
    const text = (pinned ?? '').trim();
    if (!text) return '';
    if (variable.type === VariableTypeEnum.Boolean) {
      if (['yes', 'true', '1', 'on'].includes(text.toLowerCase())) return 'Yes';
      if (['no', 'false', '0', 'off'].includes(text.toLowerCase())) return 'No';
      return text;
    }
    return (variable.options ?? []).find(o => o.name.trim().toLowerCase() === text.toLowerCase())?.name.trim() ?? text;
  }

  /** A card's own value that is none of its answers (written before, or by hand in the JSON), else ''. */
  notAnAnswer(card: DeckCard, variable: VariableDefinition): string {
    const typed = this.pickValue(this.pin(card, variable), variable);
    return typed && !this.pickOptions(variable).includes(typed) ? typed : '';
  }

  /** The value a card gets from the shared value (its variable's formula and exceptions), as the table shows it. */
  shared(card: DeckCard, variable: VariableDefinition): string {
    if (this.pin(card, variable)) return '';
    return this.rowOf.get(card)?.values[variable.id] ?? '';
  }

  /**
   * What is wrong with a value, said at its box. A card's own value (card given): its whole-number check while
   * typing, then the Card values problem about it. The shared value (no card): the problem the variable's
   * formula or exceptions gave.
   */
  valueProblem(variable: VariableDefinition | undefined, card?: DeckCard, typing?: string): string {
    if (!variable) return '';
    const text = (typing ?? (card ? this.pin(card, variable) : '')).trim();
    if (card && text && variable.type === VariableTypeEnum.Number && !/^-?\d+$/.test(text) && !/[.()+\-*\/<>=]/.test(text))
      return `"${text}" is not a whole number or a formula (e.g. 3, or this.Strength * 2).`;
    const pins = new Set(this.deck.map(c => this.pin(c, variable).trim()).filter(p => p));
    const about = this.cardTable.problems.find(p => p.startsWith(`Card variable "${variable.name}"`));
    if (!about) return '';
    // Whose problem: a value typed on a card names it in quotes; otherwise the shared value failed
    const typed = [...pins].some(pin => about.includes(`"${pin}"`));
    if (!card) return typed ? '' : about;
    return text && about.includes(`"${text}"`) && about.includes(` for the ${cardNameOf(card, this.columns)}:`) ? about : '';
  }

  /** Types a value for the cards being edited (pins it); an empty value lets the variable's formula decide again. */
  setPin(variableId: number, value: string) {
    this.change(card => this.pinOn(card, variableId, value));
  }

  private pinOn(card: DeckCard, variableId: number, value: string) {
    const trimmed = (value ?? '').trim();
    if (trimmed === '') {
      if (card.values) delete card.values[variableId];
    } else {
      (card.values ??= {})[variableId] = trimmed;
    }
  }

  isPinned(row: CardRow, variableId: number): boolean {
    return row.card.values?.[variableId] !== undefined;
  }

  setRowPin(row: CardRow, variableId: number, value: string) {
    this.pinOn(row.card, variableId, value);
    this.emit();
  }

  isEdited(row: CardRow): boolean {
    return this.editing.has(row.card);
  }

  // ---------- keeping the game and the table up to date ----------

  /** Hands the game the page's current state and asks for the card values again. */
  emit(joined = false) {
    // Before anything is shown or saved: a card or choice renamed takes its picture's name along
    this.namePicturesLikeTheirCards();
    this.followCards();
    this.rebuildViews(joined);
    this.changed.emit(this.result());
    this.refreshes.next();
  }

  private result(): EditDeckResult {
    const game = this.cardSide();
    this.followNames();
    return {...game, cardShows: this.cardShows.length ? this.cardShows : null};
  }

  private cardSide(): Omit<EditDeckResult, 'cardShows'> {
    return {
      startingDeck: this.cleanDeck(),
      cardColumns: columnsToSettings({
        rank: this.withFreeName(this.columns.rank), suit: this.withFreeName(this.columns.suit),
        color: this.withFreeName(this.columns.color),
      }),
      variables: [...this.otherVariables, ...this.cardVariables.map(v => ({
        ...v,
        name: this.freeName(v),
        options: v.type === VariableTypeEnum.Enum ? v.options : [],
        exceptions: (v.exceptions ?? []).filter(e => e.when.trim()),
      }))],
      pictures: this.cleanPictures(),
    };
  }

  /** The pictures as the game keeps them: null when they say nothing, and only what differs from the usual. */
  private cleanPictures(): GamePictureSettings | null {
    return tidyPictures(this.pictures);
  }

  /** The deck as the game keeps it: no empty names, and typed values only for card variables that still exist. */
  private cleanDeck(): DeckCard[] {
    const ids = this.variableIds();
    return this.deck.map(card => keptCard(card, ids));
  }

  private variableIds(): Set<number> {
    return new Set(this.cardVariables.map(v => v.id));
  }

  private rebuildViews(joined = false) {
    this.followFacts();
    const facts = this.showFacts;
    this.views = this.deck.map((card, i) => ({
      value: card.value, suit: card.suit, name: cardNameOf(card, this.columns), face: card.face, behind: card.behind, showName: card.showName, isFaceUp: true,
      shows: facts?.cards[i]?.filter(v => !facts.hidden[i]?.includes(v.id)), words: this.wordsOf(card),
    }));
    this.followTiles(joined);
    this.rebuildNames();
    this.rebuildShows();
    const uses = new Map<string, number>();
    for (const card of this.deck)
      if (card.face?.startsWith('pic:')) uses.set(card.face.slice(4), (uses.get(card.face.slice(4)) ?? 0) + 1);
    this.pictureViews = Object.keys(this.pictures.items).sort().map(id => ({
      id, cards: uses.get(id) ?? 0, card: {value: 0, suit: 0, name: id, face: 'pic:' + id, isFaceUp: true},
    }));
    this.rebuildPictureOptions();
  }

  /** Asks the server for every card variable's value on every deck card (the same engine as the game). */
  private async refreshCardValues() {
    this.refreshShows();
    if (this.cardVariables.length === 0 || this.deck.length === 0) {
      this.requestNo++;
      this.cardTable = {loading: false, columns: [], rows: [], problems: []};
      this.rowOf.clear();
      return;
    }
    const requestNo = ++this.requestNo;
    this.cardTable.loading = true;
    const {pictures, ...game} = this.result(), asked = [...this.deck];
    const result = await this.checker.cardValues({players: this.players, ...game});
    if (requestNo !== this.requestNo) return; // a newer edit asked again
    const copies = new Map<string, number>();
    const total = new Map<string, number>();
    for (const card of result.cards) total.set(card.name, (total.get(card.name) ?? 0) + 1);
    this.cardTable = {
      loading: false,
      columns: result.variables,
      rows: result.cards.map(card => {
        const copy = (copies.get(card.name) ?? 0) + 1;
        copies.set(card.name, copy);
        // Copies of the same card are told apart by number: they can have different typed values.
        return {card: asked[card.index], name: (total.get(card.name) ?? 0) > 1 ? `${card.name} #${copy}` : card.name, values: card.values};
      }),
      problems: result.problems,
    };
    this.rowOf = new Map(this.cardTable.rows.map(row => [row.card, row]));
    this.rebuildShows();
  }

  // ---------- v0.55: the values on the cards ----------

  onShowsChanged(shows: CardShow[]) {
    this.cardShows = shows;
    this.emit();
  }

  letPlayersSee(id: number) {
    const variable = this.cardVariables.find(v => v.id === id);
    if (variable) this.setPlayersSee(variable, true);
  }

  /** How a card variable (or Rank, Suit, Color) is shown on the cards ("Filled shape"), or null. */
  lookOf(thing: VariableDefinition | ResolvedColumn): string | null {
    const show = this.showOf(thing);
    return show ? LOOKS[settingsOf(show).look].name : null;
  }

  /** The value on the cards that is this one as it is, else one that works something out of it (this.Attack + 1). */
  private showOf(thing: VariableDefinition | ResolvedColumn): CardShow | undefined {
    const formula = `this.${this.freeNames.get(thing) ?? thing.name}`.toLowerCase();
    const parts = (show: CardShow): string[] => show.value.toLowerCase().match(/this\.[\p{L}\p{N}_]+/gu) ?? [];
    return this.cardShows.find(show => show.value.trim().toLowerCase() === formula) ?? this.cardShows.find(show => parts(show).includes(formula));
  }

  // ---- v0.61: which of them a card has

  /** Whom each value was picked for, so a pick follows its card to a new name. */
  private readonly picks = new Map<number, Picks<DeckCard>>();

  private followCards() {
    this.cardShows = this.cardShows.map(show => followCards(show, this.deck, card => cardNameOf(card, this.columns), this.picks));
  }

  isOn(show: CardShow, card: DeckCard): boolean {
    return isOnCard(show, cardNameOf(card, this.columns));
  }

  showName(show: CardShow): string {
    return this.showsPart()?.nameOf(show) ?? show.value;
  }

  /** Puts a value on this card, or takes it off: it is then on the cards picked for it. */
  putOnCard(show: CardShow, card: DeckCard) {
    const next = putOn(show, cardNameOf(card, this.columns), !this.isOn(show, card), this.views.map(view => view.name));
    this.cardShows = this.cardShows.map(one => one === show ? next : one);
    this.emit();
  }

  /** The card shows as many as it can: what is not on it can't be put there, and what comes after them is left out. */
  isFullFor(show: CardShow, card: DeckCard): boolean {
    const name = cardNameOf(card, this.columns);
    return this.isOn(show, card) ? leftOutOn(this.cardShows, show, [name]).length > 0 : !withRoom(this.cardShows, isState(show), [name]).length;
  }

  /** What to say about it beside them, or nothing. */
  fullNote(card: DeckCard): string {
    const full = this.cardShows.filter(show => this.isFullFor(show, card));
    return !full.length ? '' : `A card shows ${full.some(isState) ? `${MOST_STATES} states` : `${MOST_VALUES} values`} at most: take another one off to make room for ${this.showName(full[0])}.`;
  }

  /** A card's rank and suit in words. */
  private wordsOf(card: DeckCard): string {
    const word = (column: ResolvedColumn, id: number) => column.off ? '' : column.options.find(option => option.id === id)?.name ?? '';
    return `${word(this.columns.rank, card.value)} ${word(this.columns.suit, card.suit)}`;
  }

  /** From a card variable to how it is shown: its settings, or the library when it is not on the cards yet. */
  openShow(variable: VariableDefinition) {
    const source = this.showSources.find(s => s.id === variable.id);
    if (!source) return;
    this.tab = 'on';
    const show = this.showOf(variable);
    if (show) this.showsPart()?.select(show.id); else this.showsPart()?.open(source);
  }

  /** The formulas of the values follow a card variable (or Rank, Suit, Color) to its new name. */
  private followNames() {
    for (const thing of [...this.cardVariables, this.columns.rank, this.columns.suit, this.columns.color]) {
      const from = this.shownNames.get(thing), to = (this.freeNames.get(thing) ?? thing.name).trim();
      if (!to || from === to) continue;
      this.shownNames.set(thing, to);
      if (!from) continue;
      // A player or a cell may have a variable of the same name: player.Health is not this card's
      const shared = this.otherVariables.some(v => v.name.trim().toLowerCase() === from.toLowerCase());
      const name = new RegExp(`(?<=${shared ? '\\bthis\\s*' : ''}\\.\\s*)${from.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}(?![\\p{L}\\p{N}_])`, 'giu');
      this.cardShows = this.cardShows.map(show => {
        const next = {...show};
        for (const key of ['value', 'normal', 'full', 'empty', 'when'] as const) if (next[key]) next[key] = next[key]!.replace(name, () => to);
        return next;
      });
    }
  }

  /** What can be shown, and what the deck's cards on this page draw. */
  private rebuildShows() {
    const start = (id: number) => this.deck.map(card => this.rowOf.get(card)?.values[id]);
    this.showSources = [
      ...this.cardVariables.map((v): ShowSource => ({
        formula: `this.${this.freeNames.get(v) ?? v.name}`, id: v.id, name: v.shownAs?.trim() || this.shownPlaceholder(v.name), min: v.min ?? null, max: v.max ?? null,
        kind: v.type === VariableTypeEnum.Boolean ? 'yes' : v.type === VariableTypeEnum.Enum ? 'choice' : 'number',
        seen: this.playersSee(v), values: start(v.id),
      })),
      ...this.keys.map(key => this.columns[key]).filter(column => !column.off).map((column): ShowSource => ({
        formula: `this.${this.freeNames.get(column) ?? column.name}`, id: null, name: column.shownAs?.trim() || this.shownPlaceholder(column.name),
        min: null, max: null, kind: 'choice', seen: !column.hidden, values: [],
      })),
    ];
    this.deckShows = this.cardShows.map(show => readyShow({show, name: ''}));
    this.wrongValues = new Set([
      ...this.keys.filter(key => !this.columns[key].off && this.nameClash(this.columns[key])).map(key => `cardColumn:${key}`),
      ...this.cardVariables.filter(v => this.nameClash(v) || this.valueProblem(v)).map(v => `variable:${v.id}`),
    ]);
  }

  private showRequest = 0;
  /** The cards `showFacts` tells of, in its order. */
  private factsOf: readonly DeckCard[] = [];

  /** What was told of a card goes with it when its place in the deck changes (of a card that is new since: nothing yet). */
  private followFacts() {
    const was = this.factsOf, facts = this.showFacts;
    this.factsOf = [...this.deck];
    if (!facts || was.length === this.deck.length && this.deck.every((card, i) => card === was[i])) return;
    const places = new Map(was.map((card, i) => [card, i])), told = <T>(list: T[]) => this.deck.map(card => list[places.get(card) ?? -1]);
    this.showFacts = {...facts, cards: told(facts.cards), hidden: told(facts.hidden)};
  }

  private async refreshShows() {
    const request = ++this.showRequest;
    const ask = this.shownBy();
    const asked = [...this.deck];
    const facts = ask && this.cardShows.length && this.deck.length ? await ask(this.result()) : null;
    if (request !== this.showRequest) return; // a newer edit asked again
    this.showFacts = facts;
    this.factsOf = asked;
    this.rebuildViews();
  }
}
