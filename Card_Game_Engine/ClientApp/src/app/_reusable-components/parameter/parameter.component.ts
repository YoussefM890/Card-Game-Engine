import {Component, EventEmitter, Input, OnChanges, OnInit, Output, SimpleChanges} from '@angular/core';
import {FormArray, FormGroup, ReactiveFormsModule} from "@angular/forms";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {MatInputModule} from "@angular/material/input";
import {MatButtonModule} from "@angular/material/button";
import {MatIconModule} from "@angular/material/icon";
import {MatTooltipModule} from "@angular/material/tooltip";
import {Parameter} from "./namespace/classes/parameter";
import {ParameterValueTypeEnum} from "./namespace/enums/parameter-value-type.enum";
import {MatOptionModule} from "@angular/material/core";
import {MatDialog} from "@angular/material/dialog";
import {PositionsSelectorModalComponent} from "./positions-selector-modal/positions-selector-modal.component";
import {CsvToIntSet} from "../../shared/functions/global";
import {FilterModalComponent} from "./filter-modal/filter-modal.component";
import {FormulaBuilderModalComponent} from "./formula-builder-modal/formula-builder-modal.component";
import {SignalRService} from "../../shared/services/signalr.service";
import {VariableDefinition, VariableTypeEnum} from "../../create-game/namespace/classes/variable";

@Component({
  selector: 'app-parameter',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    MatOptionModule,
    MatInputModule,
    MatIconModule,
    MatButtonModule,
    MatTooltipModule
  ],
  templateUrl: './parameter.component.html',
  styleUrl: './parameter.component.scss',
})
export class ParameterComponent implements OnInit, OnChanges {
  protected readonly Array = Array;
  @Input() parameterForm: FormGroup;
  @Input() availableParameters: Parameter[] = [];
  /** The other parameters of the same trigger/action (a VariableValue reads its variable from them). */
  @Input() siblings: FormArray | null = null;
  @Output() parameterChange: EventEmitter<number> = new EventEmitter<number>();
  selectedParameter: Parameter;
  types = ParameterValueTypeEnum;
  variableTypes = VariableTypeEnum;

  constructor(private dialog: MatDialog, private signalRService: SignalRService) {
  }

  /** For a VariableValue parameter: the variable chosen in the sibling parameter it depends on. */
  get variable(): VariableDefinition | undefined {
    const dependsOn = this.selectedParameter?.dependsOn;
    if (dependsOn == null || !this.siblings) return undefined;
    const variableId = this.siblings.value.find((p: any) => p.id === dependsOn)?.value;
    const variables: VariableDefinition[] = this.signalRService.createGameForm.value.variables ?? [];
    return variables.find(v => String(v.id) === String(variableId));
  }

  /**
   * Matches select options loosely: rule values are stored as text ("2") while option values may be
   * numbers (2), e.g. in imported or AI-made games.
   */
  readonly sameValue = (a: any, b: any): boolean => a != null && b != null && String(a) === String(b);

  /**
   * Like sameValue, but also accepts a name for a variable value ("Bid" for a choice, "Bob" for a player),
   * since the engine accepts names and the AI often writes them.
   */
  readonly sameVariableValue = (option: any, value: any): boolean => {
    if (this.sameValue(option, value)) return true;
    if (value == null) return false;
    const name = String(value).trim().toLowerCase();
    const choice = this.variable?.options?.find(o => String(o.id) === String(option));
    const player = this.players.find(p => String(p.id) === String(option));
    return (choice?.name ?? player?.role ?? '').toLowerCase() === name && name !== '';
  };

  /** The game's players, for player and player list values. */
  get players(): { id: number, role: string }[] {
    return this.signalRService.createGameForm.value.players ?? [];
  }

  /** A player list value as an array of ids, for the multi-select. */
  get playerListValue(): string[] {
    const value: string = this.valueControl.value ?? '';
    return value ? String(value).split(',').map(v => v.trim()) : [];
  }

  onPlayerListChange(ids: string[]) {
    this.valueControl.setValue(ids.join(','));
  }


  // Get the display value for multiselect (array) or regular value
  get displayValue() {
    const value = this.valueControl.value;
    if (this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect && typeof value === 'string') {
      // Convert CSV to array for display only
      if (!value || value.trim() === '') {
        return [];
      }
      return value.split(',').map(v => v.trim()).filter(v => v !== '')
        .map(v => isNaN(Number(v)) ? v : Number(v));
    }
    return value;
  }

  // TODO: this issue will have to be fixed in another way this is just a workaround

  ngOnInit(): void {
    this.initParameter()
  }

  //this method  handles updates when Drag & Drop swaps inputs
  ngOnChanges(changes: SimpleChanges): void {
    if (changes['parameterForm'] || changes['availableParameters']) {
      this.initParameter();
    }
  }

  private initParameter() {
    if (!this.availableParameters || !this.parameterForm) {
      return;
    }

    this.selectedParameter = this.availableParameters.find(p => p.id === this.parameterForm.value.id);

    // Ensure value control exists before accessing
    if (this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect && this.valueControl) {
      const currentValue = this.valueControl.value;
      if (currentValue === null || currentValue === undefined) {
        this.valueControl.setValue('', {emitEvent: false});
      }
    }
  }

  // TODO: this issue will have to be fixed in another way this is just a workaround (all 3 TODOs are related to the same issue)

  // Convert array back to CSV when multiselect value changes
  onMultiSelectChange(selectedValues: number[]) {
    const csvString = selectedValues && selectedValues.length > 0 ? selectedValues.join(',') : '';
    this.valueControl.setValue(csvString);
  }

  onParameterChange(paramId: number) {
    this.selectedParameter = this.availableParameters.find(p => p.id === paramId);
    this.parameterChange.emit(paramId);
  }

  get valueControl() {
    return this.parameterForm.get('value');
  }

  openPositionsSelectorModal(event: any) {
    event.preventDefault();
    event.stopPropagation();
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {
        positions: CsvToIntSet(this.valueControl.value ?? '')
      }
    }).afterClosed().subscribe((positionsString) => {
      this.valueControl.setValue(positionsString);
    });
  }

  openFilterSelectorModal(event: any) {
    event.preventDefault();
    event.stopPropagation();
    this.dialog.open(FilterModalComponent, {
      width: '1000px',
      height: '600px',
      data: {
        filterType: this.selectedParameter.args,
        filter: this.valueControl.value,
        // Card variables can be tested in card filters too.
        variables: this.signalRService.createGameForm.value.variables ?? [],
      }
    }).afterClosed().subscribe((filter) => {
      console.log('filter back from modal:', filter)
      this.valueControl.setValue(filter);
    });
  }

  openFormulaBuilderModal(event: any) {
    event.preventDefault();
    event.stopPropagation();
    this.dialog.open(FormulaBuilderModalComponent, {
      width: '1300px',
      height: '800px',
      data: {
        formula: this.valueControl.value
      }
    }).afterClosed().subscribe((formula) => {
      console.log('formula back from modal:', formula)
      this.valueControl.setValue(formula);
    });
  }
}
