import {VariantsBarComponent} from "./variants-bar/variants-bar.component";
import {GameVariantsService} from "../shared/services/game-variants.service";
import {BoardSettings, normalizeBoard} from "../shared/functions/board-size";
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {AfterViewInit, ChangeDetectorRef, Component, OnDestroy, OnInit, ViewChild, inject, DestroyRef, viewChild} from '@angular/core';
import {GridComponent} from "../_reusable-components/grid/grid.component";
import {MatIconButton} from "@angular/material/button";
import {
  AbstractControl,
  FormArray,
  FormBuilder,
  FormControl,
  FormGroup,
  FormsModule,
  ReactiveFormsModule
} from "@angular/forms";
import {MatIcon} from "@angular/material/icon";
import {ImportRulesComponent} from "./import-rules/import-rules.component";
import {AddToLibraryComponent} from "./add-to-library/add-to-library.component";
import {LibraryService} from "../shared/services/library.service";
import {LibraryPick, LibraryPickerComponent} from "../shared/components/library-picker/library-picker.component";
import {AiChatComponent} from "./ai-chat/ai-chat.component";
import {MatDialog} from "@angular/material/dialog";
import {MatCheckbox} from "@angular/material/checkbox";

import {CardComponent} from "../_reusable-components/card/card.component";
import {ActivatedRoute, ParamMap, Router} from "@angular/router";
import {RuleComponent} from "../_reusable-components/rule/rule.component";
import {CdkDragDrop, CdkDropList, DragDropModule, moveItemInArray} from '@angular/cdk/drag-drop';
import {RuleDragDropService} from "../_reusable-components/rule/rule-drag-drop.service";
import {
  copyToClipboard,
  filterDictBySize,
  getEnumValues,
  JsonToForm,
  recreateFormArray
} from '../shared/functions/global';
import {EditDeckComponent, EditDeckData, EditDeckResult} from "./edit-deck/edit-deck.component";
import {visibilityOptions} from './namespace/constants/visibility-options';
import {GridItem, isPlainCell, newCell} from "./namespace/classes/grid-item";
import {VisibilityOption} from "./namespace/classes/visibility-option";

import {ManualTrigger} from "./namespace/classes/manual-trigger";
import {
  AddEditManualTriggerComponent,
  ManualTriggersResult
} from "./add-edit-manual-trigger/add-edit-manual-trigger.component";

import {MatTooltip} from "@angular/material/tooltip";
import {CssStyle} from "../shared/models/classes/css-style";
import {CssStyleEnum} from "../shared/models/enums/css-style.enum";
import {UserInfo} from "../shared/models/classes/user-info";
import {SignalRService} from "../shared/services/signalr.service";
import {NavComponent} from "../_reusable-components/nav/nav.component";
import {Game} from "./namespace/classes/game";
import {EditPlayersComponent} from "./edit-players/edit-players.component";
import {perspectiveOptions} from "./namespace/constants/perspective-options";
import {Player} from "./namespace/classes/player";
import {PerspectiveOption} from "./namespace/classes/perspective-option";
import {playersColors} from "../shared/models/enums/color.enum";
import {VisibilityEnum} from "./namespace/enums/visibility.enum";
import {TestGameComponent, TestGameData} from "./test-game/test-game.component";
import {GameTest} from "./namespace/classes/game-test";
import {EditModulesComponent, EditModulesData, EditModulesResult} from "./edit-modules/edit-modules.component";
import {CatalogService} from "../shared/services/catalog.service";
import {combineLatest, debounceTime, distinctUntilChanged, map, take} from "rxjs";
import {Team} from "./namespace/classes/team";
import {CheckSeverityEnum, GameCheckService} from "../shared/services/game-check.service";
import {GameCards} from "./namespace/classes/decks";
import {GameChecksDialogComponent} from "./game-checks-dialog/game-checks-dialog.component";
import {EditVariablesComponent, EditVariablesData, EditVariablesResult} from "./edit-variables/edit-variables.component";
import {VariableDefinition, VariableScopeEnum, variableScopeOptions, variableTypeOptions} from "./namespace/classes/variable";
import {EditPermissionsComponent, EditPermissionsData} from "./edit-permissions/edit-permissions.component";
import {emptyPermissions, MovePermissionSettings} from "./namespace/classes/move-permission";
import {SectionHostComponent} from "./section-host/section-host.component";
import {AppearancePickerComponent} from "../shared/components/appearance-settings/appearance-picker.component";
import {Appearance, ThemeService} from "../shared/services/theme.service";
import {MatSnackBar} from "@angular/material/snack-bar";
import {LAYOUT_CHOICES} from "../_reusable-components/cell-cards/cell-layouts";
import {cellAreas, corners} from "../shared/functions/cell-areas";
import {RulesBoardComponent} from "./rules-board/rules-board.component";
import {UnappliedDialogComponent} from "./unapplied-dialog.component";
import {builderPictures, picturesFrom} from "../_reusable-components/card/card-visuals";
import {toGamePictures} from "./namespace/classes/card-pictures";
import {eachField, setFunctions, setTables} from "./import-rules/game-json";
import {EditFunctionsComponent, EditFunctionsData, EditFunctionsResult} from "./edit-functions/edit-functions.component";
import {EditTablesComponent, EditTablesData, EditTablesResult} from "./edit-tables/edit-tables.component";
import {countTableUses} from "./namespace/classes/game-table";
import {NameUsesService} from "../shared/services/name-uses.service";
import {NameChange} from "../shared/services/game-variants.service";
import {renamesBetween} from "./namespace/classes/name-changes";
import {MissingNameComponent} from "./missing-name/missing-name.component";
import {MissingNameService} from "../shared/services/missing-name.service";
import {BuilderNames} from "./missing-name/builder-names";
import {dropApprovedTags} from "./namespace/classes/name-creators";

/** The builder's pages, in menu order. */
export type BuilderSection =
  'board' | 'deck' | 'players' | 'variables' | 'tables' | 'functions' | 'permissions' | 'rules' | 'buttons' | 'features' | 'look' |
  'test' | 'checks' | 'import';

interface SectionLink {
  id: BuilderSection;
  label: string;
  icon: string;
  count?: string;
}

