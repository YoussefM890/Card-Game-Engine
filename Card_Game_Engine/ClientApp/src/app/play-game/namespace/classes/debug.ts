/** The host's debugger (v0.31): modes, and what the server sends after every change (ReceiveDebug). */
export enum DebugModeEnum {
  Off = 0,
  /** Stop when an event starts and after every action. */
  Step = 1,
  /** Run until a breakpoint: a rule about to act, or a watched variable changing. */
  Breakpoints = 2,
}

export enum LogKindEnum {
  Event = 0,
  Action = 1,
  Problem = 2,
  Trap = 3,
  Pause = 4,
}

export interface DebugAction {
  rulePath: string | null;
  /** The builder's number of the rule (v0.54): what people are shown; the path tells rules apart. */
  ruleNumber: string | null;
  /** The row a rule written for each row runs for here ("Player 2"): two waiting copies look the same without it. */
  ruleRow: string | null;
  ruleDescription: string | null;
  text: string;
}

export interface DebugLogLine {
  step: number;
  kind: LogKindEnum;
  text: string;
  rulePath: string | null;
  ruleNumber: string | null;
}

export interface DebugVariable {
  id: number;
  name: string;
  value: string;
}

/** A trigger now: holds (null = an event such as a button), and the values its formula reads. */
export interface DebugTrigger {
  text: string;
  holds: boolean | null;
  values: string | null;
}

/** v0.53: what a rule's list holds as the debugger draws it: a "for each row" block (with its own items) or a step's line. */
export interface DebugItem {
  kind: 'block' | 'step';
  /** A step: its sentence. */
  text?: string | null;
  /** A block: its table, the name it gives its row, and its where. */
  each?: string | null;
  as?: string | null;
  where?: string | null;
  items?: DebugItem[] | null;
}

export interface DebugRule {
  path: string;
  number: string;
  description: string | null;
  depth: number;
  triggers: DebugTrigger[];
  /** v0.53: the rule's list (blocks and steps), when the engine sends it. */
  items?: DebugItem[] | null;
}

export interface DebugView {
  mode: DebugModeEnum;
  paused: boolean;
  pauseReason: string | null;
  event: string | null;
  queue: DebugAction[];
  log: DebugLogLine[];
  variables: DebugVariable[];
  rules: DebugRule[];
  history: number;
  ruleBreakpoints: string[];
  watchedVariables: number[];
}
