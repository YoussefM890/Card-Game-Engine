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
}

export interface VariableDefinition {
  id: number;
  name: string;
  type: VariableTypeEnum;
  scope: VariableScopeEnum;
  /** Text: number, true/false, choice id, player id, player ids comma-separated, or a cell number (Cell). */
  initialValue?: string | null;
  options: VariableOption[];
  visibility: Visibility;
  /** Card variables only: the first matching exception gives a card its value, else initialValue. */
  exceptions?: CardValueException[];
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
