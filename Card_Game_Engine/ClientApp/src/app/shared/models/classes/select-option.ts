export class SelectOption {
  value: any;
  display: string;
  description?: string;
  /** v0.63: how a sentence says it, for a choice of a field ("visible as the cell says"). */
  said?: string;
  /** v0.63: offered only with this feature on. */
  module?: string;

  constructor(value: any, display: string, description?: string) {
    this.value = value;
    this.display = display;
    this.description = description;
  }
}
