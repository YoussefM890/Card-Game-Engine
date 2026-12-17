import {Component, inject} from '@angular/core';
import {FormArray, FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {recreateFormArray, validateForm} from "../../shared/functions/global";
import {AddEditManualTriggerComponent} from "../add-edit-manual-trigger/add-edit-manual-trigger.component";
import {PerspectiveEnum} from "../namespace/enums/perspective.enum";
import {MatButton, MatIconButton} from "@angular/material/button";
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
import {MatIcon} from "@angular/material/icon";
import {MatInput} from "@angular/material/input";
import {MatOption} from "@angular/material/autocomplete";
import {MatSelect} from "@angular/material/select";
import {perspectiveOptions} from "../namespace/constants/perspective-options";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {UsedInComponent} from "../../shared/components/used-in/used-in.component";
import {NameUsesService} from "../../shared/services/name-uses.service";

@Component({
  selector: 'app-edit-players',
  imports: [
    UsedInComponent,
    FormsModule,
    MatButton,
    MatCell,
    MatCellDef,
    MatColumnDef,
    MatFormField,
    MatHeaderCell,
    MatHeaderRow,
    MatHeaderRowDef,
    MatIcon,
    MatIconButton,
    MatInput,
    MatLabel,
    MatOption,
    MatRow,
    MatRowDef,
    MatSelect,
    MatTable,
    ReactiveFormsModule,
    MatHeaderCellDef,
    DialogHeaderComponent,
  ],
  templateUrl: './edit-players.component.html',
  styleUrl: './edit-players.component.scss'
})
export class EditPlayersComponent {
  data = inject(MAT_DIALOG_DATA);
  private fb = inject(FormBuilder);
  private uses = inject(NameUsesService);
  private dialogRef = inject<MatDialogRef<AddEditManualTriggerComponent>>(MatDialogRef);

  form: FormGroup;
  displayedColumns: string[] = ['role', 'description', 'side', 'delete'];
  /** Teams module on: show the teams editor and the Team column. */
  teamsEnabled = false;
  dataSource = []
  perspectiveOptions = perspectiveOptions;
  usedIds: number[] = [];

  get playersArray() {
    return this.form.get('players') as FormArray;
  }

  get teamsArray() {
    return this.form.get('teams') as FormArray;
  }


  ngOnInit() {
    this.createForm();
  }

  createForm() {
    this.form = this.fb.group({
      players: this.fb.array([]),
      teams: this.fb.array([]),
    });
    this.teamsEnabled = !!this.data.teamsEnabled;
    if (this.teamsEnabled) {
      this.displayedColumns = ['role', 'description', 'side', 'team', 'delete'];
    }
    for (const team of this.data.teams ?? []) {
      this.teamsArray.push(this.fb.group({
        id: [team.id], name: [team.name, [Validators.required]],
        // v0.49: a side made for you keeps its tag through this page (a change here approves it)
        ...(team.madeForYou ? {madeForYou: [true]} : {}),
      }));
    }
    this.usedIds = this.data.players.map((player: any) => player.id);
    recreateFormArray(this.playersArray, this.data.players.map((p: any) => ({...p, teamId: p.teamId ?? null})))
    this.dataSource = [...this.playersArray.controls]
    if (this.playersArray.length === 0) {
      this.addPlayer();
    }
  }

  addPlayer() {
    const length = this.playersArray.length;
    const nextId = this.usedIds.length > 0 ? Math.max(...this.usedIds.map(id => Math.abs(id))) + 1 : 1;
    this.usedIds.push(nextId);
    this.playersArray.push(this.fb.group({
      id: [-nextId, [Validators.required]],
      role: ['Player ' + (length + 1), [Validators.required]],
      description: [null],
      perspective: [this.getDefaultPerspective(), [Validators.required]],
      teamId: [null],
    }));
    this.dataSource = [...this.playersArray.controls];
  }

  /** Adds a team with the next free positive id (creator teams are positive, solo teams negative). */
  addTeam() {
    const ids = this.teamsArray.value.map((t: any) => t.id);
    const id = ids.length > 0 ? Math.max(...ids) + 1 : 1;
    this.teamsArray.push(this.fb.group({id: [id], name: ['Team ' + id, [Validators.required]]}));
  }

  /** Removes a team; its players go back to playing on their own. */
  removeTeam(index: number) {
    const id = this.teamsArray.at(index).value.id;
    if (!this.uses.confirmRemove({kind: 'team', id}, `The team "${this.teamsArray.at(index).value.name}"`)) return;
    this.teamsArray.removeAt(index);
    for (const player of this.playersArray.controls) {
      if (player.get('teamId').value === id) player.get('teamId').setValue(null);
    }
  }

  removePlayer(index: number) {
    const player = this.playersArray.at(index).value;
    if (!this.uses.confirmRemove({kind: 'player', id: player.id}, `The player "${player.role}"`)) return;
    this.playersArray.removeAt(index);
    this.dataSource = [...this.playersArray.controls];
  }

  onSubmit() {
    if (!validateForm(this.form)) {
      return;
    }
    this.dialogRef.close({players: this.playersArray.value, teams: this.teamsArray.value});
  }

  private getDefaultPerspective(): PerspectiveEnum {
    const balance = this.playersArray.controls.reduce((acc, control) => {
      const value = control.get('perspective')?.value;
      if (value === PerspectiveEnum.Bottom) return acc + 1;
      if (value === PerspectiveEnum.Top) return acc - 1;
      return acc;
    }, 0);

    // Prioritize Bottom if balance is 0 or more
    return balance <= 0 ? PerspectiveEnum.Bottom : PerspectiveEnum.Top;
  }
}
