import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {Component, OnInit, inject, DestroyRef} from '@angular/core';
import {ButtonBotsPressEnum, ButtonWhenUnavailableEnum, MAX_MANUAL_TRIGGERS} from "../namespace/classes/manual-trigger";
import {FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {
  MatCell,
  MatCellDef,
  MatColumnDef,
  MatHeaderCell,
  MatHeaderCellDef,
  MatHeaderRow,
  MatHeaderRowDef,
  MatRow,
  MatRowDef,
  MatTable
} from "@angular/material/table";
import {MatFormField, MatLabel} from "@angular/material/form-field";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatInput} from "@angular/material/input";
import {VisibilityEnum} from "../namespace/enums/visibility.enum";
import {MatOption, MatSelect} from "@angular/material/select";
import {visibilityOptions} from '../namespace/constants/visibility-options';
import {MatIcon} from "@angular/material/icon";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {recreateFormArray, validateForm} from "../../shared/functions/global";
import {ManualTrigger} from "../namespace/classes/manual-trigger";
import {Player} from "../namespace/classes/player";
import {SignalRService} from "../../shared/services/signalr.service";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";

export interface Data {
  manualTriggers: ManualTrigger[];
  players: Player  [];
}
@Component({
  selector: 'app-add-edit-button',
  imports: [FormulaInkDirective,
    MatTable,
    ReactiveFormsModule,
    MatFormField,
    MatCell,
    MatHeaderCell,
    MatColumnDef,
    MatHeaderCellDef,
    MatCellDef,
    MatHeaderRowDef,
    MatRowDef,
    MatButton,
    MatHeaderRow,
    MatRow,
    MatInput,
    MatLabel,
    MatSelect,
    MatOption,
    MatIcon,
    MatIconButton,
    DialogHeaderComponent,
  ],
  templateUrl: './add-edit-manual-trigger.component.html',
  styleUrl: './add-edit-manual-trigger.component.scss'
})
export class AddEditManualTriggerComponent implements OnInit {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  data = inject<Data>(MAT_DIALOG_DATA);
  private fb = inject(FormBuilder);
  private dialogRef = inject<MatDialogRef<AddEditManualTriggerComponent>>(MatDialogRef);
  private signalrService = inject(SignalRService);

  form: FormGroup;
  readonly maxTriggers = MAX_MANUAL_TRIGGERS;
  readonly whenUnavailable = ButtonWhenUnavailableEnum;
  readonly botsPress = ButtonBotsPressEnum;
  displayedColumns: string[] = ['name', 'description', 'visibleTo', 'availableWhen', 'actions'];
  dataSource = []
  visibilityOptions = visibilityOptions.filter(option => option.value !== VisibilityEnum.None)
  players: Player[] = [];

  get manualTriggersArray() {
    return this.form.get('manualTriggers') as FormArray;
  }

  ngOnInit() {
    this.listenToPlayers()
    this.createForm();
  }

  listenToPlayers() {
    this.signalrService.Players$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(players => {
      this.players = players;
    });
  }
  createForm() {
    console.log("manual triggers data", this.data.manualTriggers)
    this.form = this.fb.group({
      manualTriggers: this.fb.array([]),
    });
    recreateFormArray(this.manualTriggersArray,
      this.data.manualTriggers.map((t: any) =>
        ({...t, availableWhen: t.availableWhen ?? '', shownWhen: t.shownWhen ?? '', whenUnavailable: t.whenUnavailable ?? ButtonWhenUnavailableEnum.GreyOut,
          botsPress: t.botsPress ?? ButtonBotsPressEnum.AnyTime})))
    if (this.manualTriggersArray.length === 0) {
      this.addManualTrigger();
    }
    this.dataSource = [...this.manualTriggersArray.controls]
    console.log("datasource value ", this.dataSource[0].value)
  }

  addManualTrigger() {
    const length = this.manualTriggersArray.length;
    const firstId = this.players[0]?.id ?? this.data.players?.[0]?.id;
    const defaultVisibleTo = firstId !== undefined && firstId !== null ? [firstId] : [];
    this.manualTriggersArray.push(this.fb.group({
      id: [-(length + 1), Validators.required],
      name: [null, Validators.required],
      description: [null],
      visibleTo: [defaultVisibleTo],
      availableWhen: [''],
      shownWhen: [''],
      whenUnavailable: [ButtonWhenUnavailableEnum.GreyOut],
      botsPress: [ButtonBotsPressEnum.AnyTime],
    }));
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  removeManualTrigger(index: number) {
    this.manualTriggersArray.removeAt(index);
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  duplicateManualTrigger(index: number) {
    const triggerToDuplicate = this.manualTriggersArray.at(index);
    const newTrigger = this.fb.group({
      id: [-(this.manualTriggersArray.length + 1), Validators.required],
      name: [triggerToDuplicate.value.name, Validators.required],
      description: [triggerToDuplicate.value.description],
      visibleTo: [[...(triggerToDuplicate.value.visibleTo || [])]],
      availableWhen: [triggerToDuplicate.value.availableWhen ?? ''],
      shownWhen: [triggerToDuplicate.value.shownWhen ?? ''],
      whenUnavailable: [triggerToDuplicate.value.whenUnavailable ?? ButtonWhenUnavailableEnum.GreyOut],
      botsPress: [triggerToDuplicate.value.botsPress ?? ButtonBotsPressEnum.AnyTime],
    });
    this.manualTriggersArray.insert(index + 1, newTrigger);
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  onSubmit() {
    if (!validateForm(this.form)) {
      return;
    }
    this.dialogRef.close(this.manualTriggersArray.value);
  }

  getPlayer(id: number): Player | undefined {
    return this.data.players.find(player => player.id === id);
  }

}
