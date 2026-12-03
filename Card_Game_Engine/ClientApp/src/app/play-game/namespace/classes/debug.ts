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
  ruleDescription: string | null;
  text: string;
}

export interface DebugLogLine {
  step: number;
  kind: LogKindEnum;
  text: string;
  rulePath: string | null;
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

export interface DebugRule {
  path: string;
  description: string | null;
  depth: number;
  triggers: DebugTrigger[];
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
