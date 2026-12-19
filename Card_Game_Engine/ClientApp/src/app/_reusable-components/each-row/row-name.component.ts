import {Component, computed, input, output} from '@angular/core';
import {MatTooltip} from '@angular/material/tooltip';
import {MatFormField} from '@angular/material/form-field';
import {MatInput} from '@angular/material/input';
import {rowNameProblem} from '../../shared/functions/row-table';

/**
 * v0.52: "as [lane]" after "For each row of": what the part calls its row, so a block inside another "for each"
 * can say which row it means (lane.Player, row.Player). Empty: "row". Engine: Rule.As / Action.As.
 */
@Component({
  selector: 'app-row-name',
  imports: [MatTooltip, MatFormField, MatInput],
  template: `
    <span class="kw">as</span>
    <mat-form-field [class.bad]="!!problem()" appearance="outline" class="row-name">
      <input #box (change)="set(box.value)" [value]="value() ?? ''" matInput
             [matTooltip]="problem() ?? help"
             aria-label="What the row is called in formulas (empty: row)" placeholder="row" spellcheck="false">
    </mat-form-field>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 6px;
    }

    .kw {
      font-size: 11px;
      font-weight: 800;
      letter-spacing: 0.1em;
      text-transform: uppercase;
      color: var(--row-name-kw, var(--text-muted));
    }

    // The same compact field as a step's value (parameter.component.scss .compact-field)
    .row-name {
      width: 84px;

      ::ng-deep {
        .mat-mdc-form-field-subscript-wrapper {
          display: none;
        }

        .mdc-text-field--outlined {
          --mat-form-field-outlined-container-shape: 4px;
          height: 28px !important;
          padding: 0 10px;
        }

        .mat-mdc-form-field-infix {
          padding-top: 0 !important;
          padding-bottom: 0 !important;
          min-height: 28px !important;
          height: 28px !important;
          width: auto;
          display: flex;
          align-items: center;
        }

        .mdc-notched-outline__leading,
        .mdc-notched-outline__notch,
        .mdc-notched-outline__trailing {
          border-color: var(--chip-border, var(--gray-300)) !important;
        }

        input.mat-mdc-input-element {
          font-size: 0.75rem;
          line-height: 1.5;
          margin-top: 2px;
        }
      }

      &.bad ::ng-deep {
        .mdc-notched-outline__leading,
        .mdc-notched-outline__notch,
        .mdc-notched-outline__trailing {
          border-color: var(--danger, #d9534f) !important;
        }
      }
    }
  `,
})
export class RowNameComponent {
  readonly value = input<string | null | undefined>('');
  readonly valueChange = output<string>();

  readonly help = 'What this calls its row in formulas: with lane, write lane.Player. Empty: row. Name it when this is ' +
    'inside another "for each", so both rows can be reached.';

  readonly problem = computed(() => rowNameProblem(this.value()));

  set(text: string) {
    this.valueChange.emit(text.trim());
  }
}
