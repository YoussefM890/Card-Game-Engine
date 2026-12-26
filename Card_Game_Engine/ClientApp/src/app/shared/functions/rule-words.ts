import {TriggerEnum} from "../../_reusable-components/trigger/namespace/enums/trigger.enum";
import {TriggerParameterEnum} from "../../_reusable-components/parameter/namespace/enums/parameter.enums";

/**
 * v0.51: the words a rule's formulas may read because of what started it (Card Moved: moved; a Variable trigger on
 * a player's, a side's or a card's variable, On change or Whenever it changes: changed). Written as the engine reads
 * them: "moved", "changed:player", "changed:team", "changed:card". The same rule as the engine's RuleWords.Of.
 */
export function ruleWordsOf(triggers: { id?: any, parameters?: { id?: any, value?: any }[] }[] | null | undefined,
                            variables: { id?: any, scope?: any }[] | null | undefined): string[] {
  const words = new Set<string>();
  for (const trigger of triggers ?? []) {
    const id = Number(trigger?.id);
    if (id < 0) words.add('acts'); // v0.54: a button or player action: someone acts, so "me" means them
    if (id === TriggerEnum.CardMoved) words.add('moved');
    if (id === TriggerEnum.SeatChanges) words.add('acts'); // v0.58: "me" is the player of that seat
    if (id === TriggerEnum.TimerEnds || id === TriggerEnum.TimeLeft) words.add('acts'); // v0.60: "me" is the player the timer ran for
    if (id !== TriggerEnum.Variable) continue;
    const valueOf = (p: number) => String((trigger.parameters ?? []).find(x => Number(x?.id) === p)?.value ?? '').trim();
    if (valueOf(TriggerParameterEnum.TriggerBehavior) === '1') continue; // Continuous: nothing "changed"
    const variable = (variables ?? []).find(v => String(v?.id) === valueOf(TriggerParameterEnum.Variable));
    const scope = Number(variable?.scope);
    if (scope === 1) words.add('changed:player');
    else if (scope === 2) words.add('changed:team');
    else if (scope === 3) words.add('changed:card');
  }
  return [...words];
}

/** The value for a rule box's data-rule-words: its own words, space-separated (empty: none, but still a rule). */
export function ruleWordsMark(words: string[]): string {
  return words.join(' ');
}

/**
 * The words a formula field may read: those of every rule box around it (an inner rule reads its rule's too). Null
 * outside any rule (a button's condition, a permission): the engine offers none of them there. What starts a rule
 * (data-rule-starts) is worked out before it runs, so there only the words of the rules around it are known.
 */
export function ruleWordsAt(element: Element | null | undefined): string[] | null {
  let box = element?.closest('[data-rule-words]');
  if (!box) return null;
  const starts = element!.closest('[data-rule-starts]');
  if (starts && box.contains(starts)) box = box.parentElement?.closest('[data-rule-words]') ?? null;
  const words = new Set<string>();
  while (box) {
    for (const word of (box.getAttribute('data-rule-words') ?? '').split(' ').filter(w => w)) words.add(word);
    box = box.parentElement?.closest('[data-rule-words]') ?? null;
  }
  return [...words];
}
