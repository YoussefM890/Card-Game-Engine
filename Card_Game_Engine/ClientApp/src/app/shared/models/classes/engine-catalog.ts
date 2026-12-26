import {ParameterValueTypeEnum} from "../../../_reusable-components/parameter/namespace/enums/parameter-value-type.enum";

/** Mirrors the backend Engine/Definitions.cs records served by GET api/catalog. */

export interface OptionDefinition {
  value: any;
  display: string;
  description?: string;
}

export interface ParameterDefinition {
  id: number;
  key: string;
  display: string;
  description?: string;
  /** A short line shown under the box itself (description is only a tooltip). */
  note?: string;
  type: ParameterValueTypeEnum;
  options: OptionDefinition[];
  /** Runtime option list the builder fills in itself (see OptionSources). */
  optionSource?: string;
  filterType?: number;
  default?: string;
  cannotBeUsedWith: number[];
  canBeDuplicated: boolean;
  /** Id of another parameter of the same trigger/action this one depends on (e.g. its variable). */
  dependsOn?: number;
  /** Module this parameter needs; hidden while that module is off. */
  module?: string;
  /** For a variable picker: the variable types (VariableTypeEnum) and scopes it works with (missing = any). */
  variableTypes?: number[] | null;
  variableScopes?: number[] | null;
  /** v0.53: a variable picker that also takes a formula giving a variable (lane.Damage). */
  takesFormula?: boolean;
  /** v0.53: an optional box that only applies to variables of these scopes (For players: Player...); missing = any. */
  appliesToScopes?: number[] | null;
  /** v0.59: the same for the variable's type. */
  appliesToTypes?: number[] | null;
  /** v0.53: a box that takes one cell: it gets the board button, a click on a cell picks it. */
  oneCell?: boolean;
  /** v0.56: only how it looks on the table, never what the rules do: shown under "Looks", not under + Option. */
  look?: boolean;
  /** v0.57: one of a list, or a formula giving one: "color", "icon" or "sound". */
  picker?: string;
  /** v0.57: what such a setting is when nothing is picked, the first line of its list ("No icon"). */
  whenLeftOut?: string | null;
  /** v0.59: a look that belongs to the step's effect. */
  ofEffect?: boolean;
  /** v0.59: a cards-or-cells setting that takes players too. */
  takesPlayers?: boolean;
}

export interface ElementDefinition {
  id: number;
  key: string;
  display: string;
  description?: string;
  /** How the builder reads it as a sentence; {key} = a parameter, [ ... ] = left out when unset. */
  sentence?: string;
  module: string;
  parameters: ParameterDefinition[];
}

export enum TriggerKindEnum {
  Event = 0,
  Condition = 1,
}

/** v0.51: a word a trigger gives the rule it starts (Card Moved: moved), with its line. */
export interface GivenWord {
  word: string;
  note: string;
}

export interface TriggerDefinition extends ElementDefinition {
  kind: TriggerKindEnum;
  /** v0.51: the words it gives the rule it starts. */
  gives?: GivenWord[];
}

export type ActionDefinition = ElementDefinition;

/** A feature module: a group of triggers and actions a game switches on only if it uses it. */
export interface ModuleDefinition {
  key: string;
  display: string;
  description?: string;
  /** On in a new game. */
  defaultEnabled: boolean;
  /** Always on and not offered as a choice (the core engine). */
  alwaysOn: boolean;
}

export interface EngineCatalog {
  modules: ModuleDefinition[];
  triggers: TriggerDefinition[];
  actions: ActionDefinition[];
  /** v0.58: how well bots can play, from the weakest level to the strongest. */
  botLevels?: { key: string, name: string, about: string }[];
}

/** Names of runtime option lists, matching the backend's OptionSources. */
export const OptionSources = {
  Players: 'players',
  PlayersOrMe: 'playersOrMe',
  Teams: 'teams',
  Variables: 'variables',
  Timers: 'timers',
} as const;
