import {Component, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatSlideToggle} from "@angular/material/slide-toggle";
import {MatIcon} from "@angular/material/icon";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {WhatCountsComponent} from "./what-counts/what-counts.component";
import {goalLines, goalToSave} from "./what-counts/what-counts";
import {ModuleDefinition} from "../../shared/models/classes/engine-catalog";

export interface EditModulesData {
  /** Every module from the catalog. Always-on ones are not shown. */
  modules: ModuleDefinition[];
  /** Keys the game currently switches on. */
  chosen: string[];
  /** Keys the rules use: shown as on and locked until those rules are removed. */
  used: string[];
  /** Players may take back their last move or button press (the host may take back anyone's). */
  allowUndo: boolean;
  settings: PlaySettings;
  /** The game as built so far (the open variant's own), for the bots' practice. */
  game: () => any;
}

/** v0.58: who may sit where, and what counts for bots that think ahead. */
export interface PlaySettings {
  playersChooseSeats: boolean;
  /** One line, or the list of them (as the game file has it). */
  botGoal: string | string[];
}

export interface EditModulesResult {
  modules: string[];
  allowUndo: boolean;
  settings: PlaySettings;
}

/** Lets the creator switch feature modules and play options on and off for this game. */
@Component({
  selector: 'app-edit-modules',
  imports: [MatButton, MatSlideToggle, MatIcon, DialogHeaderComponent, WhatCountsComponent],
  templateUrl: './edit-modules.component.html',
  styleUrl: './edit-modules.component.scss'
})
export class EditModulesComponent {
  private dialogRef = inject<MatDialogRef<EditModulesComponent, EditModulesResult>>(MatDialogRef);

  readonly modules: ModuleDefinition[];
  private readonly chosen: Set<string>;
  private readonly used: Set<string>;
  allowUndo: boolean;
  readonly settings: PlaySettings;
  readonly game: () => any;
  private goalNow: string[];

  /** The lines of what counts; the settings follow, so the page knows it has something to apply. */
  get goal(): string[] {
    return this.goalNow;
  }

  set goal(lines: string[]) {
    this.goalNow = lines;
    this.settings.botGoal = goalToSave(lines);
  }

  constructor() {
    const data = inject<EditModulesData>(MAT_DIALOG_DATA);

    this.modules = data.modules.filter(m => !m.alwaysOn);
    this.chosen = new Set(data.chosen);
    this.used = new Set(data.used);
    this.allowUndo = data.allowUndo;
    this.settings = {...data.settings};
    this.game = data.game;
    this.goalNow = goalLines(data.settings.botGoal);
  }

  isOn(module: ModuleDefinition): boolean {
    return this.chosen.has(module.key) || this.used.has(module.key);
  }

  get says(): boolean {
    return this.goal.some(line => !!line.trim());
  }

  isUsed(module: ModuleDefinition): boolean {
    return this.used.has(module.key);
  }

  toggle(module: ModuleDefinition, on: boolean) {
    on ? this.chosen.add(module.key) : this.chosen.delete(module.key);
  }

  save() {
    this.dialogRef.close({
      modules: this.modules.filter(m => this.isOn(m)).map(m => m.key),
      allowUndo: this.allowUndo,
      settings: {...this.settings},
    });
  }
}