@Component({
  selector: 'app-create-game',
  imports: [
    GridComponent,
    VariantsBarComponent,
    MatIconButton,
    ReactiveFormsModule,
    MatIcon,
    EditDeckComponent,
    RuleComponent,
    FormsModule,
    MatTooltip,
    NavComponent,
    DragDropModule,
    SectionHostComponent,
    AppearancePickerComponent,
    RulesBoardComponent,
    MissingNameComponent,
  ],
  templateUrl: './create-game.component.html',
  styleUrls: ['./create-game.component.scss', './create-game-pages.component.scss', './create-game-narrow.component.scss']
})
export class CreateGameComponent implements OnInit, AfterViewInit, OnDestroy {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private fb = inject(FormBuilder);
  private signalrService = inject(SignalRService);
  private dialog = inject(MatDialog);
  library = inject(LibraryService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  dragDropService = inject(RuleDragDropService);
  private cdr = inject(ChangeDetectorRef);
  private catalogService = inject(CatalogService);
  private checker = inject(GameCheckService);
  private snackBar = inject(MatSnackBar);
  readonly variants = inject(GameVariantsService);
  private nameUses = inject(NameUsesService);
  private missingNames = inject(MissingNameService);

  /**
   * v0.49: what the strip above a formula field and its small form write (a missing name made where it is typed):
   * into the open page's draft when it is that page's own list, else into the game.
   */
  private readonly names = new BuilderNames({
    form: () => this.gameForm,
    fb: this.fb,
    variants: this.variants,
    names: this.missingNames,
    section: () => this.section,
    applyPages: () => this.applyPages,
    page: () => this.sectionHost()?.page(),
    dirty: () => this.sectionDirty,
    applyPage: () => this.applyPage(),
    goToPlace: (pointer, from) => this.goToPlace(pointer, from),
    showPage: section => this.showPage(section as BuilderSection),
    flash: key => this.flash(key),
    changed: () => this.namesChanged(),
    title: section => [...this.sectionGroups.flatMap(g => g.links), ...this.bottomLinks].find(l => l.id === section)?.label ?? section,
  });

  gameForm: FormGroup;
  visibilityOptions: VisibilityOption[] = visibilityOptions;
  perspectiveOptions: PerspectiveOption[] = perspectiveOptions
  selectedVisibilityOption: VisibilityOption = this.visibilityOptions[0];
  itemStyles: Record<number, CssStyle[]> = {};
  /** What the Deck page edits; a new object makes the page load the game again. */
  deckData: EditDeckData | null = null;
  userInfo: UserInfo
  showRoomId = false;
  players: Player[] = [];
  teams: Team[] = [];
  /**
   * What clicking a cell on the grid page does: paint its visibility (default), give it a label, place the
   * starting deck, mark it as not used, merge cells (two corners), or paint a layout and take setting.
   */
  tool: 'paint' | 'label' | 'deck' | 'unused' | 'merge' | 'layout' | 'move' = 'paint';
  /** Move tool (v0.43): the cell picked, waiting for where it goes. */
  moveFrom: number | null = null;
  /** Move tool: the square picked holds a cell too, and the person has to say what happens to it. */
  moveAsk: { from: number, to: number } | null = null;
  /** What the last move or new board size did, or why it was refused. */
  moveNote: { text: string, problems: string[], unsure: string[] } | null = null;
  /** Where each cell is named in the game (rules, buttons, permissions...), by cell number. */
  cellUses: Record<number, string[]> = {};
  boardBusy = false;
  labelText = '';

  /** Merge tool: the first corner clicked, waiting for the second. */
  mergeStart: number | null = null;

  /** Layout tool: what clicking a cell gives it. */
  layoutChoice = 'pile';
  takeChoice: 'top' | 'any' = 'top';
  /** v0.39: players who see the cards may drag them into their own order (a spread layout only). */
  reorderChoice = false;
  readonly layoutChoices = LAYOUT_CHOICES;

  /** v0.50: a Pile shows only its top card, so "Any card" makes no sense for it: choosing Pile goes back to the top card. */
  chooseLayout(layout: string) {
    this.layoutChoice = layout;
    if (layout === 'pile') this.takeChoice = 'top';
  }

  /** What the chosen layout looks like, in words. */
  get layoutHint(): string {
    const layout = LAYOUT_CHOICES.find(l => l.value === this.layoutChoice)?.description ?? '';
    return this.takeChoice === 'any' && this.layoutChoice === 'pile'
      ? 'Players pick any card but only the top one shows: choose Fan or Row for a hand.'
      : layout;
  }

  /** Turns a tool on, or back to painting visibility when it's already on. */
  setTool(tool: 'paint' | 'label' | 'deck' | 'unused' | 'merge' | 'layout' | 'move') {
    this.tool = this.tool === tool ? 'paint' : tool;
    this.mergeStart = null;
    this.moveFrom = null;
    this.moveAsk = null;
    if (this.tool === 'move') this.variants.cellUses(this.gameForm).then(uses => this.cellUses = uses);
  }

  // ---- Moving cells (v0.43): a cell's number is its place, so the server gives every mention the new number

  /** The cell a square belongs to: itself, or the merged cell that covers it. */
  private cellAt(index: number): number {
    const width = this.widthControl.value;
    for (const [first, last] of Object.entries(this.cellMerges)) {
      const f = Number(first);
      if (index !== f && Math.floor(index / width) >= Math.floor(f / width) && Math.floor(index / width) <= Math.floor(last / width)
        && index % width >= f % width && index % width <= last % width) return f;
    }
    return index;
  }

  /** "Deck (3)" or "cell 3". */
  cellName(index: number): string {
    const label = (this.gameForm.get('grid').value ?? {})[index]?.label;
    return label ? `${label} (${index})` : `cell ${index}`;
  }

  get moveHint(): string {
    if (this.moveFrom === null) return 'Tap the cell to move. Every rule, button and permission that names it follows.';
    const uses = this.cellUses[this.moveFrom]?.length ?? 0;
    return `${this.cellName(this.moveFrom)} is picked${uses ? `, used in ${uses} ${uses === 1 ? 'place' : 'places'}` : ''}. ` +
      'Now tap where it goes (tap it again to let go).';
  }

  private moveCell(square: number) {
    if (this.boardBusy) return;
    const grid = (this.gameForm.get('grid').value ?? {}) as Record<number, GridItem>;
    const index = this.cellAt(square);
    this.moveAsk = null;
    if (this.moveFrom === null) {
      if (grid[index]?.unused) {
        this.moveNote = {text: 'That square is not used: pick a cell.', problems: [], unsure: []};
        return;
      }
      this.moveFrom = index;
      this.moveNote = null;
      return;
    }
    if (index === this.moveFrom) {
      this.moveFrom = null;
      return;
    }
    // A square counts as taken when something would be lost or renamed by landing on it
    const there = grid[index];
    const taken = !there?.unused && (!!there || (this.cellUses[index]?.length ?? 0) > 0
      || this.gameForm.get('startingPosition').value === index);
    if (taken) this.moveAsk = {from: this.moveFrom, to: index};
    else this.applyMoves({[this.moveFrom]: index}, `${this.cellName(this.moveFrom)} moved to square ${index}.`);
  }

  finishMove(how: 'swap' | 'replace' | 'cancel') {
    const ask = this.moveAsk;
    this.moveAsk = null;
    if (!ask || how === 'cancel') return;
    if (how === 'swap') this.applyMoves({[ask.from]: ask.to, [ask.to]: ask.from}, `${this.cellName(ask.from)} and ${this.cellName(ask.to)} changed places.`);
    else this.applyMoves({[ask.from]: ask.to}, `${this.cellName(ask.from)} is used instead of ${this.cellName(ask.to)}.`);
  }

  /** Asks the server to move cells or resize the board, and shows what it did or why it refused. */
  private async applyMoves(moves: Record<number, number>, done: string, width?: number, height?: number) {
    if (this.boardBusy) return;
    this.boardBusy = true;
    try {
      const result = await this.variants.moveCells(this.gameForm, moves, width, height);
      this.moveFrom = null;
      if (!result) {
        this.moveNote = {text: 'The server could not be reached, so nothing was changed.', problems: [], unsure: []};
      } else if (!result.game) {
        // A cell many rules name gives one line per place: the first few say enough
        const problems = result.problems ?? [];
        this.moveNote = {
          text: 'Nothing was changed, because:', unsure: [],
          problems: problems.length > 5 ? [...problems.slice(0, 4), `...and ${problems.length - 4} more places like these.`] : problems,
        };
      } else {
        this.moveNote = {text: done, problems: [], unsure: result.unsure ?? []};
        this.fillGridStyles(this.gameForm.get('grid').value);
        this.signalrService.markGameEdited();
        this.cellUses = await this.variants.cellUses(this.gameForm);
      }
    } finally {
      this.boardBusy = false;
      this.cdr.markForCheck();
    }
  }

  onGridCellClick(index: number) {
    switch (this.tool) {
      case 'label': return this.setCellLabel(index);
      case 'unused': return this.toggleCellUnused(index);
      case 'deck': return this.setDeckCell(index);
      case 'merge': return this.mergeCells(index);
      case 'layout': return this.paintLayout(index);
      case 'move': return this.moveCell(index);
      default: return this.changeCellVisibility(index);
    }
  }

  /** Variables feature on: shows the Variables button. */
  variablesEnabled = false;

  /** Move Permissions feature on: shows the Permissions button. */
  permissionsEnabled = false;

  /** The page shown in the main area. */
  section: BuilderSection = 'rules';
  /** Data handed to the dialog component shown as the current page (rebuilt after Apply / Discard). */
  sectionData: unknown = null;
  /** The AI panel beside the page. */
  aiOpen = false;
  readonly aiChatComponent = AiChatComponent;
  /** Last check of the game, for the status pill (null = not checked yet). */
  checks: any[] | null = null;
  checking = false;

  readonly sectionComponents: Partial<Record<BuilderSection, any>> = {
    players: EditPlayersComponent,
    variables: EditVariablesComponent,
    tables: EditTablesComponent,
    functions: EditFunctionsComponent,
    permissions: EditPermissionsComponent,
    buttons: AddEditManualTriggerComponent,
    features: EditModulesComponent,
    test: TestGameComponent,
    checks: GameChecksDialogComponent,
    import: ImportRulesComponent,
  };

  @ViewChild('topLevelRuleDropList') topLevelRuleDropList: CdkDropList;
  private cachedConnectedLists: CdkDropList[] = [];

  constructor() {
    this.gameForm = this.signalrService.createGameForm;
  }

  get playersArray() {
    return this.gameForm.get('players') as FormArray;
  }

  get rules(): FormArray {
    return this.gameForm.get('rules') as FormArray;
  }

  get startingDeckArray() {
    return this.gameForm.get('startingDeck') as FormArray;
  }

  listenToUserInfo() {
    this.signalrService.userInfo$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(userInfo => {
      this.userInfo = userInfo;
      this.showRoomId = userInfo?.isRoomOwner;
    });
  }

  /** The pages with an Apply and Discard bar (the ones that keep edits until Apply). */
  readonly applyPages: BuilderSection[] = ['players', 'variables', 'tables', 'functions', 'permissions', 'buttons', 'features'];
  /** The current page has edits that were not applied. */
  sectionDirty = false;
  /** v0.49: the current page has a name another thing of the game has: Apply waits until it is changed. */
  sectionBlocked = false;
  private readonly sectionHost = viewChild<SectionHostComponent>('sectionHost');

  get hasApplyBar(): boolean {
    return this.applyPages.includes(this.section) && !!this.sectionComponents[this.section] && !!this.sectionData;
  }

  /** A page link of the menu: asks first when the page has edits that were not applied. */
  chooseSection(section: BuilderSection) {
    this.afterUnapplied('leave this page', () => {
      this.openSection(section);
      // The address follows quietly (no step in history), so Back after a jump comes here
      if (this.route.snapshot.queryParamMap.has('page')) this.setAddress(section, null, true);
    });
  }

  // ---- Going to a place (v0.48): a page and the spot on it, as a step in the browser's history

  /**
   * Goes to a place in the game file (a JSON pointer from "used in"): opens its page, unfolds what holds it,
   * scrolls to it and lights it up for a moment. It is a step in the browser's history: Back, Alt+Left, mouse
   * button 4 and the phone's back gesture come back to where it was asked.
   */
  goToPlace(pointer: string, from?: string) {
    const section = sectionOfPlace(pointer, this.gameForm.value);
    if (!section) return;
    this.afterUnapplied('go there', () => {
      // Where we are becomes a step of its own (without one, Back would leave the builder); "from" is the thing
      // the jump was asked on, so Back shows it again
      const here = from && sectionOfPlace(from, this.gameForm.value) === this.section ? from : null;
      this.markingHere = true;
      this.setAddress(this.section, here, true).finally(() => {
        this.markingHere = false;
        this.setAddress(section, pointer, false);
      });
    });
  }

  private setAddress(page: BuilderSection, at: string | null, replace: boolean): Promise<boolean> {
    return this.router.navigate([], {relativeTo: this.route, queryParams: {page, at}, replaceUrl: replace});
  }

  /** The address changed (a jump, Back, Forward): show its page and its place. The builder is never reloaded. */
  /** The address is being set to where we are, before a jump: nothing to show for it. */
  private markingHere = false;

  private followAddress(params: ParamMap) {
    if (this.markingHere) return;
    const page = params.get('page') as BuilderSection | null;
    if (!page || !this.isPage(page)) return;
    const at = params.get('at');
    const show = () => {
      if (page !== this.section) this.openSection(page);
      this.focusOn(at);
    };
    if (page !== this.section) this.afterUnapplied('go back', show);
    else show();
  }

  private isPage(page: string): page is BuilderSection {
    return [...this.sectionGroups.flatMap(g => g.links), ...this.bottomLinks].some(l => l.id === page) || page === 'import' || page === 'checks';
  }

  /** Opens what holds the place on its page, then scrolls to the deepest element that shows it and lights it up. */
  private focusOn(pointer: string | null) {
    this.nameUses.focus.set(pointer ? {pointer, key: this.focusKey(pointer)} : null);
    if (!pointer) return;
    let tries = 0;
    const look = () => {
      const element = findFocus(pointer, this.nameUses.focus()?.key ?? '');
      if (element) {
        element.scrollIntoView({block: 'center', behavior: 'smooth'});
        element.classList.remove('place-flash');
        void element.offsetWidth; // so the light starts again on a second jump to the same place
        element.classList.add('place-flash');
        setTimeout(() => element.classList.remove('place-flash'), 2800);
        return;
      }
      if (++tries < 30) setTimeout(look, 100); // the page and what it unfolds come first
    };
    setTimeout(look, 30);
  }

  /** What a dialog page marks its item with (data-focus): its id where it keeps one, else its place in the list. */
  private focusKey(pointer: string): string {
    const parts = pointer.split('/').slice(1);
    const game = this.gameForm.value;
    switch (parts[0]) {
      case 'variables':
        return `variable:${game.variables?.[Number(parts[1])]?.id}`;
      case 'functions':
      case 'tables':
      case 'tests':
        return `${parts[0].replace(/s$/, '')}:${parts[1]}`;
      case 'manualTriggers':
        return `button:${parts[1]}`;
      case 'permissions':
        return `permission:${parts[2]}`;
      case 'grid':
        return `cell:${parts[1]}`;
      case 'players':
      case 'teams':
        return `${parts[0].replace(/s$/, '')}:${parts[1]}`;
      case 'startingPosition':
        return `cell:${game.startingPosition ?? 0}`;
      case 'cardColumns':
        return `cardColumn:${parts[1]}`;
      default:
        return '';
    }
  }

  /** Given to the top bar: its Play switch and Leave ask about unapplied edits first, like the menu does. */
  readonly guardLeaving = (action: string, next: () => void) => this.afterUnapplied(action, next);

  /** Runs `next` at once, or after the person decided about edits that were not applied (apply, drop, or stay). */
  private afterUnapplied(action: string, next: () => void) {
    if (!this.sectionDirty) {
      next();
      return;
    }
    this.dialog.open(UnappliedDialogComponent, {data: {page: this.sectionTitle, action}, autoFocus: 'first-tabbable'})
      .afterClosed().subscribe(choice => {
      if (choice === 'apply') {
        this.pressApply();
        if (!this.sectionDirty) next();
      } else if (choice === 'drop') {
        this.sectionDirty = false;
        this.sectionBlocked = false;
        next();
      }
    });
  }

  /** Presses the page's own Apply (a page with a mistake in it stays, and shows it). */
  pressApply() {
    this.sectionHost()?.apply();
  }

  /** Set while Apply is pressed from code: hears the work the page's closing starts. */
  private onClosing: ((work: Promise<void>) => void) | null = null;

  /** v0.49: presses Apply and waits until it is applied. False: the page has a mistake (it stays, showing it). */
  private async applyPage(): Promise<boolean> {
    let work: Promise<void> | null = null;
    this.onClosing = started => work = started;
    try {
      this.pressApply();
    } finally {
      this.onClosing = null;
    }
    if (!work) return !this.sectionDirty;
    await work;
    return true;
  }

  /** v0.49: opens a page as a step in the history (Back comes here), as a jump to a place does. */
  private showPage(section: BuilderSection) {
    this.afterUnapplied('go there', () => {
      this.markingHere = true;
      this.setAddress(this.section, null, true).finally(() => {
        this.markingHere = false;
        this.setAddress(section, null, false);
      });
    });
  }

  /** v0.49: scrolls to what the page marks with this key and lights it up (a thing just made on it). */
  private flash(key: string) {
    let tries = 0;
    const look = () => {
      const element = findFocus('\u0000', key);
      if (element) {
        element.scrollIntoView({block: 'center', behavior: 'smooth'});
        element.classList.remove('place-flash');
        void element.offsetWidth;
        element.classList.add('place-flash');
        setTimeout(() => element.classList.remove('place-flash'), 2800);
        return;
      }
      if (++tries < 30) setTimeout(look, 100);
    };
    setTimeout(look, 30);
  }

  /** v0.49: a thing was made, taken back or approved: the checks and uses follow, and a page that shows them. */
  private namesChanged() {
    if (this.section === 'deck') this.buildSectionData('deck');
    if (this.section === 'checks') this.buildSectionData('checks');
    else this.refreshChecks();
  }

  /** Opens a builder page; dialog-based pages get their data now. */
  openSection(section: BuilderSection) {
    this.section = section;
    this.sectionDirty = false;
    this.sectionBlocked = false;
    this.signalrService.rememberBuilderPage(section);
    this.sectionData = null;
    this.buildSectionData(section);
  }

  /** Another game is on screen (a variant was opened, dropped or made a game of its own): show it afresh. */
  onVariantShown(edited = true) {
    this.setTool('paint');
    this.moveNote = null;
    this.fillDisplay(this.gameForm);
    if (edited) this.signalrService.markGameEdited();
    this.openSection(this.section);
    this.refreshChecks();
  }

  /** A dialog-based page closed: apply its result to the game (undefined = discard, just reload). */
  onSectionClosed(result: unknown): Promise<void> {
    const work = this.sectionClosed(result);
    this.onClosing?.(work);
    return work;
  }

  private async sectionClosed(result: unknown) {
    const section = this.section;
    if (section === 'import' && result === 'imported') {
      this.fillDisplay(this.gameForm);
      this.snackBar.open('Game loaded into the builder.', '', {duration: 2500});
      this.openSection('rules');
      this.refreshChecks();
      return;
    }
    if (result !== undefined && result !== null) {
      // v0.49: a thing made for you that the page changed is approved (it keeps its tag only as it was made)
      this.approveChanged(section, result);
      // v0.48: what the page renamed is renamed everywhere first (every formula that names it follows)
      const renamed = await this.renameFirst(section, result);
      this.applySection(section, result);
      if (renamed) this.showRenamed(renamed);
      else if (section !== 'checks' && section !== 'import')
        this.snackBar.open('Applied to the game. Save to send it to the table.', '', {duration: 2500});
    }
    if (section === 'import') this.fillDisplay(this.gameForm);
    this.buildSectionData(section);
    this.refreshChecks();
  }

  /** Discards the changes made on the current page. */
  discardSection() {
    this.sectionDirty = false;
    this.sectionBlocked = false;
    this.buildSectionData(this.section);
  }

  toggleAi() {
    this.aiOpen = !this.aiOpen;
  }

  /** The AI panel "closes" each time it loads a game into the builder: show it and keep the panel open. */
  onAiClosed(result: unknown) {
    if (result === 'loaded') {
      this.fillDisplay(this.gameForm);
      this.buildSectionData(this.section);
      this.refreshChecks();
    }
  }

  /** The Deck page changed something: the game follows at once (the page has no Apply). */
  onDeckChanged(result: EditDeckResult) {
    // v0.49: a value each card has, made for you and changed here, is approved
    dropApprovedTags(this.gameForm.value, {variables: result.variables},
      (kind, item, of) => this.missingNames.madeAsBefore(kind, item, of),
      (kind, item, of) => this.missingNames.approvedBefore(kind, item, of));
    const deck = this.startingDeckArray;
    deck.clear({emitEvent: false});
    result.startingDeck.forEach(card => deck.push(this.fb.control(card), {emitEvent: false}));
    this.gameForm.get('cardColumns').setValue(result.cardColumns, {emitEvent: false});
    this.gameForm.get('variables').setValue(result.variables, {emitEvent: false});
    this.gameForm.get('pictures').setValue(result.pictures, {emitEvent: false});
    this.gameForm.updateValueAndValidity();
    this.showBuilderPictures();
  }

  /**
   * What the checker would newly say (errors and warnings) if the game's cards became these: the Decks gallery
   * shows it before a deck replaces the cards.
   */
  readonly deckProblems = async (cards: GameCards): Promise<string[]> => {
    const now = this.variants.shown(this.gameForm) as Game;
    now.grid = filterDictBySize<number, GridItem>(now.grid, now.width * now.height);
    const then = {...now, startingDeck: cards.startingDeck, cardColumns: cards.cardColumns, variables: cards.variables};
    const [before, after] = await Promise.all([this.checker.check(now), this.checker.check(then)]);
    const had = new Set(before.map(check => check.message));
    return after.filter(check => check.severity !== CheckSeverityEnum.Tip && !had.has(check.message)).map(check => check.message);
  };

  /** The cards drawn on the builder's pages show the pictures of the game being built. */
  private showBuilderPictures() {
    builderPictures.set(toGamePictures(this.gameForm.get('pictures').value));
  }

  private buildSectionData(section: BuilderSection) {
    this.sectionDirty = false;
    this.sectionBlocked = false;
    switch (section) {
      case 'players':
        this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
          this.sectionData = {
            players: this.playersArray.value,
            teams: this.gameForm.get('teams').value ?? [],
            teamsEnabled: enabled.has('teams'),
          };
        });
        break;
      case 'deck': {
        const draft = this.gameForm.value;
        this.deckData = {
          startingDeck: draft.startingDeck ?? [],
          cardColumns: draft.cardColumns ?? null,
          variables: draft.variables ?? [],
          players: draft.players ?? [],
          pictures: draft.pictures ?? null,
          name: draft.name ?? '',
        };
        break;
      }
      case 'variables':
        this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
          const draft = this.gameForm.value;
          const all: VariableDefinition[] = draft.variables ?? [];
          this.sectionData = {
            // Card variables are edited on the Deck page; their ids stay taken.
            variables: all.filter(v => v.scope !== VariableScopeEnum.Card),
            takenIds: all.filter(v => v.scope === VariableScopeEnum.Card).map(v => v.id),
            players: draft.players ?? [],
            // Only creator-made teams: a player on their own is picked under "Specific players" instead.
            teams: (draft.teams ?? []).map((t: Team) => ({value: t.id, display: t.name})),
            teamsEnabled: enabled.has('teams'),
          } as EditVariablesData;
        });
        break;
      case 'tables': {
        const draft = this.gameForm.value;
        this.sectionData = {
          tables: draft.tables ?? [],
          players: draft.players ?? [],
          teams: ((draft.teams ?? []) as Team[]).filter(t => !t.solo),
          variables: draft.variables ?? [],
          cardColumns: draft.cardColumns ?? null,
          cellCount: draft.width * draft.height,
          labels: this.cellLabels,
          uses: countTableUses(draft),
        } as EditTablesData;
        break;
      }
      case 'functions': {
        const draft = this.gameForm.value;
        this.sectionData = {
          functions: draft.functions ?? [], variables: draft.variables ?? [],
          game: {tables: draft.tables, cardColumns: draft.cardColumns, players: draft.players, teams: draft.teams},
        } as EditFunctionsData;
        break;
      }
      case 'permissions':
        this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
          const draft = this.gameForm.value;
          const grid = (draft.grid ?? {}) as Record<number, GridItem>;
          this.sectionData = {
            permissions: draft.permissions ?? emptyPermissions(),
            players: draft.players ?? [],
            teams: (draft.teams ?? []).map((t: Team) => ({value: t.id, display: t.name})),
            teamsEnabled: enabled.has('teams'),
            width: draft.width,
            height: draft.height,
            labels: this.cellLabels,
            unusedCells: Object.keys(grid).filter(key => grid[key]?.unused).map(Number),
            merges: this.cellMerges,
          } as EditPermissionsData;
        });
        break;
      case 'buttons':
        this.sectionData = {
          manualTriggers: this.manualTriggersArray.value,
          players: this.playersArray.value,
          // A pick fills a Cards or Cell variable, chosen (or made) on the page
          variables: this.gameForm.get('variables').value ?? [],
        };
        break;
      case 'features':
        combineLatest([this.catalogService.catalog$, this.catalogService.usedModules$]).pipe(take(1))
          .subscribe(([catalog, used]) => {
            this.sectionData = {
              modules: catalog.modules,
              chosen: this.gameForm.get('modules').value ?? [],
              used: [...used],
              allowUndo: !!this.gameForm.get('allowUndo').value,
            } as EditModulesData;
          });
        break;
      case 'checks':
        this.sectionData = null;
        this.refreshChecks().then(() => {
          if (this.section === 'checks') this.sectionData = {checks: this.checks ?? []};
        });
        break;
      case 'import':
        this.sectionData = {};
        break;
      case 'test': {
        // One game: the game itself or the open variant (its bot games are its own)
        const game = this.variants.shown(this.gameForm) as Game;
        game.grid = filterDictBySize<number, GridItem>(game.grid, game.width * game.height);
        this.sectionData = {
          game,
          tests: game.tests ?? [],
          // v0.50: each written as a formula reads it (game.Round, game.players.Score, game.teams.Points)
          variables: (game.variables ?? []).filter(v => !!v.name?.trim() && v.scope !== VariableScopeEnum.Card)
            .map(v => (v.scope === VariableScopeEnum.Player ? 'game.players.' : v.scope === VariableScopeEnum.Team ? 'game.teams.' : 'game.') + v.name.trim()),
          // Tests are kept as you type, like rules (the page has no Apply).
          onTestsChange: (tests: GameTest[]) => this.gameForm.get('tests').setValue(tests),
        } as TestGameData;
        break;
      }
      default:
        this.sectionData = null;
    }
  }

  /** v0.49: drops the made-for-you tag of what the page changed (compared with the game as applied). */
  private approveChanged(section: BuilderSection, result: any) {
    const lists: Partial<Record<BuilderSection, string>> = {
      variables: 'variables', tables: 'tables', functions: 'functions', buttons: 'manualTriggers',
    };
    if (section === 'players') {
      dropApprovedTags(this.gameForm.value, {players: result?.players ?? [], teams: result?.teams ?? []},
        (kind, item, of) => this.missingNames.madeAsBefore(kind, item, of),
        (kind, item, of) => this.missingNames.approvedBefore(kind, item, of));
      return;
    }
    const list = lists[section];
    const items = list === 'manualTriggers' ? result?.manualTriggers : result?.[list ?? ''];
    if (!list || !Array.isArray(items)) return;
    dropApprovedTags(this.gameForm.value, {[list]: items},
      (kind, item, of) => this.missingNames.madeAsBefore(kind, item, of),
      (kind, item, of) => this.missingNames.approvedBefore(kind, item, of));
  }

  /** The things a page renamed (by their ids, or as the page tracked them). */
  private renamesOf(section: BuilderSection, result: any): NameChange[] {
    const game = this.gameForm.value;
    switch (section) {
      case 'variables':
        return renamesBetween({variables: game.variables}, {variables: (result as EditVariablesResult).variables});
      case 'players':
        return renamesBetween({players: game.players, teams: game.teams}, {players: result.players, teams: result.teams});
      case 'tables':
        return (result as EditTablesResult).renamed ?? [];
      case 'functions':
        return (result as EditFunctionsResult).renamed ?? [];
      default:
        return [];
    }
  }

  /**
   * v0.48: renames what the page renamed in the whole game, on the server, before the page's own result is put in
   * (it holds the new names already). Null: nothing was renamed.
   */
  private async renameFirst(section: BuilderSection, result: any): Promise<{ changes: NameChange[], changed: number, unsure: string[], problems: string[] } | null> {
    const changes = this.renamesOf(section, result);
    if (!changes.length) return null;
    // Every place that uses them follows: the formulas that name them are rewritten, the rest keep them by id
    const used = changes.reduce((sum, c) =>
      sum + this.nameUses.places({kind: c.kind, name: c.from, of: c.of}).length, 0);
    const done = await this.variants.renameNames(this.gameForm, changes);
    return {changes, changed: Math.max(used, done.changed), unsure: done.unsure, problems: done.game ? [] : done.problems};
  }

  /** Says what a rename did: how many places follow, and the ones to look at. */
  private showRenamed(renamed: { changes: NameChange[], changed: number, unsure: string[], problems: string[] }) {
    const names = renamed.changes.map(c => `"${c.from}" is now "${c.to}"`).join(', ');
    if (renamed.problems.length) {
      alert(`${names} on this page, but the formulas that name ${renamed.changes.length === 1 ? 'it' : 'them'} could not follow:\n` +
        renamed.problems.join('\n') + '\n\nThe Checks page lists the places to fix.');
      return;
    }
    const followed = renamed.changed ? `the ${renamed.changed} ${renamed.changed === 1 ? 'place that uses it follows' : 'places that use it follow'}` : 'nothing used it';
    if (!renamed.unsure.length) {
      this.snackBar.open(`${names}: ${followed}. Save to send it to the table.`, '', {duration: 4000});
      return;
    }
    this.snackBar.open(`${names}: ${followed}. ${renamed.unsure.length} to look at.`, 'Show', {duration: 10000})
      .onAction().subscribe(() => alert(renamed.unsure.join('\n\n')));
  }

  private applySection(section: BuilderSection, result: any) {
    switch (section) {
      case 'players':
        this.gameForm.get('teams').setValue(result.teams);
        recreateFormArray(this.playersArray, result.players);
        break;
      case 'variables': {
        const r = result as EditVariablesResult;
        const cardVariables = ((this.gameForm.get('variables').value ?? []) as VariableDefinition[])
          .filter(v => v.scope === VariableScopeEnum.Card);
        this.gameForm.get('variables').setValue([...r.variables, ...cardVariables]);
        break;
      }
      case 'tables': {
        const r = result as EditTablesResult;
        setTables(this.gameForm, this.fb, r.tables);
        break;
      }
      case 'functions':
        setFunctions(this.gameForm, this.fb, (result as EditFunctionsResult).functions);
        break;
      case 'permissions':
        this.gameForm.get('permissions').setValue(result as MovePermissionSettings);
        break;
      case 'buttons': {
        const r = result as ManualTriggersResult;
        // The Cards and Cell variables made for picks join the game's variables (switching Variables on)
        const variables = (this.gameForm.get('variables').value ?? []) as VariableDefinition[];
        const added = (r.newVariables ?? []).filter(v => !variables.some(old => String(old.id) === String(v.id)));
        if (added.length) this.gameForm.get('variables').setValue([...variables, ...added]);
        recreateFormArray(this.manualTriggersArray, r.manualTriggers);
        break;
      }
      case 'features':
        this.gameForm.get('modules').setValue((result as EditModulesResult).modules);
        this.gameForm.get('allowUndo').setValue((result as EditModulesResult).allowUndo);
        break;
    }
  }

  private checkRun = 0;

  /** Checks the game being built against the engine's rules, for the status pill and the Checks page. */
  async refreshChecks() {
    // v0.50: checks can overlap (a change and Apply close together): only the newest answer is shown
    const mine = ++this.checkRun;
    this.checking = true;
    try {
      // The game itself is checked with its variants; an open variant is checked as the one game it is
      const game = (this.variants.editing() ? this.variants.shown(this.gameForm) : this.gameForm.value) as Game;
      game.grid = filterDictBySize<number, GridItem>(game.grid, game.width * game.height);
      // v0.48: where each named thing is used, asked beside the checks (the pages show it)
      this.variants.nameUses(this.gameForm).then(things => this.nameUses.things.set(things ?? []));
      const result = await this.checker.check(game);
      if (mine === this.checkRun) this.checks = result;
    } catch {
      if (mine === this.checkRun) this.checks = null;
    } finally {
      if (mine === this.checkRun) this.checking = false;
    }
  }

  /** Errors and warnings from the last check (tips don't count). */
  get checkProblems(): number {
    return (this.checks ?? []).filter(c => c.severity !== 2).length;
  }

  get checkErrors(): number {
    return (this.checks ?? []).filter(c => c.severity === 0).length;
  }

  get checkWarnings(): number {
    return (this.checks ?? []).filter(c => c.severity === 1).length;
  }

  /** "2 errors, 3 warnings" (v0.51: apart, as the Checks page groups them). */
  get checkSummary(): string {
    const said = (n: number, word: string) => `${n} ${word}${n === 1 ? '' : 's'}`;
    return [this.checkErrors ? said(this.checkErrors, 'error') : '', this.checkWarnings ? said(this.checkWarnings, 'warning') : '']
      .filter(Boolean).join(', ');
  }

  get hasCheckErrors(): boolean {
    return (this.checks ?? []).some(c => c.severity === 0);
  }

  /** The menu, in two groups, with a short count on each item. */
  /** Tests written on the Test page (shown beside its link). */
  get testsCount(): string | undefined {
    const count = (this.gameForm.get('tests')?.value ?? []).length;
    return count ? String(count) : undefined;
  }

  get sectionGroups(): { title: string, links: SectionLink[] }[] {
    const draft = this.gameForm.value;
    // Card variables are on the Deck page
    const variables = (draft.variables ?? []).filter((v: VariableDefinition) => v.scope !== VariableScopeEnum.Card).length;
    const modules = draft.modules?.length ?? 0;
    const make: SectionLink[] = [];
    if (this.variablesEnabled) make.push({id: 'variables', label: 'Variables', icon: 'data_object', count: String(variables)});
    // Tables read like variables (formulas name their columns), so they come with them
    const tables = (draft.tables ?? []).length;
    if (this.variablesEnabled || tables) make.push({id: 'tables', label: 'Tables', icon: 'table_chart', count: String(tables)});
    // A game's own functions (v0.47): questions formulas ask by name, so they come with variables too
    const functions = (draft.functions ?? []).length;
    if (this.variablesEnabled || functions) make.push({id: 'functions', label: 'Functions', icon: 'functions', count: String(functions)});
    if (this.permissionsEnabled) make.push({id: 'permissions', label: 'Move permissions', icon: 'lock_person'});
    make.push(
      {id: 'rules', label: 'Rules', icon: 'rule', count: String(this.rules.length)},
      {id: 'buttons', label: 'Player actions', icon: 'touch_app', count: String(this.manualTriggersArray.length)},
      {id: 'features', label: 'Features', icon: 'extension', count: `${modules} on`},
    );
    return [
      {
        title: 'Set the table', links: [
          {id: 'board', label: 'Board', icon: 'grid_on', count: `${this.widthControl.value} × ${this.heightControl.value}`},
          {id: 'deck', label: 'Deck', icon: 'style', count: `${this.startingDeckArray.length} cards`},
          {id: 'players', label: 'Players & teams', icon: 'people', count: String(this.playersArray.length)},
        ]
      },
      {title: 'Make the rules', links: make},
    ];
  }

  get bottomLinks(): SectionLink[] {
    return [
      {id: 'look', label: 'Look & feel', icon: 'palette'},
      {id: 'test', label: 'Test', icon: 'science', count: this.testsCount},
      {id: 'checks', label: 'Checks', icon: 'fact_check'},
      {id: 'import', label: 'Import / export', icon: 'swap_vert'},
    ];
  }

  get sectionTitle(): string {
    const all = [...this.sectionGroups.flatMap(g => g.links), ...this.bottomLinks];
    return all.find(l => l.id === this.section)?.label ?? '';
  }

  get appearance(): Appearance {
    return this.gameForm.get('appearance').value ?? {};
  }

  setAppearance(appearance: Appearance) {
    this.gameForm.get('appearance').setValue(appearance);
  }

  /** The table, back and face this game shows a player who picked nothing, for the Look & feel preview. */
  get appearancePreview() {
    return ThemeService.resolveFor(this.appearance);
  }

  get nameControl() {
    return this.gameForm.get('name') as FormControl;
  }

  /** Copies the game as JSON (to share it, or to keep a copy). */
  async exportGame() {
    const file = await this.variants.file(this.gameForm);
    if (!file) {
      this.snackBar.open('The open variant could not be saved, so nothing was copied.', '', {duration: 4000});
      return;
    }
    copyToClipboard(JSON.stringify(file, null, 2));
    this.snackBar.open('Game copied to the clipboard as JSON.', '', {duration: 2500});
  }

  get manualTriggersArray() {
    return this.gameForm.get('manualTriggers') as FormArray;
  }

  fillDisplay(form: FormGroup) {
    this.showBuilderPictures();
    this.fillGridStyles(form.value.grid);
  }

  listenToPlayers() {
    const teams$ = this.signalrService.Draft$.pipe(
      map(draft => JSON.stringify(draft?.teams ?? [])),
      distinctUntilChanged(),
      map(json => JSON.parse(json) as Team[]),
    );
    combineLatest([this.signalrService.Players$, teams$]).subscribe(([, teams]) => {
      // Read the players from the form itself: when a game is imported, the teams can change before the
      // players stream does, and a stale player list would strip the new players from cell visibility.
      const players: Player[] = this.playersArray.value;
      this.players = players;
      this.teams = teams;
      const baseOptions = visibilityOptions.filter(
        option => option.value !== VisibilityEnum.Specific
      );

      const playerOptions = players.map((player, index) =>
        new VisibilityOption(
          player.id,
          player.role,
          playersColors[index % playersColors.length].color,
          playersColors[index % playersColors.length].background,
          `make the card visible to ${player.role}`
        )
      );
      // Teams come after the players, in the next colours.
      const teamOptions = teams.map((team, index) => {
        const colors = playersColors[(players.length + index) % playersColors.length];
        return new VisibilityOption(
          'team:' + team.id, team.name, colors.color, colors.background,
          `make the cell visible to everyone on ${team.name}`
        );
      });
      const previous = this.selectedVisibilityOption?.value;
      this.visibilityOptions = [...baseOptions, ...playerOptions, ...teamOptions];
      this.selectedVisibilityOption = this.visibilityOptions.find(o => o.value === previous) ?? this.visibilityOptions[0];
      this.updateGridForm();
    });
  }

  ngOnInit() {
    picturesFrom.set('builder');
    this.library.load(); // also learns whether this server can add games to the library
    this.catalogService.enabledModules$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(enabled => {
      this.variablesEnabled = enabled.has('variables');
      this.permissionsEnabled = enabled.has('permissions');
    });
    this.listenToPlayers();
    // v0.50: the top-bar check follows every change in the builder (a rule, the board...) shortly after it stops, so
    // one quick edit or a key typed in a formula doesn't send a check each. Before, only Apply on a page refreshed it.
    this.gameForm.valueChanges.pipe(debounceTime(500), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.refreshChecks());
    this.fillDisplay(this.gameForm);
    this.listenToUserInfo();
    this.refreshChecks();
    // Back from Play: the page you were on. First visit: Board for a game with no rules yet (every game starts
    // with its table), Rules for a game that has them (a library copy, an imported game).
    const start = (this.signalrService.lastBuilderPage() as BuilderSection | null)
      ?? (this.rules.length === 0 ? 'board' : 'rules');
    if (start !== this.section) this.openSection(start);
    // v0.48: "used in" asks to go to a place; the address holds the page and the place (Back comes here too)
    this.nameUses.goTo$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(jump => this.goToPlace(jump.pointer, jump.from));
    // v0.49: missing names in formula fields can be made where they are typed
    this.missingNames.attach(this.names);
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => this.followAddress(params));
  }

  ngAfterViewInit(): void {
    if (this.topLevelRuleDropList) {
      this.dragDropService.registerRuleList(this.topLevelRuleDropList);
    }
    // Subscribe to list changes to update cached connected lists
    this.dragDropService.listsChanged$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.updateConnectedLists();
      this.cdr.detectChanges();
    });
    // Use setTimeout to avoid ExpressionChangedAfterItHasBeenCheckedError
    setTimeout(() => {
      this.updateConnectedLists();
      this.cdr.detectChanges();
    });
  }

  ngOnDestroy(): void {
    this.missingNames.detach(this.names);
    if (this.topLevelRuleDropList) {
      this.dragDropService.unregisterRuleList(this.topLevelRuleDropList);
    }
  }

  onRuleDrop(event: CdkDragDrop<FormArray>) {
    if (event.previousContainer === event.container) {
      moveItemInArray(
        event.container.data.controls,
        event.previousIndex,
        event.currentIndex
      );
    } else {
      const item = event.previousContainer.data.at(event.previousIndex);
      event.previousContainer.data.removeAt(event.previousIndex);
      event.container.data.insert(event.currentIndex, item);
    }
    event.container.data.updateValueAndValidity();
    if (event.previousContainer !== event.container) {
      event.previousContainer.data.updateValueAndValidity();
    }
  }

  updateConnectedLists(): void {
    this.cachedConnectedLists = this.dragDropService.getRuleLists().filter(list => list !== this.topLevelRuleDropList);
  }

  getConnectedRuleLists(): CdkDropList[] {
    return this.cachedConnectedLists;
  }

  addRule() {
    const ruleForm = this.fb.group({
      description: [''],
      finishFirst: [false],
      triggers: this.fb.array([]),
      actions: this.fb.array([]),
      rules: this.fb.array([])
    });
    this.rules.push(ruleForm);
  }

  removeRule(index: number) {
    this.rules.removeAt(index);
  }

  duplicateRule(index: number) {
    const ruleToDuplicate = this.rules.at(index);
    const duplicatedRule = this.duplicateRuleRecursive(ruleToDuplicate.value);
    this.rules.insert(index + 1, duplicatedRule);
  }

  private duplicateRuleRecursive(ruleValue: any): FormGroup {
    return this.fb.group({
      description: [ruleValue.description ?? ''],
      finishFirst: [!!ruleValue.finishFirst],
      ...eachField(ruleValue),
      triggers: this.fb.array(
        (ruleValue.triggers || []).map((trigger: any) =>
          this.fb.group({
            id: [trigger.id],
            parameters: this.fb.array(
              (trigger.parameters || []).map((param: any) =>
                this.fb.group({
                  id: [param.id],
                  value: [param.value]
                })
              )
            )
          })
        )
      ),
      rules: this.fb.array(
        (ruleValue.rules || []).map((rule: any) => this.duplicateRuleRecursive(rule))
      ),
      actions: this.fb.array(
        (ruleValue.actions || []).map((action: any) =>
          this.fb.group({
            ...eachField(action),
            id: [action.id],
            parameters: this.fb.array(
              (action.parameters || []).map((param: any) =>
                this.fb.group({
                  id: [param.id],
                  value: [param.value]
                })
              )
            )
          })
        )
      )
    });
  }

  convertToFormGroup(control: AbstractControl): FormGroup {
    return control as FormGroup;
  }

  fillGridStyles(grid: Record<number, GridItem>) {
    this.itemStyles = Object.keys(grid).reduce((acc, key) => {
      acc[key] = this.getStylesForGridItem(grid[key]);
      return acc;
    }, {} as Record<number, CssStyle[]>);
  }

  /** A new board size (v0.43): every cell keeps its row and column, and what names it follows its new number. */
  changeWidth(delta: number) {
    this.resizeBoard(this.widthControl.value + delta, this.heightControl.value);
  }

  changeHeight(delta: number) {
    this.resizeBoard(this.widthControl.value, this.heightControl.value + delta);
  }

  private resizeBoard(width: number, height: number) {
    if (width < 1 || height < 1) return;
    this.applyMoves({}, `The board is now ${width} wide and ${height} high. Every cell kept its row and column.`, width, height);
  }

  updateGridForm() {
    console.log("players at updateGridForm", this.players);
    const currentGrid = this.gameForm.get("grid").value as Record<number, GridItem>;
    console.log("grid before", currentGrid);

    // Work with plain object
    for (let key in currentGrid) {
      const item = currentGrid[key];
      item.visibleTo = (item.visibleTo ?? []).filter(id => this.players.some(p => p.id === id));
      item.visibleToTeams = (item.visibleToTeams ?? []).filter(id => this.teams.some(t => t.id === id));

      if (item.visibleTo.length === 0 && item.visibleToTeams.length === 0 &&
        item.visibility === VisibilityEnum.Specific) {
        item.visibility = VisibilityEnum.None;
      } else if (item.visibleTo.length === this.players.length && item.visibility === VisibilityEnum.Specific) {
        // item.visibility = VisibilityEnum.All;
        // item.visibleTo = [];
      }
    }

    console.log("grid after", currentGrid);

    // Convert back to FormGroup
    this.gameForm.setControl('grid', JsonToForm(currentGrid));
    this.fillGridStyles(currentGrid);
  }

  /** The host picks another ready-made game for this room (friends stay in it). */
  openLibrary() {
    this.dialog.open<LibraryPickerComponent, unknown, LibraryPick>(LibraryPickerComponent, {autoFocus: false})
      .afterClosed().subscribe(async pick => {
      if (!pick) return;
      try {
        const game = await this.library.gameJson(pick.game);
        this.signalrService.openGameInRoom({game, play: pick.play, source: 'library', remember: !pick.play});
        if (pick.play) return;
        this.fillDisplay(this.gameForm);
        this.openSection(this.section);
        this.refreshChecks();
        this.snackBar.open(`${pick.game.title} loaded into the builder.`, '', {duration: 2500});
      } catch (e: any) {
        this.snackBar.open(`Could not open ${pick.game.title}: ${e?.message ?? e}`, '', {duration: 4000});
      }
    });
  }

  addToLibrary() {
    this.dialog.open(AddToLibraryComponent, {autoFocus: false}).afterClosed().subscribe(result => {
      if (result?.id) this.snackBar.open(
        `${result.replaced ? 'Updated in' : 'Added to'} the library. Commit it to ship it to everyone.`, '', {duration: 4000});
    });
  }

  onSubmit() {
    this.afterUnapplied('save and play', () => {
      this.signalrService.markGameEdited(); // saved from the builder: it's the player's game now
      this.signalrService.saveAndPlay();
    });
  }

  /** The small board beside the rules: which cell a position is. The creator can fold it away (kept on this device). */
  showRulesBoard = localStorage.getItem('cge.rulesBoard') !== 'off';

  toggleRulesBoard() {
    this.showRulesBoard = !this.showRulesBoard;
    localStorage.setItem('cge.rulesBoard', this.showRulesBoard ? 'on' : 'off');
  }

  /** Cell labels by cell id, for the preview. */
  get cellLabels(): Record<number, string> {
    const grid = (this.gameForm.get('grid').value ?? {}) as Record<number, GridItem>;
    const labels: Record<number, string> = {};
    for (const key of Object.keys(grid)) {
      if (grid[key]?.label) labels[Number(key)] = grid[key].label;
    }
    return labels;
  }

  /** Gives a cell the label being typed (an empty label removes it). */
  setCellLabel(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const label = this.labelText.trim();
    const cell = grid[index] ?? newCell(index);
    if (label) {
      cell.label = label;
    } else {
      delete cell.label;
    }
    // A plain visible cell with no label needs no entry.
    if (isPlainCell(cell)) {
      delete grid[index];
    } else {
      grid[index] = cell;
    }
    this.saveGrid(grid);
  }

  /** Cells marked as not used, for the preview. */
  get unusedCellIds(): number[] {
    const grid = (this.gameForm.get('grid').value ?? {}) as Record<number, GridItem>;
    return Object.keys(grid).filter(key => grid[key]?.unused).map(Number);
  }

  /** Places the starting deck in a cell (then leaves the mode). */
  setDeckCell(index: number) {
    this.gameForm.get('startingPosition').setValue(index);
    this.tool = 'paint';
  }

  /** Marks a cell as not used by the game, or as used again. */
  toggleCellUnused(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const cell = grid[index] ?? newCell(index);
    if (cell.unused) {
      delete cell.unused;
    } else {
      cell.unused = true;
    }
    if (isPlainCell(cell)) {
      delete grid[index];
    } else {
      grid[index] = cell;
    }
    this.saveGrid(grid);
  }


  /** Merged cells by cell id (→ the corner they reach), for the preview. */
  get cellMerges(): Record<number, number> {
    const grid = (this.gameForm.get('grid').value ?? {}) as Record<number, GridItem>;
    const merges: Record<number, number> = {};
    for (const key of Object.keys(grid)) {
      if (grid[key]?.mergeTo != null) merges[Number(key)] = grid[key].mergeTo;
    }
    return merges;
  }

  /** "Fan · any card" on cells with a layout or take setting, for the preview. */
  get cellBadges(): Record<number, string> {
    const grid = (this.gameForm.get('grid').value ?? {}) as Record<number, GridItem>;
    const badges: Record<number, string> = {};
    for (const key of Object.keys(grid)) {
      const cell = grid[key];
      const parts = [
        cell?.layout ? (LAYOUT_CHOICES.find(l => l.value === cell.layout)?.display ?? cell.layout) : null,
        cell?.take === 'any' ? 'any card' : null,
        cell?.reorder ? 'reorder' : null,
      ].filter(p => p);
      if (parts.length) badges[Number(key)] = parts.join(' · ');
    }
    return badges;
  }

  /**
   * Merge tool: the first click picks a corner, the second merges the rectangle between the two into one cell
   * (it keeps the top-left square's number). Clicking a merged cell first splits it again.
   */
  mergeCells(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const width = this.widthControl.value;
    if (this.mergeStart === null) {
      if (grid[index]?.mergeTo != null) {
        delete grid[index].mergeTo;
        if (isPlainCell(grid[index])) delete grid[index];
        this.saveGrid(grid);
      } else {
        this.mergeStart = index;
      }
      return;
    }
    const {first, last} = corners(this.mergeStart, index, width);
    this.mergeStart = null;
    if (first === last) return;
    // Merged cells inside the new rectangle are replaced by it.
    for (const key of Object.keys(grid).map(Number)) {
      const inside = Math.floor(key / width) >= Math.floor(first / width) && Math.floor(key / width) <= Math.floor(last / width) &&
        key % width >= first % width && key % width <= last % width;
      if (inside && grid[key]?.mergeTo != null) {
        delete grid[key].mergeTo;
        if (isPlainCell(grid[key])) delete grid[key];
      }
    }
    const cell = grid[first] ?? newCell(first);
    cell.mergeTo = last;
    grid[first] = cell;
    this.saveGrid(grid);
  }

  /** Layout tool: gives the clicked cell the chosen layout and take setting (Pile and Top card are the defaults). */
  paintLayout(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const cell = grid[index] ?? newCell(index);
    if (this.layoutChoice === 'pile') delete cell.layout; else cell.layout = this.layoutChoice;
    if (this.takeChoice === 'top' || this.layoutChoice === 'pile') delete cell.take; else cell.take = this.takeChoice;
    if (this.reorderChoice && this.layoutChoice !== 'pile') cell.reorder = true; else delete cell.reorder;
    if (isPlainCell(cell)) delete grid[index]; else grid[index] = cell;
    this.saveGrid(grid);
  }

  /** Keeps the edited grid and redraws the colours of its cells. */
  private saveGrid(grid: Record<number, GridItem>) {
    this.gameForm.setControl('grid', JsonToForm(grid));
    this.fillGridStyles(grid);
  }

  /**
   * Paints who sees a cell. A cell that was never painted has no colour (everyone sees it), whatever else it has
   * (a label, merged squares, a layout). Painting the same choice again takes the colour off:
   * - All Players / No Players: paint it, or take it off when it's already that;
   * - a player or a team: added to or removed from the ones who see the cell (on a cell painted All Players, a
   *   player is taken out of everyone); removing the last one takes the colour off.
   */
  changeCellVisibility(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const selected = this.selectedVisibilityOption;
    const teamId = typeof selected.value === 'string' && selected.value.startsWith('team:')
      ? Number(selected.value.slice(5)) : null;
    const playerId = teamId === null && (selected.value as number) < 0 ? selected.value as number : null;
    const toggle = (list: number[], id: number) => list.includes(id) ? list.filter(x => x !== id) : [...list, id];

    const cell: GridItem = grid[index] ?? newCell(index);
    const was = cell.visibility ?? null; // null: not painted
    let players = was === VisibilityEnum.Specific ? [...(cell.visibleTo ?? [])] : [];
    let teams = was === VisibilityEnum.Specific ? [...(cell.visibleToTeams ?? [])] : [];
    let now: VisibilityEnum | null;

    if (teamId !== null) {
      teams = toggle(teams, teamId);
      now = players.length || teams.length ? VisibilityEnum.Specific : null;
    } else if (playerId !== null) {
      players = was === VisibilityEnum.All
        ? this.players.map(p => p.id).filter(id => id !== playerId)
        : toggle(players, playerId);
      now = players.length || teams.length ? VisibilityEnum.Specific : null;
    } else {
      now = was === selected.value ? null : selected.value as VisibilityEnum;
    }

    if (now === null) delete cell.visibility; else cell.visibility = now;
    cell.visibleTo = now === VisibilityEnum.Specific ? players : [];
    cell.visibleToTeams = now === VisibilityEnum.Specific ? teams : [];
    if (isPlainCell(cell)) delete grid[index]; else grid[index] = cell;
    this.saveGrid(grid);
  }

  getStylesForGridItem(item: GridItem): CssStyle[] {
    const styles: CssStyle[] = [];

    if (item.visibility === VisibilityEnum.All) {
      const option = this.visibilityOptions.find(opt => opt.value === VisibilityEnum.All);
      if (option) {
        styles.push(new CssStyle(CssStyleEnum.Background, option.background));
        styles.push(new CssStyle(CssStyleEnum.BoxShadow, '0 0 5px 2px ' + option.color));
      }
    } else if (item.visibility === VisibilityEnum.None) {
      const option = this.visibilityOptions.find(opt => opt.value === VisibilityEnum.None);
      if (option) {
        styles.push(new CssStyle(CssStyleEnum.Background, option.background));
        styles.push(new CssStyle(CssStyleEnum.BoxShadow, '0 0 5px 2px ' + option.color));
      }
    } else if (item.visibility === VisibilityEnum.Specific) {
      const themes = [...item.visibleTo, ...(item.visibleToTeams ?? []).map(id => 'team:' + id)]
        .map(value => {
          const opt = this.visibilityOptions.find(opt => opt.value === value);
          return opt ? {background: opt.background, color: opt.color} : null;
        })
        .filter(theme => theme !== null)

      // console.log("updating grid display")
      if (themes.length === 1) {
        styles.push(new CssStyle(CssStyleEnum.Background, themes[0].background));
        styles.push(new CssStyle(CssStyleEnum.BoxShadow, '0 0 5px 2px ' + themes[0].color));
      } else if (themes.length > 1) {
        const sliceSize = 100 / themes.length;
        const segments = themes.map((theme, i) => {
          const start = (i * sliceSize).toFixed(2);
          const end = ((i + 1) * sliceSize).toFixed(2);
          return `${theme.background} ${start}% ${end}%`;
        });
        const gradient = `conic-gradient(${segments.join(', ')})`;
        styles.push(new CssStyle(CssStyleEnum.Background, gradient));
        styles.push(new CssStyle(CssStyleEnum.BoxShadow, '0 0 5px 2px ' + themes[0].color));
      }
    }
    // console.log("styles for grid item", item, styles)
    return styles;
  }


  getManualTriggerStyles(trigger: ManualTrigger) {
    //TODO: fix this
    // const option = this.visibilityOptions.find(option => option.value === trigger.visibleTo);
    // return {
    //   [CssStyleEnum.BackgroundColor]: option.background,
    //   //this color is not applying idk why
    //   [CssStyleEnum.Color]: option.color
    // };
    return {
      [CssStyleEnum.BackgroundColor]: "#ff9800",
      [CssStyleEnum.Color]: "black"
    };
  }


  /** The board preview fits the screen's height: its cells are 3:4 cards. */
  get previewMaxWidth(): string {
    const cols = this.widthControl.value || 1;
    const rows = this.heightControl.value || 1;
    return `calc((var(--vh100, 100vh) - 230px) * ${(0.75 * cols / rows).toFixed(3)})`;
  }

  /** The table's size settings (v0.39); every field at its default when the game has none. */
  get board(): BoardSettings {
    return this.gameForm.get('board')?.value ?? {fill: true, biggerCards: null, bestHeld: null};
  }

  /** Changes one table size setting; a game with them all at their defaults stores none (as before v0.39). */
  setBoard(change: Partial<BoardSettings>) {
    this.gameForm.get('board').setValue(normalizeBoard({...this.board, ...change}));
  }

  readonly biggerCardsChoices: { value: 'group' | 'none' | null, display: string }[] = [
    {value: null, display: 'Only you'}, {value: 'group', display: 'You and your group'}, {value: 'none', display: 'None'},
  ];
  readonly bestHeldChoices: { value: 'upright' | 'side' | null, display: string }[] = [
    {value: null, display: 'Any way'}, {value: 'upright', display: 'Upright'}, {value: 'side', display: 'On its side'},
  ];

  get widthControl() {
    return this.gameForm.get('width');
  }

  get heightControl() {
    return this.gameForm.get('height');
  }

  getPlayersStyles(trigger: Player) {
    const option = this.perspectiveOptions.find(option => option.value === trigger.perspective);
    return {
      [CssStyleEnum.BackgroundColor]: option.background,
      //this color is not applying idk why
      [CssStyleEnum.Color]: option.color
    };
  }





  /** "Number, each player" style summary of a variable, for its chip tooltip. */
  describeVariable(v: VariableDefinition): string {
    const type = variableTypeOptions.find(o => o.value === v.type)?.display ?? '';
    const scope = variableScopeOptions.find(o => o.value === v.scope)?.display ?? '';
    return `${type}, ${scope.toLowerCase()}`;
  }

  /** Creator-made teams with their players, for the builder's Teams chips. */
  get teamsWithPlayers(): { team: Team, players: string[] }[] {
    const players: Player[] = this.playersArray.value;
    return (this.gameForm.get('teams').value ?? []).map((team: Team) => ({
      team,
      players: players.filter(p => p.teamId === team.id).map(p => p.role),
    }));
  }

}

