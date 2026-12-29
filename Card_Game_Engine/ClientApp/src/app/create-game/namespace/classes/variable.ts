/** Mirrors Engine/Variables/VariableDefinition.cs and Models/Global/Classes/Audience.cs. */

export enum VariableTypeEnum {
  Number = 0,
  Boolean = 1,
  /** One of an ordered list of named choices. */
  Enum = 2,
  Player = 3,
  PlayerList = 4,
  /** An ordered list of cards, each remembering the cell it was taken from (always one value for the game). */
  Cards = 5,
  /** One cell of the board, or none (always one value for the game). */
  Cell = 6,
}

/** Cards and Cell variables: one value for the whole game, no choices, Cards has no starting value. */
export function isPickVariableType(type: VariableTypeEnum | number | null | undefined): boolean {
  return Number(type) === VariableTypeEnum.Cards || Number(type) === VariableTypeEnum.Cell;
}

export enum VariableScopeEnum {
  Game = 0,
  Player = 1,
  Team = 2,
  /** One fixed value per card (points, penalties), worked out from a formula and exceptions. */
  Card = 3,
}

/** A card variable exception: cards for which the formula "when" is true get "value". */
export interface CardValueException {
  when: string;
  value: string;
}

export enum AudienceEnum {
  All = 0,
  Owner = 1,
  OwnersTeam = 2,
  SpecificPlayers = 3,
  SpecificTeams = 4,
}

/** Who may see something: a set of audiences (empty = nobody). */
export interface Visibility {
  audiences: AudienceEnum[];
  playerIds: number[];
  teamIds: number[];
}

export interface VariableOption {
  id: number;
  name: string;
  /** What the choice counts as in arithmetic and in < and > (empty = its place in the list). */
  number?: number | null;
  /** v0.45: the same, worked out when the game is loaded: written numbers, players() and teams(). */
  formula?: string | null;
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
}

export interface VariableDefinition {
  id: number;
  name: string;
  /** v0.50: what players see instead of the name (optional; left out when empty). */
  shownAs?: string | null;
  type: VariableTypeEnum;
  scope: VariableScopeEnum;
  /**
   * Text: number, true/false, choice id, player id, player ids comma-separated, or a cell number (Cell). v0.61: or a formula,
   * worked out once when the game starts (random(1, 6)); see startsByFormula.
   */
  initialValue?: string | null;
  options: VariableOption[];
  visibility: Visibility;
  /** Card variables only: the first matching exception gives a card its value, else initialValue. */
  exceptions?: CardValueException[];
  /** v0.41: an option, chosen by the host in the lobby (game variables: Number, Yes/No, Choice, Player). */
  askAtStart?: boolean;
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
  /** Numbers players choose (an option or the Ask action): the values allowed; null = any whole number. */
  choices?: number[] | null;
  min?: number | null;
  max?: number | null;
}

/** The types players can choose a value of (options and the Ask action). */
export function isAskableType(type: VariableTypeEnum | number | null | undefined): boolean {
  const t = Number(type);
  return t === VariableTypeEnum.Number || t === VariableTypeEnum.Boolean || t === VariableTypeEnum.Enum ||
    t === VariableTypeEnum.Player;
}

/**
 * v0.61: whether a starting value is a formula (random(1, 6), players() * 100) and not one of the variable's own values: a
 * number, yes or no, one of its choices, players' ids. The engine tells them apart the same way (StartValues.IsFormula).
 */
export function startsByFormula(type: VariableTypeEnum | number | null | undefined, value: unknown,
                                options: { id: unknown, name?: string | null }[] | null | undefined = []): boolean {
  const text = String(value ?? '').trim(), kind = Number(type);
  if (!text || kind === VariableTypeEnum.Cards || /^-?\d+(\.\d+)?(\s*,\s*-?\d+)*$/.test(text)) return false;
  if (kind === VariableTypeEnum.Boolean && /^(true|false|yes|no)$/i.test(text)) return false;
  return !(kind === VariableTypeEnum.Enum && (options ?? []).some(o => String(o.name ?? '').trim().toLowerCase() === text.toLowerCase()));
}

