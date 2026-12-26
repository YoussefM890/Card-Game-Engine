import {Component, OnInit, computed, inject, input} from '@angular/core';
import {FormArray, FormBuilder, FormGroup, Validators} from "@angular/forms";
import {MatFormField} from "@angular/material/form-field";
import {MatOption, MatSelect} from "@angular/material/select";
import {ActionParameterEnum} from "../../parameter/namespace/enums/parameter.enums";
import {Parameter} from "../../parameter/namespace/classes/parameter";
import {ParameterComponent} from "../../parameter/parameter.component";
import {SignalRService} from "../../../shared/services/signalr.service";

type WhoWon = 'players' | 'teams' | 'draw' | 'nobody' | 'notSaid';

/** The settings of a step that say who won, in the order the engine reads them: the one choice stands for all three. */
const WHO_WON = [ActionParameterEnum.NoWinner, ActionParameterEnum.WinningTeams, ActionParameterEnum.Winners];

/** Whether a setting is asked by "Who won?" itself: it is no option of its own, neither in the rows nor in their lists. */
export function askedByWhoWon(parameterId: unknown): boolean {
  return parameterId != null && WHO_WON.includes(Number(parameterId));
}

/**
 * v0.58: "Who won?" on End Game, one choice instead of three settings that exclude each other. Players and A team ask
 * only who beside it (a list, or a formula such as game.Winner).
 */
@Component({
  selector: 'app-who-won',
  imports: [MatFormField, MatSelect, MatOption, ParameterComponent],
  template: `
    <span class="name">Who won?</span>
    <mat-form-field appearance="outline" class="compact-field">
      <mat-select aria-label="Who won?" (selectionChange)="choose($event.value)" [value]="choice">
        <mat-option value="players">Players</mat-option>
        @if (hasTeams || choice === 'teams') {
          <mat-option value="teams">A team</mat-option>
        }
        <mat-option value="draw">A draw</mat-option>
        <mat-option value="nobody">Nobody</mat-option>
        <mat-option value="notSaid">Don't say</mat-option>
      </mat-select>
    </mat-form-field>
    @if (who; as box) {
      <app-parameter class="who" [parameterForm]="box" [availableParameters]="settingOf(box)" [siblings]="parameters()"
                     [asks]="choice === 'teams' ? 'Which team?' : 'Which players?'"></app-parameter>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 3px 12px;
      min-height: 32px;
    }

    .name {
      padding-left: 16px;
      font-size: 0.8rem;
      font-weight: 600;
    }

    mat-form-field {
      width: 150px;
    }

    .who {
      max-width: 100%;
      min-width: 0;
    }
  `,
})
export class WhoWonComponent implements OnInit {
  private fb = inject(FormBuilder);
  private signalr = inject(SignalRService);

  /** The step's boxes. */
  readonly parameters = input.required<FormArray>();
  /** What the step takes (the engine's catalog). */
  readonly definitions = input<Parameter[]>([]);

  /** Each of the three as the list of settings its box shows (one list each, so the box isn't built again). */
  private readonly settings = computed(() =>
    new Map(this.definitions().filter(p => askedByWhoWon(p.id)).map(p => [Number(p.id), [p]])));

  get hasTeams(): boolean {
    return (this.signalr.createGameForm?.value?.teams ?? []).length > 0;
  }

  /** The box that says who won. A file may have several: the first in the engine's order counts. */
  private get box(): FormGroup | undefined {
    const boxes = this.parameters().controls as FormGroup[];
    return WHO_WON.map(id => boxes.find(b => Number(b.value.id) === id)).find(b => b);
  }

  /** The box asking which players or which team. */
  get who(): FormGroup | null {
    const box = this.box;
    return box && Number(box.value.id) !== ActionParameterEnum.NoWinner ? box : null;
  }

  get choice(): WhoWon {
    const box = this.box?.value;
    switch (Number(box?.id)) {
      case ActionParameterEnum.Winners: return 'players';
      case ActionParameterEnum.WinningTeams: return 'teams';
      case ActionParameterEnum.NoWinner: return /(^|[\s_])draw\s*$/i.test(String(box.value ?? '')) ? 'draw' : 'nobody';
      default: return 'notSaid';
    }
  }

  settingOf(box: FormGroup): Parameter[] {
    return this.settings().get(Number(box.value.id)) ?? [];
  }

  ngOnInit() {
    // A step saved as "no one" without saying draw or nobody (the settings box allowed it once) shows and counts as
    // Nobody, so its file says it too. (Later: the form must not change while the page is being drawn.)
    const [box, choice] = [this.box, this.choice];
    if (box && (choice === 'draw' || choice === 'nobody') && box.value.value !== choice)
      queueMicrotask(() => box.get('value')?.setValue(choice));
  }

  choose(choice: WhoWon) {
    if (choice === this.choice) return;
    const boxes = this.parameters();
    for (let i = boxes.length - 1; i >= 0; i--) if (askedByWhoWon(boxes.at(i).value.id)) boxes.removeAt(i);
    if (choice === 'notSaid') return;
    const id = choice === 'players' ? ActionParameterEnum.Winners
      : choice === 'teams' ? ActionParameterEnum.WinningTeams : ActionParameterEnum.NoWinner;
    boxes.push(this.fb.group({
      id: [id, Validators.required],
      value: [id === ActionParameterEnum.NoWinner ? choice : '', Validators.required],
    }));
  }
}