/**
 * The builder page that shows a place of the game file (null: none does). v0.49: a card variable (a variable of
 * scope "Each card") and Rank, Suit and Color ("/cardColumns/rank") are on the Deck page, not Variables.
 */
export function sectionOfPlace(pointer: string, game?: any): BuilderSection | null {
  const [first, index] = pointer.split('/').slice(1);
  if (first === 'variables' && Number(game?.variables?.[Number(index)]?.scope) === VariableScopeEnum.Card) return 'deck';
  const pages: Record<string, BuilderSection> = {
    rules: 'rules', manualTriggers: 'buttons', permissions: 'permissions', variables: 'variables', tests: 'test',
    functions: 'functions', tables: 'tables', grid: 'board', startingPosition: 'board', players: 'players', teams: 'players',
    cardColumns: 'deck', startingDeck: 'deck',
  };
  return pages[first ?? ''] ?? null;
}

/**
 * The element that shows a place best: the deepest one marked with a part of its pointer (data-focus="/rules/2",
 * "/rules/2/actions/1"), else the one marked with the page's key for it ("variable:12").
 */
function findFocus(pointer: string, key: string): HTMLElement | null {
  let best: HTMLElement | null = null;
  let length = -1;
  for (const element of Array.from(document.querySelectorAll<HTMLElement>('[data-focus]'))) {
    const mark = element.dataset['focus'] ?? '';
    if (!mark || element.offsetParent === null && element.getClientRects().length === 0) continue;
    const fits = mark === key || mark === pointer || pointer.startsWith(mark + '/');
    if (fits && mark.length > length) {
      best = element;
      length = mark.length;
    }
  }
  return best;
}
