import {ActionParameterEnum} from '../../parameter/namespace/enums/parameter.enums';
import {VariableScopeEnum, VariableTypeEnum} from '../../../create-game/namespace/classes/variable';

/** What a vote is on, as the step's setting holds it. */
export type VoteOn = 'yesno' | 'choices' | 'player';

/** The settings of Call a Vote that are asked by its own questions, in their order. */
const ASKED = [ActionParameterEnum.VoteOn, ActionParameterEnum.LeaveOut, ActionParameterEnum.Passes, ActionParameterEnum.Tie, ActionParameterEnum.ShowVotes];
/** Settings only a yes or no has. */
export const ONLY_YES_NO = [ActionParameterEnum.Tie, ActionParameterEnum.CallerSaysYes, ActionParameterEnum.NoAnswer];

/** Whether a setting is asked by the vote's own questions: it is no option of its own. */
export function askedByVote(parameterId: unknown): boolean {
  return parameterId != null && ASKED.includes(Number(parameterId));
}

/** What a vote's result can lie in, for each kind: what "+ New variable…" starts with. */
export const VOTE_RESULTS: Record<VoteOn, any> = {
  yesno: {
    name: 'Vote_Result', type: VariableTypeEnum.Enum, scope: VariableScopeEnum.Game,
    options: [{id: 1, name: 'Open'}, {id: 2, name: 'Passed'}, {id: 3, name: 'Declined'}, {id: 4, name: 'Tie'}],
  },
  choices: {
    name: 'Voted_For', type: VariableTypeEnum.Enum, scope: VariableScopeEnum.Game, initialValue: '3',
    options: [{id: 1, name: 'Choice 1'}, {id: 2, name: 'Choice 2'}, {id: 3, name: 'Tie'}],
  },
  player: {name: 'Voted_Player', type: VariableTypeEnum.Player, scope: VariableScopeEnum.Game},
};

const sameWord = (a: unknown, b: unknown) => String(a ?? '').trim().toLowerCase() === String(b ?? '').trim().toLowerCase();

export function choiceOf(variable: any, name: string): any {
  return variable?.options?.find((o: any) => sameWord(o?.name, name));
}

/** The choices everybody can vote on: all but Tie, which says that none of them won. */
export function toVoteOn(variable: any): any[] {
  return (variable?.options ?? []).filter((o: any) => !sameWord(o?.name, 'Tie'));
}

/** What a vote with this variable is on when the step doesn't say (as the engine reads it: Engine/Running/Vote.cs, OnOf). */
export function onOf(variable: any): VoteOn {
  const type = Number(variable?.type);
  return type === VariableTypeEnum.Player ? 'player'
    : type === VariableTypeEnum.Enum && !choiceOf(variable, 'Passed') && !choiceOf(variable, 'Declined') ? 'choices' : 'yesno';
}

/** Whether a variable can hold the result of such a vote (for own choices the choice Tie is added where it is missing). */
export function canHold(variable: any, on: VoteOn): boolean {
  const type = Number(variable?.type);
  if (!variable || Number(variable.scope) !== VariableScopeEnum.Game) return false;
  if (on === 'player') return type === VariableTypeEnum.Player;
  if (on === 'choices') return type === VariableTypeEnum.Enum && toVoteOn(variable).length > 1;
  return type === VariableTypeEnum.Boolean || type === VariableTypeEnum.Enum && !!choiceOf(variable, 'Passed') && !!choiceOf(variable, 'Declined');
}

export function settingOf(parameters: any[], id: number): string | null {
  return String(parameters.find(p => Number(p.id) === id)?.value ?? '').trim() || null;
}

/** The variable of a vote's result, among the game's (null: none picked yet). */
export function resultOf(parameters: any[], variables: any[] | null | undefined): any {
  const picked = settingOf(parameters, ActionParameterEnum.Variable);
  return picked == null ? null : (variables ?? []).find(v => String(v.id) === picked) ?? null;
}

/** What a step's vote is on: what it says, else what its variable can hold. */
export function voteOnOf(parameters: any[], variables: any[] | null | undefined): VoteOn {
  const said = settingOf(parameters, ActionParameterEnum.VoteOn)?.toLowerCase();
  return said === 'yesno' || said === 'choices' || said === 'player' ? said : onOf(resultOf(parameters, variables));
}
