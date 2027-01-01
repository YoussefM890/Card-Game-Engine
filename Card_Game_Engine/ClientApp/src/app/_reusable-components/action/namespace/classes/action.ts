import {ActionEnum} from "../enums/action.enum";
import {Parameter} from "../../../parameter/namespace/classes/parameter";
import {Needs, OneField} from "../../../../shared/models/classes/engine-catalog";

export class Action {
  id: ActionEnum;
  display: string;
  /** The settings its list offers. */
  parameters: Parameter[];
  /** All it can have, offered or not: to read what stands in a rule. */
  known: Parameter[];
  /** It stands in the list. (Else its feature is off, or the tutorial hasn't handed it out yet.) */
  offered = true;
  sentence?: string;
  /** v0.63: the options that come by themselves (needed-options.ts). */
  needs?: Needs;
  /** v0.63: its settings that are one field (one-field.ts). */
  fields?: OneField[];

  constructor(id: number, display: string, parameters: Parameter[] = [], sentence?: string, needs?: Needs, fields?: OneField[]) {
    this.id = id;
    this.display = display;
    this.parameters = this.known = parameters;
    this.sentence = sentence;
    this.needs = needs;
    this.fields = fields;
  }
}
