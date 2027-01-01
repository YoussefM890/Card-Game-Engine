import {ActionEnum} from '../../../_reusable-components/action/namespace/enums/action.enum';
import {ActionParameterEnum} from '../../../_reusable-components/parameter/namespace/enums/parameter.enums';
import {ruleNumberAt} from '../../../_reusable-components/rule/namespace/rule-items';

/** A step, or a value on the cards, that says itself how it looks or sounds: the game's own way is not its. */
export interface OwnPlace {
  pointer: string;
  where: string;
}

/** The line of Animations & sounds a step's cards belong to, by the step's action (a step that deals: card.move too). */
export const LINE_OF_STEP: Partial<Record<number, string>> = {
  [ActionEnum.MoveCard]: 'card.move', [ActionEnum.SwapCards]: 'card.swap', [ActionEnum.ShuffleDeck]: 'card.shuffle',
  [ActionEnum.ChangeVisibility]: 'card.turn', [ActionEnum.SortCards]: 'card.sort',
};
const {CardAnimation, Leaves, Travels, Lands, Sound} = ActionParameterEnum;
const LOOKS: unknown[] = [CardAnimation, Leaves, Travels, Lands];

const saysHow = (step: any): boolean => step.parameters.some((setting: any) =>
  LOOKS.includes(Number(setting?.id)) ? !['', '0'].includes(String(setting.value ?? '').trim())
    : Number(setting?.id) === Sound && String(setting.value ?? '').trim() !== '');

/**
 * v0.61: for each line of Animations & sounds the places of the game that have their own (they win over the line). A card
 * that shows a value has one when it says itself how a change of it is seen (the server: CardShow.HasOwnChange).
 */
export function ownPlaces(game: any): Record<string, OwnPlace[]> {
  const found: Record<string, OwnPlace[]> = {};
  const add = (line: string, pointer: string, where: string) => (found[line] ??= []).push({pointer, where});
  const visit = (part: any, pointer: string, where: () => string) => {
    if (!part || typeof part !== 'object') return;
    if (Array.isArray(part)) return part.forEach((one, i) => visit(one, `${pointer}/${i}`, where));
    const line = Array.isArray(part.parameters) && /\/actions\/\d+$/.test(pointer) ? LINE_OF_STEP[Number(part.id)] : undefined;
    if (line && saysHow(part)) add(line, pointer, where());
    for (const key of ['actions', 'rule', 'rules']) if (part[key]) visit(part[key], `${pointer}/${key}`, where);
  };
  const named = (words: string, text: unknown) => text ? `${words}: ${short(String(text))}` : words;
  (game?.rules ?? []).forEach((rule: any, i: number) => {
    const at = `/rules/${i}`;
    visit(rule, at, () => named(`Rule ${ruleNumberAt(game, at) ?? i + 1}`, rule?.description));
  });
  (game?.functions ?? []).forEach((one: any, i: number) => visit(one, `/functions/${i}`, () => named('Function', one?.name)));
  (game?.manualTriggers ?? []).forEach((one: any, i: number) => visit(one, `/manualTriggers/${i}`, () => named('Button', one?.name)));
  (game?.cardShows ?? []).forEach((show: any, i: number) => {
    if ([show?.travel, show?.down, show?.up, show?.duration].some(said => said != null)) add('card.value', `/cardShows/${i}`, named('On the card', show.name || show.value));
  });
  return found;
}

/** Some makers write whole paragraphs about a rule: its beginning is enough to know it by. */
const short = (text: string) => text.length <= 60 ? text : text.slice(0, 60).replace(/\s+\S*$/, '') + '…';
