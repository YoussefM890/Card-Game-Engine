import {Component, inject, input} from '@angular/core';
import {FormGroup} from '@angular/forms';
import {GameVariantsService} from '../../shared/services/game-variants.service';
import {goalLines, goalToSave} from './what-counts';
import {WhatCountsComponent} from './what-counts.component';

/** v0.63: the page Bot goals (before: a box on Features). What is written is kept as it is typed, like the tests. */
@Component({
  selector: 'app-goals-page',
  imports: [WhatCountsComponent],
  template: `
    <section data-focus="/botGoal" data-rule-words="acts">
      <app-what-counts (linesChange)="keep($event)" [game]="game" [lines]="lines"/>
    </section>
  `,
  styles: `
    section { max-width: 900px; padding: 16px 20px; border: 1px solid var(--border); border-radius: var(--radius-lg); background: var(--surface-1); }
  `,
})
export class GoalsPageComponent {
  private variants = inject(GameVariantsService);
  readonly form = input.required<FormGroup>();
  private written: string[] | null = null;

  /** (An empty line just added is no part of the game: it is kept here.) */
  get lines(): string[] {
    const saved = this.form().get('botGoal')?.value;
    if (!this.written || JSON.stringify(goalToSave(this.written)) !== JSON.stringify(goalToSave(goalLines(saved)))) this.written = goalLines(saved);
    return this.written;
  }

  readonly game = () => this.variants.shown(this.form());

  keep(lines: string[]) {
    this.written = lines;
    this.form().get('botGoal')?.setValue(goalToSave(lines));
  }
}
