import {Parameter} from "../../../parameter/namespace/classes/parameter";

export class Trigger {
  id : number;
  display: string;
  parameters: Parameter[];
  sentence?: string;
  /** v0.51: the words it gives the rule it starts (Card Moved: moved), from the engine's catalog. */
  gives: { word: string, note: string }[];

  constructor(id: number, display: string, parameters: Parameter[] = [], sentence?: string,
              gives: { word: string, note: string }[] = []) {
    this.id = id;
    this.display = display;
    this.parameters = parameters;
    this.sentence = sentence;
    this.gives = gives ?? [];
  }
}
