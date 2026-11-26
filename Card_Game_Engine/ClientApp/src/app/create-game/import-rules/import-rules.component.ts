import {Component, Inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {FormBuilder, FormGroup, FormsModule} from "@angular/forms";
import {MatFormField, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatButton} from "@angular/material/button";
import {gameJson} from "./dummy-rules";
import {SignalRService} from "../../shared/services/signalr.service";
import {applyGameToForm, parseGameJson} from "./game-json";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";

@Component({
  selector: 'app-import-rules',
  standalone: true,
  imports: [
    MatDialogContent,
    MatFormField,
    FormsModule,
    MatInput,
    MatDialogActions,
    MatButton,
    MatLabel,
    DialogHeaderComponent,
  ],
  templateUrl: './import-rules.component.html',
  styleUrls: ['./import-rules.component.scss']
})
export class ImportRulesComponent {
  gameJson: string = gameJson;
  form: FormGroup = this.service.createGameForm;

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: any,
    public dialogRef: MatDialogRef<ImportRulesComponent>,
    private fb: FormBuilder,
    private service: SignalRService
  ) {
  }

  error = '';

  onSubmit() {
    try {
      applyGameToForm(this.form, this.fb, parseGameJson(this.gameJson));
      this.dialogRef.close();
    } catch (e: any) {
      this.error = e?.message ?? String(e);
    }
  }
}
