import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {AfterViewInit, ChangeDetectorRef, Component, OnDestroy, OnInit, ViewChild, inject, DestroyRef} from '@angular/core';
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
import {Router} from "@angular/router";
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
import {CardNameEnum} from "../_reusable-components/card/namespace/enums/card-name.enum";
import {SuitEnum, suitsList} from "./namespace/enums/suit.enum";
import {Card as CreateGameCard} from "./namespace/classes/card";
import {visibilityOptions} from './namespace/constants/visibility-options';
import {
  distinctCardsNameObject,
  distinctCardsValueObject
} from "../_reusable-components/card/namespace/constants/distinct-cards";
import {cellSettings, GridItem, isPlainCell} from "./namespace/classes/grid-item";
import {Card as GlobalCard} from "../_reusable-components/card/namespace/classes/card";
import {VisibilityOption} from "./namespace/classes/visibility-option";

import {ManualTrigger} from "./namespace/classes/manual-trigger";
import {AddEditManualTriggerComponent} from "./add-edit-manual-trigger/add-edit-manual-trigger.component";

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
import {combineLatest, distinctUntilChanged, map, take} from "rxjs";
import {Team} from "./namespace/classes/team";
import {GameCheckService} from "../shared/services/game-check.service";
import {GameChecksDialogComponent} from "./game-checks-dialog/game-checks-dialog.component";
import {EditVariablesComponent, EditVariablesData, EditVariablesResult} from "./edit-variables/edit-variables.component";
import {VariableDefinition, variableScopeOptions, variableTypeOptions} from "./namespace/classes/variable";
import {EditPermissionsComponent, EditPermissionsData} from "./edit-permissions/edit-permissions.component";
import {emptyPermissions, MovePermissionSettings} from "./namespace/classes/move-permission";
import {SectionHostComponent} from "./section-host/section-host.component";
import {AppearancePickerComponent} from "../shared/components/appearance-settings/appearance-picker.component";
import {Appearance, ThemeService} from "../shared/services/theme.service";
import {MatSnackBar} from "@angular/material/snack-bar";
import {LAYOUT_CHOICES} from "../_reusable-components/cell-cards/cell-layouts";
import {corners} from "../shared/functions/cell-areas";

/** The builder's pages, in menu order. */
export type BuilderSection =
  'board' | 'deck' | 'players' | 'variables' | 'permissions' | 'rules' | 'buttons' | 'features' | 'look' |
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
    MatIconButton,
    ReactiveFormsModule,
    MatIcon,
    MatCheckbox,
    CardComponent,
    RuleComponent,
    FormsModule,
    MatTooltip,
    NavComponent,
    DragDropModule,
    SectionHostComponent,
    AppearancePickerComponent,
  ],
  templateUrl: './create-game.component.html',
  styleUrl: './create-game.component.scss'
})
export class CreateGameComponent implements OnInit, AfterViewInit, OnDestroy {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private fb = inject(FormBuilder);
  private signalrService = inject(SignalRService);
  private dialog = inject(MatDialog);
  library = inject(LibraryService);
  private router = inject(Router);
  dragDropService = inject(RuleDragDropService);
  private cdr = inject(ChangeDetectorRef);
  private catalogService = inject(CatalogService);
  private checker = inject(GameCheckService);
  private snackBar = inject(MatSnackBar);

  gameForm: FormGroup;
  visibilityOptions: VisibilityOption[] = visibilityOptions;
  perspectiveOptions: PerspectiveOption[] = perspectiveOptions
  selectedVisibilityOption: VisibilityOption = this.visibilityOptions[0];
  itemStyles: Record<number, CssStyle[]> = {};
  suitsForm: FormGroup;
  suits = suitsList.slice(0, 4);
  distinctCardsValues = getEnumValues(CardNameEnum);
  selectedCards: GlobalCard[] = [];
  userInfo: UserInfo
  showRoomId = false;
  players: Player[] = [];
  teams: Team[] = [];
  /**
   * What clicking a cell on the grid page does: paint its visibility (default), give it a label, place the
   * starting deck, mark it as not used, merge cells (two corners), or paint a layout and take setting.
   */
  tool: 'paint' | 'label' | 'deck' | 'unused' | 'merge' | 'layout' = 'paint';
  labelText = '';

