import {Component, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogContent} from '@angular/material/dialog';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {RulesTextComponent} from '../../shared/components/rules-text/rules-text.component';

export interface HowToPlayData {
  name: string;
  description?: string | null;
  text?: string | null;
  /** The way the room plays, when it is not the game itself. */
  way?: { name: string, description?: string | null } | null;
}

/** v0.54: what the game is and how it is played, for anyone at the table (friends who joined by an invite never saw it). */
@Component({
  selector: 'app-how-to-play',
  imports: [MatDialogContent, DialogHeaderComponent, RulesTextComponent],
  template: `
    <app-dialog-header [title]="data.name || 'How to play'" icon="menu_book"></app-dialog-header>
    <mat-dialog-content class="selectable">
      @if (data.description) { <p class="about">{{ data.description }}</p> }
      @if (data.way; as way) {
        <p class="way"><b>You are playing: {{ way.name }}.</b> {{ way.description }}</p>
      }
      @if (data.text) { <app-rules-text [text]="data.text"></app-rules-text> }
    </mat-dialog-content>
  `,
  styles: `
    mat-dialog-content { max-width: 620px; font-size: calc(15px * var(--text-scale, 1)); color: var(--text); }
    p { margin: 0 0 12px; line-height: 1.5; white-space: pre-line; }
    .about { color: var(--text-muted); }
    .way { padding: 8px 12px; border-left: 4px solid var(--accent); background: var(--surface-2); border-radius: 8px; }
  `,
})
export class HowToPlayComponent {
  readonly data = inject<HowToPlayData>(MAT_DIALOG_DATA);
}
