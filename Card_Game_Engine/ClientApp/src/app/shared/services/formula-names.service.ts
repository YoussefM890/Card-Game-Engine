import {Injectable, inject} from '@angular/core';
import {SignalRService} from "./signalr.service";
import {FormulaNames, formulaNamesOf} from "../functions/formula-parts";

/**
 * The names formulas of the game being built can read (its variables and whose they are, what its cards have, its
 * tables' columns, functions, and the players, teams and choices that are values), kept until they change.
 */
@Injectable({providedIn: 'root'})
export class FormulaNamesService {
  private signalr = inject(SignalRService);
  private static readonly PARTS = ['variables', 'cardColumns', 'tables', 'functions', 'timers', 'players', 'teams'] as const;
  private memo: { parts: unknown[], names: FormulaNames } | null = null;

  get names(): FormulaNames {
    const game = this.signalr.createGameForm?.value ?? {};
    const parts = FormulaNamesService.PARTS.map(key => game[key]);
    if (!this.memo || parts.some((part, i) => part !== this.memo!.parts[i])) {
      this.memo = {parts, names: formulaNamesOf(game)};
    }
    return this.memo.names;
  }
}
