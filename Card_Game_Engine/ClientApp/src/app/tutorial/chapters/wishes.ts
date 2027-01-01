import {Finding, Light, State} from '../chapter';
import {RULE_SAYS} from '../sam-says';
import {list} from './high-card';
import {cellBox, comesBack, pickIn} from './rule-check';

/**
 * v0.63: what a rule should be made of, piece by piece, and what Sam says about each piece that is missing or wrong. A task asks for
 * some of the pieces (`Asks`): the player builds one rule in several tasks, also over two chapters. It counts what the rule does:
 * the order of steps that don't depend on each other, the names and what was made before are the player's own.
 */

/** `say`: Sam checked it. `hint`: what to do next. `more`: exactly what to write, when he is asked again. */
export interface Words {
  say: string;
  hint: string;
  more?: string;
}

/** A setting of a step or a trigger. */
export interface SettingWish {
  /** The numbers the setting can have in the game file, and what the list of options calls the one that was handed out. */
  ids: readonly number[];
  option: string;
  missing: Words;
  /** What is wrong with what stands in it (null: it is right). It gets '' when nothing does. */
  wrong(value: string, game: any): Words | null;
  /** Picked from a list: the entry to press (of a list where several can be picked it depends on what is). */
  pick?: string | ((value: string) => string);
  /** It is this cell, or these: they can be picked on the grid. */
  cell?: number | readonly number[];
  /** Right as it is when it isn't there. */
  optional?: boolean;
  /** The builder puts it there with its step: gone only when the player took it out. */
  comes?: boolean;
}

export interface TriggerWish {
  id: number;
  /** What the list of triggers calls it. */
  option: string;
  missing: Words;
  open: Words;
  /** Another trigger stands there. */
  other: Words;
  settings: readonly SettingWish[];
}

export interface StepWish {
  key: string;
  id: number;
  option: string;
  missing: Words;
  settings: readonly SettingWish[];
  /** It is much like this one (its key): a copy of that is the quickest way. */
  copies?: string;
  /** Another step, by its number, that one could take for it. */
  instead?: Readonly<Record<number, Words>>;
  /** What the settings don't cover (`place`: where the step is, as rules.part has it). */
  more?(step: any, place: string): Omit<Finding, 'line'>[];
}

/** An inner rule: if this, do that. */
export interface InnerWish {
  key: string;
  copies?: string;
  missing: Words;
  when: TriggerWish;
  does: readonly StepWish[];
}

export interface RuleWish {
  /** The rules that are there already, and stay as they are. */
  others(game: any): any[];
  when: TriggerWish;
  does: readonly (StepWish | InnerWish)[];
  /** One comes before the other: the keys, what Sam says when it doesn't, and which of the two he then speaks of. */
  order?: readonly { first: string, then: string, words: Words, pull: 'first' | 'then' }[];
}

/** The pieces a task asks for, and the line of the task each belongs to: "when", "pause", "mine", "mine.point". */
export type Asks = Readonly<Record<string, number>>;

const isEmpty = (value: unknown) => value === null || value === undefined || String(value).trim() === '';
const isInner = (wish: StepWish | InnerWish): wish is InnerWish => 'when' in wish;

/** What isn't right yet with the pieces asked for, the next thing to mend first. */
export function checkRule(now: State, wish: RuleWish, asks: Asks): Finding[] {
  const game = now.draft, rules = list(game.rules), others = wish.others(game), says = RULE_SAYS;
  const own = rules.map((rule, at) => ({rule, at})).filter(({rule}) => !others.includes(rule));
  const lines = [...new Set(Object.values(asks))];
  if (!own.length) return lines.map((line, i) => ({key: 'none' + (i || ''), line, ...says.none, light: i ? [] : [{at: 'rules.add'}]}));

  const mine = own.map(it => ({...it, found: checkOne(it.rule, it.at, wish, asks, game), starts: list(it.rule.triggers).some(t => t.id === wish.when.id)}))
    .sort((a, b) => +b.starts - +a.starts || a.found.length - b.found.length || b.at - a.at)[0];
  const found = [...mine.found];
  for (const {rule, at} of own) {
    if (at === mine.at) continue;
    const empty = !list(rule.triggers).length && !list(rule.actions).length;
    found.push({key: 'second:' + at, line: lines[0], ...(empty ? says.emptyRule : says.oneRule), light: [{at: 'rules.delete:' + at}]});
  }
  return found;
}