/** A variable value the server lets this user see (ownerId 0 = the game). */
export interface VariableValue {
  variableId: number;
  name: string;
  scope: VariableScopeEnum;
  ownerId: number;
  display: string;
}

/** The variable every new game starts with. */
export function defaultScoreVariable(): VariableDefinition {
  return {
    id: 1, name: 'Score', type: VariableTypeEnum.Number, scope: VariableScopeEnum.Player, initialValue: '0',
    options: [], visibility: {audiences: [AudienceEnum.All], playerIds: [], teamIds: []},
  };
}

export const variableTypeOptions = [
  {value: VariableTypeEnum.Number, display: 'Number', description: 'A whole number: scores, rounds, counters, bids'},
  {value: VariableTypeEnum.Boolean, display: 'Yes / No', description: 'A flag, e.g. trumps broken'},
  {value: VariableTypeEnum.Enum, display: 'Choice', description: 'One of an ordered list of names, e.g. game phases'},
  {value: VariableTypeEnum.Player, display: 'Player', description: 'One player, e.g. whose turn it is or the dealer'},
  {value: VariableTypeEnum.PlayerList, display: 'Player list', description: 'An ordered list of players, e.g. turn order'},
  {value: VariableTypeEnum.Cards, display: 'Cards', description: 'A list of cards, such as the cards a player picked for an action'},
  {value: VariableTypeEnum.Cell, display: 'Cell', description: 'One cell of the board, such as the pile a player picked'},
];

export const variableScopeOptions = [
  {value: VariableScopeEnum.Game, display: 'Game', description: 'One value for the whole game'},
  {value: VariableScopeEnum.Player, display: 'Each player', description: 'One value per player'},
  {value: VariableScopeEnum.Team, display: 'Each team', description: 'One value per team (Teams feature)'},
  {
    value: VariableScopeEnum.Card, display: 'Each card',
    description: 'One fixed value per card, e.g. Blackjack points or Hearts penalties',
  },
];

export const audienceOptions = [
  {value: AudienceEnum.All, display: 'Everyone', description: 'All players and spectators'},
  {value: AudienceEnum.Owner, display: 'Its owner', description: 'The player, or the team members, it belongs to'},
  {value: AudienceEnum.OwnersTeam, display: 'Owner’s team', description: 'Everyone on the owner’s team'},
  {value: AudienceEnum.SpecificPlayers, display: 'Specific players', description: 'The players picked below'},
  {value: AudienceEnum.SpecificTeams, display: 'Specific teams', description: 'The teams picked below'},
];

/**
 * v0.41: the widget a player gets to choose a variable's value, built in the builder as the server builds it
 * (Engine/Variables/Asking.cs): the Test page shows the options with it.
 */
export function askFieldOf(def: VariableDefinition, value: string, players: { id: number, role: string }[],
                           withRandomSeat = false): import('../../../play-game/namespace/classes/game').AskField {
  const choices: { value: string, label: string }[] = [];
  let kind: 'choice' | 'number' | 'yesno' = 'choice';
  switch (Number(def.type)) {
    case VariableTypeEnum.Boolean:
      kind = 'yesno';
      choices.push({value: 'true', label: 'Yes'}, {value: 'false', label: 'No'});
      break;
    case VariableTypeEnum.Enum:
      choices.push(...(def.options ?? []).map(o => ({value: String(o.id), label: o.name})));
      break;
    case VariableTypeEnum.Player:
      choices.push(...players.map(p => ({value: String(p.id), label: p.role})));
      if (withRandomSeat) choices.push({value: 'random', label: 'Random'});
      break;
    default:
      if (def.choices?.length) choices.push(...[...new Set(def.choices)].map(n => ({value: String(n), label: String(n)})));
      else kind = 'number';
  }
  return {
    variableId: def.id, name: def.name, kind, choices, value,
    min: kind === 'number' ? def.min ?? null : null, max: kind === 'number' ? def.max ?? null : null,
  };
}

/** A game variable asked when the game starts (an option). */
export function isOptionVariable(def: VariableDefinition): boolean {
  return !!def.askAtStart && Number(def.scope) === VariableScopeEnum.Game && isAskableType(def.type);
}
