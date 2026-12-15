import {Trigger} from "../../../trigger/namespace/classes/trigger";
import {Action} from "../../../action/namespace/classes/action";

export interface Rule {
  triggers: Trigger[];
  actions: Action[];
  rules: Rule[];
  /** Finish this rule before others react (see the engine's Rule.FinishFirst). */
  finishFirst?: boolean;
  /** A table's name: the rule runs once for each of its rows (kept as written, no editor yet). */
  each?: string;
}
