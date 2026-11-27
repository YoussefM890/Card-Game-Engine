export class ManualTrigger {
  id: number;
  name: string;
  description: string;
  visibleTo: number[];
  /** Formula that must hold for the button to work, e.g. "[Current] = me". Empty = always. */
  availableWhen?: string | null;
  /** From the server during play: whether the button works for this player right now. */
  available?: boolean | null;
}
