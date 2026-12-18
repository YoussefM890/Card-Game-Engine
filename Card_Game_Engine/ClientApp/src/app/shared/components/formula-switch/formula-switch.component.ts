import {Component, input, output} from '@angular/core';
import {MatButtonModule} from '@angular/material/button';
import {MatIconModule} from '@angular/material/icon';
import {MatTooltipModule} from '@angular/material/tooltip';

/**
 * v0.50 (PO findings 10 and 23): the one switch of every box that may be picked or written as a formula (a value,
 * players, sides, cells): a list or the board, or a formula field. Put it in the box as its suffix (matSuffix).
 */
@Component({
  selector: 'app-formula-switch',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <button (click)="flip($event)" (mousedown)="$event.stopPropagation()" [attr.aria-pressed]="formula()"
            [attr.aria-label]="formula() ? pickTip() : writeTip()" [matTooltip]="formula() ? pickTip() : writeTip()"
            class="formula-switch" mat-icon-button type="button">
      <mat-icon>{{ formula() ? 'list' : 'functions' }}</mat-icon>
    </button>`,
  styles: [`:host { display: inline-flex; }`],
})
export class FormulaSwitchComponent {
  /** Whether the box is a formula field now. */
  readonly formula = input(false);
  readonly writeTip = input('Write a formula instead, e.g. game.Turn');
  readonly pickTip = input('Pick from the list instead');
  readonly switched = output<void>();

  flip(event: Event) {
    event.stopPropagation();
    event.preventDefault();
    this.switched.emit();
  }
}