  /** Merge tool: the first corner clicked, waiting for the second. */
  mergeStart: number | null = null;

  /** Layout tool: what clicking a cell gives it. */
  layoutChoice = 'pile';
  takeChoice: 'top' | 'any' = 'top';
  readonly layoutChoices = LAYOUT_CHOICES;

  /** What the chosen layout looks like, in words. */
  get layoutHint(): string {
    const layout = LAYOUT_CHOICES.find(l => l.value === this.layoutChoice)?.description ?? '';
    return this.takeChoice === 'any' && this.layoutChoice === 'pile'
      ? 'Players pick any card but only the top one shows: choose Fan or Row for a hand.'
      : layout;
  }

  /** Turns a tool on, or back to painting visibility when it's already on. */
  setTool(tool: 'paint' | 'label' | 'deck' | 'unused' | 'merge' | 'layout') {
    this.tool = this.tool === tool ? 'paint' : tool;
    this.mergeStart = null;
  }

  onGridCellClick(index: number) {
    switch (this.tool) {
      case 'label': return this.setCellLabel(index);
      case 'unused': return this.toggleCellUnused(index);
      case 'deck': return this.setDeckCell(index);
      case 'merge': return this.mergeCells(index);
      case 'layout': return this.paintLayout(index);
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

  /** Opens a builder page; dialog-based pages get their data now. */
  openSection(section: BuilderSection) {
    this.section = section;
    this.signalrService.rememberBuilderPage(section);
    this.sectionData = null;
    this.buildSectionData(section);
  }

  /** A dialog-based page closed: apply its result to the game (undefined = discard, just reload). */
  onSectionClosed(result: unknown) {
    const section = this.section;
    if (section === 'import' && result === 'imported') {
      this.fillDisplay(this.gameForm);
      this.snackBar.open('Game loaded into the builder.', '', {duration: 2500});
      this.openSection('rules');
      this.refreshChecks();
      return;
    }
    if (result !== undefined && result !== null) {
      this.applySection(section, result);
      if (section !== 'checks' && section !== 'import')
        this.snackBar.open('Applied to the game. Save to send it to the table.', '', {duration: 2500});
    }
    if (section === 'import') this.fillDisplay(this.gameForm);
    this.buildSectionData(section);
    this.refreshChecks();
  }

  /** Discards the changes made on the current page. */
  discardSection() {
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

  private buildSectionData(section: BuilderSection) {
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
      case 'variables':
        this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
          const draft = this.gameForm.value;
          this.sectionData = {
            startingDeck: draft.startingDeck ?? [],
            variables: draft.variables ?? [],
            players: draft.players ?? [],
            // Only creator-made teams: a player on their own is picked under "Specific players" instead.
            teams: (draft.teams ?? []).map((t: Team) => ({value: t.id, display: t.name})),
            teamsEnabled: enabled.has('teams'),
          } as EditVariablesData;
        });
        break;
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
          players: this.playersArray.value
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
        const game = this.gameForm.value as Game;
        game.grid = filterDictBySize<number, GridItem>(game.grid, game.width * game.height);
        this.sectionData = {
          game,
          tests: game.tests ?? [],
          variables: (game.variables ?? []).map(v => v.name).filter(n => !!n),
          // Tests are kept as you type, like rules (the page has no Apply).
          onTestsChange: (tests: GameTest[]) => this.gameForm.get('tests').setValue(tests),
        } as TestGameData;
        break;
      }
      default:
        this.sectionData = null;
    }
  }

  private applySection(section: BuilderSection, result: any) {
    switch (section) {
      case 'players':
        this.gameForm.get('teams').setValue(result.teams);
        recreateFormArray(this.playersArray, result.players);
        break;
      case 'variables': {
        const r = result as EditVariablesResult;
        this.gameForm.get('variables').setValue(r.variables);
        // Card values typed by hand live on the deck cards (one copy of a card can differ from another).
        if (r.startingDeck.length === this.startingDeckArray.length)
          r.startingDeck.forEach((card, i) => this.startingDeckArray.at(i).setValue(card));
        break;
      }
      case 'permissions':
        this.gameForm.get('permissions').setValue(result as MovePermissionSettings);
        break;
      case 'buttons':
        recreateFormArray(this.manualTriggersArray, result);
        break;
      case 'features':
        this.gameForm.get('modules').setValue((result as EditModulesResult).modules);
        this.gameForm.get('allowUndo').setValue((result as EditModulesResult).allowUndo);
        break;
    }
  }

  /** Checks the game being built against the engine's rules, for the status pill and the Checks page. */
  async refreshChecks() {
    this.checking = true;
    try {
      const game = this.gameForm.value as Game;
      game.grid = filterDictBySize<number, GridItem>(game.grid, game.width * game.height);
      this.checks = await this.checker.check(game);
    } catch {
      this.checks = null;
    } finally {
      this.checking = false;
    }
  }

  /** Errors and warnings from the last check (tips don't count). */
  get checkProblems(): number {
    return (this.checks ?? []).filter(c => c.severity !== 2).length;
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
    const variables = draft.variables?.length ?? 0;
    const modules = draft.modules?.length ?? 0;
    const make: SectionLink[] = [];
    if (this.variablesEnabled) make.push({id: 'variables', label: 'Variables', icon: 'data_object', count: String(variables)});
    if (this.permissionsEnabled) make.push({id: 'permissions', label: 'Move permissions', icon: 'lock_person'});
    make.push(
      {id: 'rules', label: 'Rules', icon: 'rule', count: String(this.rules.length)},
      {id: 'buttons', label: 'Buttons', icon: 'touch_app', count: String(this.manualTriggersArray.length)},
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
  exportGame() {
    copyToClipboard(JSON.stringify(this.gameForm.value, null, 2));
    this.snackBar.open('Game copied to the clipboard as JSON.', '', {duration: 2500});
  }

  get manualTriggersArray() {
    return this.gameForm.get('manualTriggers') as FormArray;
  }

  fillDisplay(form: FormGroup) {
    this.fillSelectedCards(form.value.startingDeck);
    this.fillGridStyles(form.value.grid);
  }

  fillSelectedCards(startingDeck: GlobalCard[]) {
    this.selectedCards = startingDeck.map(card => {
      const viewCard = {...distinctCardsValueObject[card.value]}
      viewCard.suit = card.suit;
      return viewCard;
    });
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
    this.library.load(); // also learns whether this server can add games to the library
    this.catalogService.enabledModules$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(enabled => {
      this.variablesEnabled = enabled.has('variables');
      this.permissionsEnabled = enabled.has('permissions');
    });
    this.listenToPlayers();
    this.createSuitsForm()
    this.fillDisplay(this.gameForm);
    this.listenToUserInfo();
    this.refreshChecks();
    // Back from Play: the page you were on. First visit: Board for a game with no rules yet (every game starts
    // with its table), Rules for a game that has them (a library copy, an imported game).
    const start = (this.signalrService.lastBuilderPage() as BuilderSection | null)
      ?? (this.rules.length === 0 ? 'board' : 'rules');
    if (start !== this.section) this.openSection(start);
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

  get suitsFormArray() {
    return this.suitsForm.get('suits') as FormArray;
  }

  createSuitsForm() {
    this.suitsForm = this.fb.group({
      suits: this.fb.array(this.suits.map(() => new FormControl(true)))
    });
    console.log(this.suitsForm.value);
  }

  onValueSelected(value: string | number) {
    let currentCard: GlobalCard
    if (value === CardNameEnum.JOKER) {
      this.selectedCards.push(new GlobalCard(1, distinctCardsNameObject[value].value, SuitEnum.OTHER, 'Joker'));
      this.startingDeckArray.push(this.fb.control(new CreateGameCard(distinctCardsNameObject[value].value, SuitEnum.OTHER)));
    } else {
      this.suitsFormArray.value.forEach((selected: boolean, index: number) => {
        if (selected) {
          this.selectedCards.push(new GlobalCard(1, distinctCardsNameObject[value].value, this.suits[index].value as SuitEnum, value as string));
          this.startingDeckArray.push(this.fb.control(new CreateGameCard(distinctCardsNameObject[value].value, this.suits[index].value as SuitEnum)));
        }
      });
    }
    //to trigger the @input to change
    this.selectedCards = [...this.selectedCards];
  }

  onCardSelectedFromLine(card: GlobalCard) {
    const selectedCardIndex = this.selectedCards.findIndex(c => c === card);
    if (selectedCardIndex >= 0) {
      this.selectedCards = [...this.selectedCards.slice(0, selectedCardIndex), ...this.selectedCards.slice(selectedCardIndex + 1)];
      this.startingDeckArray.removeAt(selectedCardIndex);
    } else {
      console.log("Card not found in the selected cards:", card);
    }
  }


  changeWidth(delta: number) {
    this.widthControl.setValue(this.widthControl.value + delta);
  }

  changeHeight(delta: number) {
    this.heightControl.setValue(this.heightControl.value + delta);
  }

  updateGridForm() {
    console.log("players at updateGridForm", this.players);
    const currentGrid = this.gameForm.get("grid").value as Record<number, GridItem>;
    console.log("grid before", currentGrid);

    // Work with plain object
    for (let key in currentGrid) {
      const item = currentGrid[key];
      item.visibleTo = item.visibleTo.filter(id => this.players.some(p => p.id === id));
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
    this.signalrService.markGameEdited(); // saved from the builder: it's the player's game now
    this.signalrService.saveAndPlay();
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
    const cell = grid[index] ?? {id: index, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []};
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
    this.gameForm.setControl('grid', JsonToForm(grid));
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
    const cell = grid[index] ?? {id: index, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []};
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
    this.gameForm.setControl('grid', JsonToForm(grid));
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
        this.gameForm.setControl('grid', JsonToForm(grid));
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
    const cell = grid[first] ?? {id: first, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []};
    cell.mergeTo = last;
    grid[first] = cell;
    this.gameForm.setControl('grid', JsonToForm(grid));
  }

  /** Layout tool: gives the clicked cell the chosen layout and take setting (Pile and Top card are the defaults). */
  paintLayout(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const cell = grid[index] ?? {id: index, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []};
    if (this.layoutChoice === 'pile') delete cell.layout; else cell.layout = this.layoutChoice;
    if (this.takeChoice === 'top') delete cell.take; else cell.take = this.takeChoice;
    if (isPlainCell(cell)) delete grid[index]; else grid[index] = cell;
    this.gameForm.setControl('grid', JsonToForm(grid));
  }

  changeCellVisibility(index: number) {
    const grid = this.gameForm.get('grid').value as Record<number, GridItem>;
    const selected = this.selectedVisibilityOption;
    const teamId = typeof selected.value === 'string' && selected.value.startsWith('team:')
      ? Number(selected.value.slice(5)) : null;
    const isSpecific = teamId === null && (selected.value as number) < 0;

    if (teamId !== null) {
      // A team: All/None become "only this team"; a specific cell toggles the team in or out.
      const cell = grid[index] ?? {id: index, visibility: VisibilityEnum.None, visibleTo: [], visibleToTeams: []};
      const teamsOfCell = cell.visibility === VisibilityEnum.Specific ? [...(cell.visibleToTeams ?? [])] : [];
      const playersOfCell = cell.visibility === VisibilityEnum.Specific ? cell.visibleTo : [];
      const toggled = teamsOfCell.includes(teamId) ? teamsOfCell.filter(id => id !== teamId) : [...teamsOfCell, teamId];
      grid[index] = toggled.length === 0 && playersOfCell.length === 0
        ? {id: index, visibility: VisibilityEnum.None, visibleTo: [], visibleToTeams: [], ...cellSettings(cell)}
        : {id: index, visibility: VisibilityEnum.Specific, visibleTo: playersOfCell, visibleToTeams: toggled,
          ...cellSettings(cell)};
      this.itemStyles[index] = this.getStylesForGridItem(grid[index]);
      this.gameForm.setControl('grid', JsonToForm(grid));
      return;
    }

    // Use negative numeric IDs
    const allPlayerIds = this.players.map(p => p.id); // [-1, -2, -3, ...]

    let existing = grid[index];
    if (!existing) {
      existing = {
        id: index,
        visibility: isSpecific ? VisibilityEnum.Specific : selected.value as VisibilityEnum,
        visibleTo: isSpecific ? [selected.value as number] : [],
        visibleToTeams: [],
      };
    } else {
      if (selected.value === VisibilityEnum.All) {
        if (existing.visibility === VisibilityEnum.All && isPlainCell({...existing, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []})) {
          delete grid[index];
          delete this.itemStyles[index];
          // Convert back to form
          this.gameForm.setControl('grid', JsonToForm(grid));
          return;
        }
        existing.visibility = VisibilityEnum.All;
        existing.visibleTo = [];
        existing.visibleToTeams = [];

      } else if (selected.value === VisibilityEnum.None) {
        if (existing.visibility === VisibilityEnum.None && isPlainCell({...existing, visibility: VisibilityEnum.All, visibleTo: [], visibleToTeams: []})) {
          delete grid[index];
          delete this.itemStyles[index];
          // Convert back to form
          this.gameForm.setControl('grid', JsonToForm(grid));
          return;
        }
        existing.visibility = VisibilityEnum.None;
        existing.visibleTo = [];
        existing.visibleToTeams = [];
      } else if (isSpecific) {
        if (existing.visibility === VisibilityEnum.All) {
          existing.visibility = VisibilityEnum.Specific;
          existing.visibleTo = allPlayerIds.filter(id => id !== selected.value);
          existing.visibleToTeams = [];
        } else if (existing.visibility === VisibilityEnum.None) {
          existing.visibility = VisibilityEnum.Specific;
          existing.visibleTo = [selected.value as number];
          existing.visibleToTeams = [];
        } else { // Specific
          if (existing.visibleTo.includes(selected.value as number)) {
            existing.visibleTo = existing.visibleTo.filter(id => id !== selected.value);
          } else {
            existing.visibleTo.push(selected.value as number);
          }
        }
      }
    }

    // Grouping
    if (existing.visibility === VisibilityEnum.Specific) {
      if (existing.visibleTo.length === allPlayerIds.length) {
        // existing.visibility = VisibilityEnum.All;
        // existing.visibleTo = [];
      } else if (existing.visibleTo.length === 0 && !(existing.visibleToTeams?.length)) {
        existing.visibility = VisibilityEnum.None;
        existing.visibleTo = [];
        existing.visibleToTeams = [];
      }
    }

    grid[index] = existing;
    this.itemStyles[index] = this.getStylesForGridItem(existing);

    // Convert the mutated grid back to a FormGroup
    this.gameForm.setControl('grid', JsonToForm(grid));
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
    return `calc((100vh - 230px) * ${(0.75 * cols / rows).toFixed(3)})`;
  }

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
