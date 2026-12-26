/**
 * v0.52 (one ordered list): a rule's DO ("actions") is one list run top to bottom, holding three kinds of item:
 * - a step: an action, `{"id": 6, "parameters": [...]}`;
 * - an inner rule: `{"rule": {...}}`, checked when the list reaches it;
 * - a "for each row" block: `{"each": "Seats", "where": "...", "actions": [...]}`, its own list run once per row.
 *   v0.56: `"atOnce": true` on it plays its rows together; with no "each" it is a plain "at the same time" part.
 * The engine reads the same (Models/Global/Classes/RuleItems.cs, RuleFormat.cs); everything in the builder that walks
 * a rule goes through here, so every reader agrees on the list.
 */
import {AbstractControl, FormArray, FormControl, FormGroup, Validators} from '@angular/forms';
import {rowNameMark, rowNameProblem} from '../../../shared/functions/row-table';

export type RuleItemKind = 'step' | 'rule' | 'block';

export function itemKind(item: any): RuleItemKind {
  if (item && typeof item === 'object' && item.rule && typeof item.rule === 'object') return 'rule';
  if (item && typeof item === 'object' && Array.isArray(item.actions)) return 'block';
  return 'step';
}

const hasEach = (part: any) => typeof part?.each === 'string' && part.each.trim() !== '';

/**
 * An older rule read into the one list, as the engine does (RuleFormat): its separate "rules" (inner rules, which
 * ran after its steps) go to the end of its list as {"rule": ...}; a step or inner rule with "each" becomes a block
 * holding it. Changes the rule in place and gives it back; a rule already in the new shape is left as it is.
 */
export function upgradeRule(rule: any): any {
  if (!rule || typeof rule !== 'object') return rule;
  const items = Array.isArray(rule.actions) ? rule.actions : [];
  const inner = Array.isArray(rule.rules) ? rule.rules : [];
  delete rule.rules;
  rule.actions = upgradeItems([...items, ...inner.map((r: any) => ({rule: r}))]);
  return rule;
}

export function upgradeItems(items: any[]): any[] {
  return items.map(item => {
    switch (itemKind(item)) {
      case 'rule': {
        upgradeRule(item.rule);
        if (!hasEach(item.rule)) return item;
        const each = item.rule.each;
        delete item.rule.each;
        return {each, actions: [item]};
      }
      case 'block':
        item.actions = upgradeItems(item.actions);
        return item;
      default: {
        if (!hasEach(item)) return item;
        const {each, ...step} = item;
        return {each, actions: [step]};
      }
    }
  });
}

/** The inner rules of a list, in order, inside its blocks too (not those inside inner rules). */
export function innerRulesOf(items: any[] | null | undefined): any[] {
  const found: any[] = [];
  for (const item of items ?? []) {
    const kind = itemKind(item);
    if (kind === 'rule') found.push(item.rule);
    else if (kind === 'block') found.push(...innerRulesOf(item.actions));
  }
  return found;
}

/** The steps of a list, in order, inside its blocks too (not those inside inner rules). */
export function stepsOf(items: any[] | null | undefined): any[] {
  const found: any[] = [];
  for (const item of items ?? []) {
    const kind = itemKind(item);
    if (kind === 'step') found.push(item);
    else if (kind === 'block') found.push(...stepsOf(item.actions));
  }
  return found;
}

/** Every rule and each of its inner rules (at any depth), a rule before its inner rules. Old shapes too. */
export function everyRule(rules: any[] | null | undefined): any[] {
  const found: any[] = [];
  const visit = (rule: any) => {
    if (!rule || typeof rule !== 'object') return;
    found.push(rule);
    innerRulesOf(rule.actions).forEach(visit);
    (Array.isArray(rule.rules) ? rule.rules : []).forEach(visit); // a file not read into the list yet
  };
  (rules ?? []).forEach(visit);
  return found;
}

/** A rule's own steps and those of its inner rules, at any depth. */
export function everyStep(rule: any): any[] {
  return everyRule([rule]).flatMap(r => stepsOf(r?.actions));
}

/** The "for each row" blocks of a rule's lists, its inner rules' too. */
export function everyBlock(rules: any[] | null | undefined): any[] {
  const found: any[] = [];
  const visit = (items: any[]) => {
    for (const item of items ?? []) {
      if (itemKind(item) !== 'block') continue;
      found.push(item);
      visit(item.actions);
    }
  };
  everyRule(rules).forEach(r => visit(r?.actions));
  return found;
}

/** A copy of a rule (its inner rules too) without their ids, for Duplicate: a rule's id names one rule only. */
export function withoutRuleIds(rule: any): any {
  const copy = JSON.parse(JSON.stringify(rule ?? {}));
  const strip = (r: any) => {
    if (!r || typeof r !== 'object') return;
    delete r.id;
    innerRulesOf(r.actions).forEach(strip);
    (Array.isArray(r.rules) ? r.rules : []).forEach(strip);
  };
  strip(copy);
  return copy;
}

