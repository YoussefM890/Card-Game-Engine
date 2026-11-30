import {AfterViewInit, ChangeDetectorRef, Component, OnDestroy, OnInit, ViewChild} from '@angular/core';
import {GridComponent} from "../_reusable-components/grid/grid.component";
import {MatButton, MatIconButton, MatMiniFabButton} from "@angular/material/button";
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
import {AiChatComponent} from "./ai-chat/ai-chat.component";
import {MatDialog} from "@angular/material/dialog";
import {MatCheckbox} from "@angular/material/checkbox";
import {CardLineComponent} from "../_reusable-components/card-line/card-line.component";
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
import {GridItem} from "./namespace/classes/grid-item";
import {Card as GlobalCard} from "../_reusable-components/card/namespace/classes/card";
import {VisibilityOption} from "./namespace/classes/visibility-option";
import {MatChip, MatChipSet} from "@angular/material/chips";
import {ManualTrigger} from "./namespace/classes/manual-trigger";
import {AddEditManualTriggerComponent} from "./add-edit-manual-trigger/add-edit-manual-trigger.component";
import {CommonModule, NgStyle} from "@angular/common";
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
import {EditModulesComponent, EditModulesData} from "./edit-modules/edit-modules.component";
import {CatalogService} from "../shared/services/catalog.service";
import {combineLatest, distinctUntilChanged, map, take} from "rxjs";
import {Team} from "./namespace/classes/team";
import {GameCheckService} from "../shared/services/game-check.service";
import {GameChecksDialogComponent} from "./game-checks-dialog/game-checks-dialog.component";
import {EditVariablesComponent, EditVariablesData, EditVariablesResult} from "./edit-variables/edit-variables.component";
import {VariableDefinition, variableScopeOptions, variableTypeOptions} from "./namespace/classes/variable";
import {EditPermissionsComponent, EditPermissionsData} from "./edit-permissions/edit-permissions.component";
import {emptyPermissions, MovePermissionSettings} from "./namespace/classes/move-permission";

@Component({
  selector: 'app-create-game',
  standalone: true,
  imports: [
    CommonModule,
    GridComponent,
    MatButton,
    MatIconButton,
    ReactiveFormsModule,
    MatIcon,
    MatCheckbox,
    CardLineComponent,
    RuleComponent,
    FormsModule,
    MatMiniFabButton,
    MatChip,
    MatChipSet,
    NgStyle,
    MatTooltip,
    NavComponent,
    DragDropModule,
  ],
  templateUrl: './create-game.component.html',
  styleUrl: './create-game.component.scss'
})
export class CreateGameComponent implements OnInit, AfterViewInit, OnDestroy {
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
  /** Label mode: clicking a cell gives it labelText instead of painting its visibility. */
  labelMode = false;
  labelText = '';

  /** "Not used" mode: clicking a cell marks it as not used by the game (or back). */
  unusedMode = false;

  /** "Deck starts here" mode: clicking a cell places the starting deck there. */
  deckMode = false;

  /** Variables feature on: shows the Variables button. */
  variablesEnabled = false;

  /** Move Permissions feature on: shows the Permissions button. */
  permissionsEnabled = false;

  @ViewChild('topLevelRuleDropList') topLevelRuleDropList: CdkDropList;
  private cachedConnectedLists: CdkDropList[] = [];

  constructor(private fb: FormBuilder,
              private signalrService: SignalRService,
              private dialog: MatDialog,
              private router: Router,
              public dragDropService: RuleDragDropService,
              private cdr: ChangeDetectorRef,
              private catalogService: CatalogService,
              private checker: GameCheckService,
  ) {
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
    this.signalrService.userInfo$.subscribe(userInfo => {
      this.userInfo = userInfo;
      this.showRoomId = userInfo?.isRoomOwner;
    });
  }

  importRules() {
    this.dialog.open(ImportRulesComponent, {
      width: '600px',
      height: '700px',
    }).afterClosed().subscribe(() => {
      this.fillSelectedCards(this.gameForm.value.startingDeck);
    });
  }

  openAiChat() {
    this.dialog.open(AiChatComponent, {
      width: '760px',
      maxWidth: '95vw',
      height: '85vh',
      autoFocus: false,
    }).afterClosed().subscribe(result => {
      if (result === 'loaded') this.fillDisplay(this.gameForm);
    });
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
    this.catalogService.enabledModules$.subscribe(enabled => {
      this.variablesEnabled = enabled.has('variables');
      this.permissionsEnabled = enabled.has('permissions');
    });
    this.listenToPlayers();
    this.createSuitsForm()
    this.fillDisplay(this.gameForm);
    this.listenToUserInfo();
    console.log(this.gameForm.value);
  }

