import {ParameterValueTypeEnum} from "../../../_reusable-components/parameter/namespace/enums/parameter-value-type.enum";

/** Mirrors the backend Engine/Definitions.cs records served by GET api/catalog. */

export interface OptionDefinition {
  value: any;
  display: string;
  description?: string;
  /** v0.63: how a sentence says it, for a choice of a field. */
  said?: string;
  /** v0.63: offered only with this feature on. */
  module?: string;
}

/**
 * v0.63: settings of the file that exclude each other and are one field to a person: a choice, or things picked in lists, which
 * add up. A sentence says {key}.
 */
export interface OneField {
  key: string;
  display: string;
  /** How a sentence says the things picked: "visible to" Seat 1. */
  said: string;
  /** The id of the setting with the choices, those of the lists, and all of them. */
  choice: number;
  lists: number[];
  settings: number[];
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
  /** v0.63: the builder's feature it belongs to, where that is no module (features.ts); hidden while that one is off. */
  feature?: string;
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
  /** v0.63: the builder's feature it belongs to, where that is not its module (features.ts); hidden while that one is off. */
  feature?: string;
  parameters: ParameterDefinition[];
  /** What it can't do without: ids of its parameters, one of each group. */
  required?: number[][];
  /** v0.63: what else the builder puts there with it when it is picked, in the same groups. */
  comesWith?: number[][];
  /** v0.63: what only some choices made in it need. */
  needsWith?: NeededWith[];
  /** v0.63: settings that are one field. */
  oneFields?: OneField[];
}

/**
 * v0.63: one of the options `oneOf` is needed with some values of the option `choice`: with these (`with`), with all but these
 * (`unless`), or, with neither, when the choice is a variable the option applies to (appliesToScopes, appliesToTypes).
 */
export interface NeededWith {
  choice: number;
  oneOf: number[];
  with?: string[] | null;
  unless?: string[] | null;
}

/** What a step or trigger can't do without: one of each group, and what its choices need besides (needed-options.ts). */
export interface Needs {
  always: number[][];
  byChoice: NeededWith[];
}

/** v0.63: the options that come with it when it is picked, and with a choice made in it. */
export const needsOf = (element: ElementDefinition): Needs =>
  ({always: [...element.required ?? [], ...element.comesWith ?? []], byChoice: element.needsWith ?? []});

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
