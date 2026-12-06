import {Component, inject} from '@angular/core';
import {MatDialogClose, MatDialogContent} from '@angular/material/dialog';
import {MatSlideToggle} from '@angular/material/slide-toggle';
import {MatButton} from '@angular/material/button';
import {DialogHeaderComponent} from '../../../_reusable-components/dialog-header/dialog-header.component';
import {AppearancePickerComponent} from './appearance-picker.component';
import {Appearance, PlayerAppearance, ThemeService} from '../../services/theme.service';

/** A player's own look on this browser: wins over the game's choices. */
@Component({
  selector: 'app-appearance-settings',
  imports: [DialogHeaderComponent, MatDialogContent, AppearancePickerComponent, MatSlideToggle, MatButton, MatDialogClose],
  template: `
    <app-dialog-header icon="palette" title="Look & feel"></app-dialog-header>
    <mat-dialog-content class="content">
      <p class="hint">Your choices, on this browser only. "Game's choice" uses what the game maker picked.</p>
      <app-appearance-picker (valueChange)="change($event)" [value]="choice"
                             defaultLabel="Game's choice"></app-appearance-picker>
      <div class="motion">
        <mat-slide-toggle (change)="setReduceMotion($event.checked)" [checked]="!!choice.reduceMotion">
          Reduce motion (no card animations)
        </mat-slide-toggle>
        <mat-slide-toggle (change)="setShowHoveredCard($event.checked)" [checked]="!!choice.showHoveredCard"
                          title="In a hand, row or column of overlapping cards, the card under your mouse is drawn over its neighbours so you see all of it.">
          Show the card I point at fully
        </mat-slide-toggle>
      </div>
      <div class="actions">
        <button (click)="reset()" mat-button>Use the game's look</button>
        <button color="accent" mat-dialog-close mat-raised-button>Done</button>
      </div>
    </mat-dialog-content>
  `,
  styles: [`
    .content {
      display: flex;
      flex-direction: column;
      gap: 18px;
      padding-top: 16px !important;
    }

    .hint {
      margin: 0;
      color: var(--text-muted);
    }

    .motion {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }

    .actions {
      display: flex;
      justify-content: flex-end;
      gap: 8px;
    }
  `]
})
export class AppearanceSettingsComponent {
  private themeService = inject(ThemeService);

  choice: PlayerAppearance;

  constructor() {
    this.choice = this.themeService.playerChoice;
  }

  change(value: Appearance) {
    this.themeService.setPlayerChoice(value);
    this.choice = this.themeService.playerChoice;
  }

  setReduceMotion(on: boolean) {
    this.themeService.setPlayerChoice({reduceMotion: on});
    this.choice = this.themeService.playerChoice;
  }

  setShowHoveredCard(on: boolean) {
    this.themeService.setPlayerChoice({showHoveredCard: on});
    this.choice = this.themeService.playerChoice;
  }

  reset() {
    this.themeService.setPlayerChoice({theme: null, table: null, cardBack: null, cardFace: null, animationSpeed: null});
    this.choice = this.themeService.playerChoice;
  }
}