/** The first rule that has these pieces as they should be, whatever else is in it (the player may be building on). */
export const ruleWith = (game: any, wish: RuleWish, asks: Asks): any => {
  const others = wish.others(game); // (they are looked for among all the rules: once is enough)
  return list(game.rules).find((rule, at) => !others.includes(rule) && checkOne(rule, at, wish, asks, game).every(found => found.key.startsWith('extra:')));
};

function checkOne(rule: any, at: number, wish: RuleWish, asks: Asks, game: any): Finding[] {
  const here = '/' + at, found: Finding[] = [];
  if ('when' in asks) found.push(...checkWhen(rule, here, wish.when, asks['when'], game, 'rules.add-when:' + here));
  found.push(...checkDoes(rule, here, wish.does, '', asks, game, wish.order));
  return found;
}

function checkWhen(rule: any, here: string, wish: TriggerWish, line: number, game: any, add: string, key = 'when'): Finding[] {
  const triggers = list(rule.triggers), found: Finding[] = [];
  if (!triggers.length) return [{key: 'no-' + key, line, ...wish.missing, light: [{at: add}]}];
  const right = triggers.findIndex(t => t.id === wish.id), i = right < 0 ? 0 : right, place = `${here}/triggers/${i}`;
  if (right < 0) {
    const open = isEmpty(triggers[0].id);
    return [{key: key + (open ? '-open' : '-wrong'), line, ...(open ? wish.open : {...wish.other, hint: wish.open.hint}), light: pickIn('rules.trigger:' + place, wish.option)}];
  }
  found.push(...checkSettings(triggers[i], place, wish.settings, game, key).map(it => ({...it, line})));
  triggers.forEach((_, other) => {
    if (other !== i) found.push({key: `second-${key}:${other}`, line, ...RULE_SAYS.extraWhen, light: [{at: `rules.remove-step:${here}/triggers/${other}`}]});
  });
  return found;
}

function checkSettings(step: any, place: string, wishes: readonly SettingWish[], game: any, key: string): Omit<Finding, 'line'>[] {
  const options = list(step.parameters), found: Omit<Finding, 'line'>[] = [];
  const open = options.findIndex(p => isEmpty(p.id));
  for (const wish of wishes) {
    const at = options.findIndex(p => wish.ids.includes(p.id)), id = `${key}-${wish.ids[0]}`;
    if (at < 0) {
      if (wish.optional) continue;
      found.push(open >= 0 ? {key: id + '-open', ...wish.missing, hint: RULE_SAYS.pickOption.replace('{option}', wish.option), light: pickIn(`rules.setting:${place}|${open + 1}`, wish.option)}
        : {key: id + '-none', ...wish.missing, ...wish.comes ? comesBack(place, wish.missing.hint) : {light: [{at: 'rules.option:' + place}]}});
      continue;
    }
    const value = String(options[at].value ?? '').trim(), wrong = wish.wrong(value, game), ref = `rules.value:${place}|${at + 1}`;
    // (another mistake is another finding: he sees that something changed)
    if (wrong) found.push({key: `${id}-${value ? 'wrong:' + wrong.say.slice(0, 24) : 'empty'}`, ...wrong, 
      light: wish.pick ? pickIn(ref, typeof wish.pick === 'string' ? wish.pick : wish.pick(value)) : wish.cell === undefined ? [{at: ref}] : cellBox(wish.cell, ref)});
  }
  if (!found.length && open >= 0) found.push({key: key + '-option', ...RULE_SAYS.optionOpen, light: [{at: `rules.setting:${place}|${open + 1}`}]});
  return found;
}

type Item = { step: any, at: number };