  ngAfterViewInit(): void {
    if (this.topLevelRuleDropList) {
      this.dragDropService.registerRuleList(this.topLevelRuleDropList);
    }
    // Subscribe to list changes to update cached connected lists
    this.dragDropService.listsChanged$.subscribe(() => {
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

  onSubmit() {
    const formAsString = JSON.stringify(this.gameForm.value, null, 2);
    copyToClipboard(formAsString)
    const form = this.gameForm.value as Game;
    form.grid = filterDictBySize<number, GridItem>(form.grid, form.width * form.height);
    this.signalrService.createGame(form);
    this.router.navigate(['/play']);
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
    if (!cell.label && !cell.unused && cell.visibility === VisibilityEnum.All && !cell.visibleTo?.length) {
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
    this.deckMode = false;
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
    if (!cell.label && !cell.unused && cell.visibility === VisibilityEnum.All && !cell.visibleTo?.length &&
      !cell.visibleToTeams?.length) {
      delete grid[index];
    } else {
      grid[index] = cell;
    }
    this.gameForm.setControl('grid', JsonToForm(grid));
  }

  /** Opens the Move Permissions dialog and stores the settings in the form. */
  openEditPermissions() {
    this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
      const draft = this.gameForm.value;
      const grid = (draft.grid ?? {}) as Record<number, GridItem>;
      const data: EditPermissionsData = {
        permissions: draft.permissions ?? emptyPermissions(),
        players: draft.players ?? [],
        teams: (draft.teams ?? []).map((t: Team) => ({value: t.id, display: t.name})),
        teamsEnabled: enabled.has('teams'),
        width: draft.width,
        height: draft.height,
        labels: this.cellLabels,
        unusedCells: Object.keys(grid).filter(key => grid[key]?.unused).map(Number),
      };
      this.dialog.open(EditPermissionsComponent, {width: '1000px', maxWidth: '95vw', data, autoFocus: false})
        .afterClosed().subscribe((permissions?: MovePermissionSettings) => {
        if (permissions) this.gameForm.get('permissions').setValue(permissions);
      });
    });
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
        ? {id: index, visibility: VisibilityEnum.None, visibleTo: [], visibleToTeams: [], label: cell.label}
        : {id: index, visibility: VisibilityEnum.Specific, visibleTo: playersOfCell, visibleToTeams: toggled,
          label: cell.label};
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
        if (existing.visibility === VisibilityEnum.All && !existing.label && !existing.unused) {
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
        if (existing.visibility === VisibilityEnum.None && !existing.label && !existing.unused) {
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

  addManualTrigger() {
    this.dialog.open(AddEditManualTriggerComponent, {
      width: '1000px',
      height: '700px',
      data: {
        manualTriggers: this.manualTriggersArray.value,
        players: this.playersArray.value
      }
    }).afterClosed().subscribe((newButtons) => {
      if (newButtons) {
        console.log("new button", newButtons)
        recreateFormArray(this.manualTriggersArray, newButtons);
      }
      console.log(this.gameForm.value)
    });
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

  /** Opens the Game Features dialog and stores the chosen module keys in the form. */
  openEditModules() {
    combineLatest([this.catalogService.catalog$, this.catalogService.usedModules$]).pipe(take(1))
      .subscribe(([catalog, used]) => {
        const data: EditModulesData = {
          modules: catalog.modules,
          chosen: this.gameForm.get('modules').value ?? [],
          used: [...used],
        };
        this.dialog.open(EditModulesComponent, {width: '560px', maxWidth: '95vw', data})
          .afterClosed().subscribe((modules?: string[]) => {
          if (modules) this.gameForm.get('modules').setValue(modules);
        });
      });
  }

  openEditPlayers() {
    this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
      this.dialog.open(EditPlayersComponent, {
        width: '1000px',
        height: '700px',
        data: {
          players: this.playersArray.value,
          teams: this.gameForm.get('teams').value ?? [],
          teamsEnabled: enabled.has('teams'),
        }
      }).afterClosed().subscribe((result?: { players: Player[], teams: Team[] }) => {
        if (result) {
          this.gameForm.get('teams').setValue(result.teams);
          recreateFormArray(this.playersArray, result.players);
        }
      });
    });
  }

  /** Checks the game being built against the engine's rules and shows the findings. */
  async checkGame() {
    const game = this.gameForm.value as Game;
    game.grid = filterDictBySize<number, GridItem>(game.grid, game.width * game.height);
    const checks = await this.checker.check(game);
    this.dialog.open(GameChecksDialogComponent, {width: '640px', maxWidth: '95vw', data: {checks}});
  }

  /** Opens the Game Variables dialog and stores the definitions in the form. */
  openEditVariables() {
    this.catalogService.enabledModules$.pipe(take(1)).subscribe(enabled => {
      const draft = this.gameForm.value;
      const data: EditVariablesData = {
        startingDeck: draft.startingDeck ?? [],
        variables: draft.variables ?? [],
        players: draft.players ?? [],
        // Only creator-made teams: a player on their own is picked under "Specific players" instead.
        teams: (draft.teams ?? []).map((t: Team) => ({value: t.id, display: t.name})),
        teamsEnabled: enabled.has('teams'),
      };
      this.dialog.open(EditVariablesComponent, {width: '900px', maxWidth: '95vw', data, autoFocus: false})
        .afterClosed().subscribe((result?: EditVariablesResult) => {
        if (!result) return;
        this.gameForm.get('variables').setValue(result.variables);
        // Card values typed by hand live on the deck cards (one copy of a card can differ from another).
        if (result.startingDeck.length === this.startingDeckArray.length)
          result.startingDeck.forEach((card, i) => this.startingDeckArray.at(i).setValue(card));
      });
    });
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
