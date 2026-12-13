/**
 * One thing the game told its host while it was played (the server's GameNote). `check`: a rule that probably
 * doesn't do what was meant (the game went on as written); otherwise something broke and was skipped.
 */
export interface GameNote {
  text: string;
  check: boolean;
}