/**
 * "Rule 15.9" for a place in the game file, as the engine numbers rules (RuleItems.Numbered): the rule's number, then
 * for each inner rule on the way its number among its rule's inner rules (counted through blocks). The pointer is a
 * place in or under a rule ("/rules/14/actions/3/rule/triggers/0"). Null when it is not under a rule.
 */
export function ruleNumberAt(game: any, pointer: string | null | undefined): string | null {
  const top = pointer?.match(/^\/rules\/(\d+)/);
  if (!top) return null;
  let rule = game?.rules?.[Number(top[1])];
  const numbers = [Number(top[1]) + 1];
  let node: any = rule;
  const parts = pointer!.slice(top[0].length).split('/').filter(p => p !== '');
  for (let i = 0; i < parts.length && node != null; i++) {
    node = node?.[/^\d+$/.test(parts[i]) ? Number(parts[i]) : parts[i]];
    if (parts[i] === 'rule' && node && typeof node === 'object') {
      const index = innerRulesOf(rule?.actions).indexOf(node);
      if (index < 0) break;
      numbers.push(index + 1);
      rule = node;
    }
  }
  return numbers.join('.');
}

/**
 * v0.53: an inner rule's "Otherwise" off, with an empty condition (a trigger placeholder) when it has none, so it isn't
 * left with no condition (which would never run).
 */
export function turnOtherwiseOff(rule: AbstractControl | null | undefined): void {
  const group = rule as FormGroup | null;
  if (!group?.get('otherwise')) return;
  group.removeControl('otherwise');
  const triggers = group.get('triggers') as FormArray | null;
  if (triggers && triggers.length === 0)
    triggers.push(new FormGroup({id: new FormControl(null, Validators.required), parameters: new FormArray([])}));
  group.markAsDirty();
}

/**
 * v0.53: an inner rule marked Otherwise needs an inner rule right above it in its list; where it has none the mark does
 * nothing and only gives a Checks error, so it is turned off (the user turns it on again once it sits right). Called
 * after every change to a list (drag, add, remove).
 */
export function settleOtherwise(items: FormArray): void {
  items.controls.forEach((control, j) => {
    if (itemKind(control.value) !== 'rule' || !control.get('rule.otherwise')?.value) return;
    if (j > 0 && itemKind(items.at(j - 1).value) === 'rule') return;
    turnOtherwiseOff(control.get('rule'));
  });
}

const escapeRegex = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** The name a part's row has in formulas: its "as", or row. */
export function rowNameOfPart(part: AbstractControl | null | undefined): string {
  return rowNameMark(part?.get('as')?.value) ?? 'row';
}

/**
 * v0.53: a block's or rule's "as" name changed: every use of the old name inside it (lane.Player) becomes the new one,
 * as renaming a variable does; an empty name is "row". Whole words only (player. at a word start, not myplayer.), and
 * not inside a nested block or rule that names its own row the same (there the name means that row). A new name that
 * is not a possible name is left alone (the box shows what is wrong).
 */
export function renameRowUses(root: AbstractControl, from: unknown, to: unknown): void {
  if (rowNameProblem(to)) return;
  const oldName = rowNameMark(from) ?? 'row';
  const newName = rowNameMark(to) ?? 'row';
  if (oldName.toLowerCase() === newName.toLowerCase() && oldName === newName) return;
  const pattern = new RegExp(`(?<![\\p{L}\\p{N}_.])${escapeRegex(oldName)}(?=\\.)`, 'giu');
  const visit = (control: AbstractControl, key: string, top: boolean) => {
    if (control instanceof FormControl) {
      if (typeof control.value !== 'string' || ['description', 'as', 'each'].includes(key)) return;
      const next = control.value.replace(pattern, newName);
      if (next !== control.value) {
        control.setValue(next);
        control.markAsDirty();
      }
    } else if (control instanceof FormGroup) {
      // a nested part that has its own row of the same name: what is inside means that row
      if (!top && control.get('actions') && control.get('each')?.value && rowNameOfPart(control).toLowerCase() === oldName.toLowerCase()) return;
      Object.entries(control.controls).forEach(([k, c]) => visit(c, k, false));
    } else if (control instanceof FormArray) {
      control.controls.forEach(c => visit(c, key, false));
    }
  };
  visit(root, '', true);
}

/** v0.53: the head of a "for each row" block as a line ("For each row of Lanes as lane where lane.Hp > 0"). */
export function blockHead(each: unknown, as: unknown, where: unknown, atOnce: unknown = false): string {
  if (atOnce === true && !each) return 'At the same time';
  const name = rowNameMark(as);
  const table = typeof each === 'string' && each.trim() ? each.trim() : 'a table';
  const condition = typeof where === 'string' ? where.trim() : '';
  return `For each row of ${table}${name ? ' as ' + name : ''}${condition ? ' where ' + condition : ''}${atOnce === true ? ', at the same time' : ''}`;
}
