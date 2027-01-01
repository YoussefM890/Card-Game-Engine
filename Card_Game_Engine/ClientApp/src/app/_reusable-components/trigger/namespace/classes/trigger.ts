import {Parameter} from "../../../parameter/namespace/classes/parameter";
import {Needs} from "../../../../shared/models/classes/engine-catalog";

export class Trigger {
  id : number;
  display: string;
  /** The settings its list offers. */
  parameters: Parameter[];
  /** All it can have, offered or not: to read what stands in a rule. */
  known: Parameter[];
  /** It stands in the list. (Else its feature is off, or the tutorial hasn't handed it out yet.) */
  offered = true;
  sentence?: string;
  /** v0.51: the words it gives the rule it starts (Card Moved: moved), from the engine's catalog. */
  gives: { word: string, note: string }[];
  /** v0.63: the options that come by themselves (needed-options.ts). */
  needs?: Needs;

  constructor(id: number, display: string, parameters: Parameter[] = [], sentence?: string,
              gives: { word: string, note: string }[] = [], needs?: Needs) {
    this.id = id;
    this.display = display;
    this.parameters = this.known = parameters;
    this.sentence = sentence;
    this.gives = gives ?? [];
    this.needs = needs;
  }
}
