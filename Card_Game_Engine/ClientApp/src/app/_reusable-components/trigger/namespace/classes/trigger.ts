import {Parameter} from "../../../parameter/namespace/classes/parameter";

export class Trigger {
  id : number;
  display: string;
  parameters: Parameter[];
  sentence?: string;

  constructor(id: number, display: string, parameters: Parameter[] = [], sentence?: string) {
    this.id = id;
    this.display = display;
    this.parameters = parameters;
    this.sentence = sentence;
  }
}