function checkDoes(rule: any, here: string, wishes: readonly (StepWish | InnerWish)[], under: string, asks: Asks, game: any, order: RuleWish['order'] = []): Finding[] {
  const items: Item[] = list(rule.actions).map((step, at) => ({step, at})), found: Finding[] = [];
  const asked = wishes.filter(wish => under + wish.key in asks), placed = new Map<string, Item>();
  const free = () => items.filter(item => ![...placed.values()].includes(item));
  const ofKind = (wish: StepWish | InnerWish, {step}: Item) => isInner(wish) ? !!step.rule : !step.rule && step.id === wish.id;
  /** (of a piece nobody asked for yet, all of it) */
  const whole = (wish: StepWish | InnerWish): Asks => ({...asks, ...isInner(wish) ? Object.fromEntries(wish.does.map(step => [`${under}${wish.key}.${step.key}`, 0])) : {}});
  const look = (wish: StepWish | InnerWish, {step, at}: Item, asks: Asks): Finding[] => {
    const place = `${here}/actions/${at}`, line = asks[under + wish.key] ?? 0;
    if (isInner(wish)) return [
      ...checkWhen(step.rule, place + '/rule', wish.when, line, game, `rules.add-condition:${place}/rule`, wish.key),
      ...checkDoes(step.rule, place + '/rule', wish.does, `${under}${wish.key}.`, asks, game),
    ];
    return [...checkSettings(step, place, wish.settings, game, under + wish.key), ...wish.more?.(step, place) ?? []].map(it => ({...it, line}));
  };
  // What is right already takes its place first, asked for or not; then what comes nearest
  for (const wish of [...asked, ...wishes.filter(it => !asked.includes(it))]) {
    const right = free().find(item => ofKind(wish, item) && !look(wish, item, asked.includes(wish) ? asks : whole(wish)).length);
    if (right) placed.set(wish.key, right);
  }
  for (const wish of asked) {
    if (placed.has(wish.key)) continue;
    const near = free().filter(item => ofKind(wish, item)).map(item => ({item, found: look(wish, item, asks)})).sort((a, b) => a.found.length - b.found.length)[0];
    if (near) placed.set(wish.key, near.item);
  }

  for (const wish of asked) {
    const line = asks[under + wish.key], item = placed.get(wish.key), like = placed.get(wish.copies ?? '');
    const copy: Light[] = like ? [{at: like.step.rule ? `rules.copy-inner:${here}/actions/${like.at}/rule` : `rules.copy-step:${here}/actions/${like.at}`}] : [];
    if (item) {
      found.push(...look(wish, item, asks));
      continue;
    }
    if (isInner(wish)) {
      found.push({key: 'no-' + wish.key, line, ...wish.missing, light: [...copy, {at: 'rules.add-if:' + here}]});
      continue;
    }
    const key = under + wish.key, open = free().find(({step}) => !step.rule && isEmpty(step.id)), other = free().find(({step}) => wish.instead?.[step.id]);
    const taken = open ?? other;
    if (taken) placed.set('?' + key, taken);
    if (open) found.push({key: key + '-open', line, ...RULE_SAYS.doOpen, hint: RULE_SAYS.pickStep.replace('{step}', wish.option), light: pickIn(`rules.step:${here}/actions/${open.at}`, wish.option)});
    else if (other) found.push({key: key + '-other', line, ...wish.instead![other.step.id], light: pickIn(`rules.step:${here}/actions/${other.at}`, wish.option)});
    else found.push({key: 'no-' + key, line, ...wish.missing, light: [...copy, {at: 'rules.add-do:' + here}]});
  }
  for (const {first, then, words, pull} of order) {
    const [a, b] = [placed.get(first), placed.get(then)], it = pull === 'first' ? a : b;
    if (a && b && it && a.at > b.at && under + then in asks) found.push({key: `order:${first}:${then}`, line: asks[under + then], ...words, light: [{at: `rules.part:${here}/actions/${it.at}${it.step.rule ? '/rule' : ''}`, look: true}]});
  }
  // What no piece of the rule needs (a piece of a later task may be there already)
  const later = wishes.filter(wish => !(under + wish.key in asks) && !placed.has(wish.key));
  for (const item of asked.length ? free() : []) {
    const at = later.findIndex(wish => ofKind(wish, item));
    if (at >= 0) { later.splice(at, 1); continue; }
    const place = `${here}/actions/${item.at}`;
    found.push({
      key: 'extra:' + under + item.at, line: asks[under + asked.at(-1)!.key], ...(item.step.rule ? RULE_SAYS.extraIf : isEmpty(item.step.id) ? RULE_SAYS.emptyDo : RULE_SAYS.extraDo),
      light: [{at: item.step.rule ? `rules.remove-inner:${place}/rule` : 'rules.remove-step:' + place}],
    });
  }
  return found;
}
