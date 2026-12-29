import {Component, inject} from '@angular/core';
import {MatDialogClose, MatDialogContent} from '@angular/material/dialog';
import {MatSlideToggle} from '@angular/material/slide-toggle';
import {MatButton} from '@angular/material/button';
import {DialogHeaderComponent} from '../../../_reusable-components/dialog-header/dialog-header.component';
import {AppearancePickerComponent} from './appearance-picker.component';
import {Appearance, CARD_ZOOM_AFTER, CELL_NAMES, CellNames, PlayerAppearance, ThemeService} from '../../services/theme.service';
import {SoundService} from '../../services/sound.service';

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
        <mat-slide-toggle (change)="setShowHoveredCard($event.checked)" [checked]="!!choice.showHoveredCard">
          Show the card I point at fully
        </mat-slide-toggle>
        <small class="help">In a hand, row or column of overlapping cards, the card under your pointer is drawn over its neighbours so you see all of it.</small>
        <mat-slide-toggle (change)="setCardZoom($event.checked)" [checked]="cardZoom" [disabled]="zoomOffHere">
          Zoom the card I rest on or hold
        </mat-slide-toggle>
        <small class="help">{{ cardZoomHelp() }}</small>
        @if (cardZoom) {
          <label class="zoom-after">
            <span>With the mouse, after {{ zoomAfter }} s</span>
            <input (input)="setZoomAfter($event)" [max]="ZOOM_AFTER.max" [min]="ZOOM_AFTER.min" [value]="zoomAfter" step="0.1" type="range">
          </label>
        }
      </div>
      <div class="names">
        <span class="names-title">Cell names on the table</span>
        <div aria-label="Cell names on the table" class="names-buttons" role="radiogroup">
          @for (option of cellNames; track option.id) {
            <button (click)="setCellNames(option.id)" [attr.aria-checked]="(choice.cellNames ?? 'always') === option.id"
                    [class.active]="(choice.cellNames ?? 'always') === option.id" [attr.aria-label]="option.name + ': ' + option.help" role="radio"
                    type="button">{{ option.name }}</button>
          }
        </div>
        <small class="help names-help">{{ cellNamesHelp() }}</small>
      </div>
      <div class="sound">
        <span class="section-title">Sound</span>
        @if (sound.hasSounds() === false && sound.hasMusic() === false) {
          <p class="hint">This version of the app has no sounds yet.</p>
        }
        @if (sound.hasSounds() !== false) {
        <div class="sound-row">
          <mat-slide-toggle (change)="sound.change({sounds: $event.checked})" [checked]="sound.settings().sounds"
                            >
            Sounds
          </mat-slide-toggle>
          <input (input)="setVolume('volume', $event)" [disabled]="!sound.settings().sounds"
                 [value]="sound.settings().volume * 100" aria-label="Sounds volume" max="100" min="0" step="5"
                 type="range">
        </div>
        <small class="help">Cards sliding, landing and being shuffled, your move coming up, messages.</small>
        }
        @if (sound.hasMusic() !== false) {
        <div class="sound-row">
          <mat-slide-toggle (change)="sound.playMusic($event.checked)" [checked]="sound.musicOn()"
                            >
            Music
          </mat-slide-toggle>
          <input (input)="setVolume('musicVolume', $event)" [disabled]="!sound.musicOn()"
                 [value]="sound.settings().musicVolume * 100" aria-label="Music volume" max="100" min="0" step="5"
                 type="range">
        </div>
        <small class="help">{{ sound.tune() ? "This game's own tune." : 'One quiet tune at the table.' }} It stops when you leave the table or the page.</small>
        }
        @if (sound.settings().muted && (sound.hasSounds() || sound.hasMusic())) {
          <p class="hint">Sound is muted (the speaker button at the top). Switching one on here unmutes it.</p>
        }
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

    .zoom-after {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 6px 18px;
      font-size: 14px;
    }

    .zoom-after input {
      flex: 1;
      min-width: 140px;
      max-width: 260px;
      accent-color: var(--accent);
    }

    // No mouse, nothing to rest: a finger holds the card
    @media not all and (any-hover: hover) {
      .zoom-after {
        display: none;
      }
    }

    .names {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 10px 14px;
    }

    .names-buttons {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
    }

    .names-buttons button {
      padding: 6px 14px;
      border-radius: 999px;
      border: 1px solid var(--border-strong);
      background: none;
      color: var(--text-muted);
      font: 13px var(--font-body);
      cursor: pointer;
    }

    .names-buttons button:hover {
      color: var(--text);
    }

    .names-buttons button.active {
      border-color: var(--accent);
      color: var(--accent);
      background: color-mix(in srgb, var(--accent) 14%, transparent);
    }

    .sound {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }

    .section-title {
      font-size: 12px;
      font-weight: 700;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      color: var(--text-faint);
    }

    .sound-row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 10px 18px;
    }

    .sound-row mat-slide-toggle {
      min-width: 120px;
    }

    .sound-row input[type=range] {
      flex: 1;
      min-width: 140px;
      max-width: 260px;
      accent-color: var(--accent);
    }

    .sound-row input[type=range]:disabled {
      opacity: 0.4;
    }

    .help {
      color: var(--text-muted);
      font-size: 12px;
      line-height: 1.4;
    }

    // Done stays in view while the choices scroll.
    .actions {
      position: sticky;
      bottom: -20px;
      z-index: 1;
      display: flex;
      justify-content: flex-end;
      gap: 8px;
      padding: 10px 0 12px;
      margin-bottom: -8px;
      background: var(--surface-1);
      border-top: 1px solid var(--border);
    }

    @media (pointer: coarse) {
      .actions button {
        min-height: 44px;
      }
    }
  `]
})
export class AppearanceSettingsComponent {
  private themeService = inject(ThemeService);
  readonly sound = inject(SoundService);

  choice: PlayerAppearance;
  readonly cellNames = CELL_NAMES;
  readonly ZOOM_AFTER = CARD_ZOOM_AFTER;

  constructor() {
    this.choice = this.themeService.playerChoice;
    // Finds out whether this build has sounds at all
    void this.sound.prepare();
  }

  /** What the picked "Cell names" choice does (shown as text: a finger can't hover). */
  cellNamesHelp(): string {
    const id = this.choice.cellNames ?? 'always';
    return this.cellNames.find(o => o.id === id)?.help ?? '';
  }

  setVolume(which: 'volume' | 'musicVolume', event: Event) {
    this.sound.change({[which]: Number((event.target as HTMLInputElement).value) / 100});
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

  /** v0.61: the game at the table has the big card off: said in place, and the player's own choice waits for other games. */
  get zoomOffHere(): boolean {
    return this.themeService.current.cardZoomOffHere;
  }

  get cardZoom(): boolean {
    return this.themeService.current.cardZoom;
  }

  cardZoomHelp(): string {
    if (this.zoomOffHere) return `This game has it off. In other games it is ${this.choice.cardZoom !== false ? 'on' : 'off'}, as you left it.`;
    return this.cardZoom
      ? 'Rest the mouse on a card, or hold it with a finger, to see it big. A very small card shows only its first two values: the big one shows them all.'
      : "Cards stay as they are. A very small card shows only its first two values, and you can't see its others while this is off.";
  }

  get zoomAfter(): number {
    return this.themeService.current.cardZoomAfter;
  }

  setZoomAfter(event: Event) {
    this.themeService.setPlayerChoice({cardZoomAfter: Number((event.target as HTMLInputElement).value)});
    this.choice = this.themeService.playerChoice;
  }

  setCardZoom(on: boolean) {
    this.themeService.setPlayerChoice({cardZoom: on});
    this.choice = this.themeService.playerChoice;
  }

  setCellNames(value: CellNames) {
    this.themeService.setPlayerChoice({cellNames: value});
    this.choice = this.themeService.playerChoice;
  }

  reset() {
    this.themeService.setPlayerChoice({theme: null, table: null, cardBack: null, cardFace: null, animationSpeed: null});
    this.choice = this.themeService.playerChoice;
  }
}
