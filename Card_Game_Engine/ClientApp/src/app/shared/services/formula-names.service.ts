import {Injectable, inject} from '@angular/core';
import {SignalRService} from "./signalr.service";
import {FormulaNames, formulaNamesOf} from "../functions/formula-parts";

/** The names formulas of the game being built can read (its variables, what its cards have), kept until they change. */
@Injectable({providedIn: 'root'})
export class FormulaNamesService {
  private signalr = inject(SignalRService);
  private memo: { variables: unknown, columns: unknown, tables: unknown, functions: unknown, names: FormulaNames } | null = null;

  get names(): FormulaNames {
    const game = this.signalr.createGameForm?.value ?? {};
    if (!this.memo || this.memo.variables !== game.variables || this.memo.columns !== game.cardColumns || this.memo.tables !== game.tables
      || this.memo.functions !== game.functions) {
      this.memo = {variables: game.variables, columns: game.cardColumns, tables: game.tables, functions: game.functions, names: formulaNamesOf(game)};
    }
    return this.memo.names;
  }
}
