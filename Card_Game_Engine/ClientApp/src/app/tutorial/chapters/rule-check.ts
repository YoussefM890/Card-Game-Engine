import {Finding, Light, State} from '../chapter';
import {RULE_SAYS} from '../sam-says';
import {list} from './high-card';

/** v0.63: Sam looks over a rule the player made: "when this button is pressed, move one card from here to there". */

const GAME_START = 0, MOVE = 2, SHUFFLE = 3;
/** The options of Move Cards (one cell, or several of them), and how many cards. */
const FROM = [1, 7], TO = [2, 8], COUNT = 0;

/** What the rule should be, and the words for what can be wrong with it. */
export interface MoveWish {
  /** The button that starts it. */
  button(game: any): any;
  from: number;
  to: number;
  /** Rules that are there already and stay as they are. */
  others?: (game: any) => any[];
  /** Said when it starts with another button, and for a card that lands on this cell (`{cell}`: any other). */
  otherButton: string;
  lands: Readonly<Record<number | 'other', string>>;
}

/** A box with a list: with its list open (not the one of another box), what to pick there; else the box. */
export const pickIn = (ref: string, ...options: string[]): Light[] => [...options.map(option => ({at: 'list.option:' + option, there: true, of: ref})), {at: ref}];

/** The box of a cell, or of several: with its grid open, the cells on it, then Done; else the box. */
export const cellBox = (cells: number | readonly number[], ref: string | ((now: State) => string)): Light[] => [
  ...[cells].flat().map(cell => ({at: 'board.cell:' + cell, there: true, of: ref, hold: true})), {at: 'rules.board-done', there: true, of: ref}, {at: ref},
];

/** What comes with a step is gone: with + Option, or (before that was handed out) with a new step. */
export const comesBack = (place: string, hint: string): { hint: string, light: Light[] } => (
  {hint: RULE_SAYS.comesBack, light: [{at: 'rules.option:' + place, there: true, say: hint}, {at: 'rules.remove-step:' + place}]});

const isEmpty = (value: unknown) => value === null || value === undefined || value === '';
const settings = (step: any, ids: readonly number[]) => list(step?.parameters).filter(p => ids.includes(p.id));

/** A rule that does it, whatever it is called and however it is written. */
export const doesMove = (rule: any, wish: MoveWish, game: any) => mistakes(rule, 0, wish, game).length === 0;

/** Shuffles when the game starts: no harm, whenever the player makes it. */
export const isShuffle = (rule: any) => list(rule.triggers).length === 1 && rule.triggers[0].id === GAME_START
  && list(rule.actions).length > 0 && rule.actions.every((a: any) => a.id === SHUFFLE);

/** What isn't right yet in the rules, the next thing to mend first. */
export function checkMove(now: State, wish: MoveWish): Finding[] {
  const game = now.draft, says = RULE_SAYS, rules = list(game.rules), kept = wish.others?.(game) ?? [];
  const own = rules.map((rule, at) => ({rule, at})).filter(({rule}) => !kept.includes(rule) && !isShuffle(rule));
  if (!own.length) return [{key: 'none', line: 0, ...says.none, light: [{at: 'rules.add'}]}, {key: 'none-do', line: 1, ...says.none, light: []}];

  const button = wish.button(game)?.id;
  const mine = own.find(({rule}) => list(rule.triggers).some(t => t.id === button)) ?? own.at(-1)!;
  const found = mistakes(mine.rule, mine.at, wish, game);
  for (const {rule, at} of own) {
    if (at === mine.at) continue;
    const empty = !list(rule.triggers).length && !list(rule.actions).length;
    found.push({key: 'second:' + at, line: 0, ...(empty ? says.emptyRule : says.secondRule), light: [{at: 'rules.delete:' + at}]});
  }
  return found;
}

function mistakes(rule: any, at: number, wish: MoveWish, game: any): Finding[] {
  const says = RULE_SAYS, found: Finding[] = [], here = `/${at}`;
  const button = wish.button(game), name = button?.name ?? '';
  const words = (it: { say: string, hint: string }, more: Record<string, string | number> = {}) => {
    const fill = (text: string) => text.replace(/\{(button|cell|deck|to|typed)\}/g, (_, word) => String({button: name, deck: wish.from, to: wish.to, ...more}[word as 'button'] ?? ''));
    return {say: fill(it.say), hint: fill(it.hint)};
  };
  const add = (key: string, line: number, it: { say: string, hint: string }, light: readonly Light[], more?: Record<string, string | number>) => {
    found.push({key, line, ...words(it, more), light});
  };

  // When
  const triggers = list(rule.triggers);
  if (!triggers.length) add('no-when', 0, says.noWhen, [{at: 'rules.add-when:' + here}]);
  const right = triggers.findIndex(t => t.id === button?.id && !isEmpty(t.id));
  triggers.forEach((trigger, i) => {
    const place = `${here}/triggers/${i}`;
    if (right >= 0 && i !== right) return add('second-when:' + i, 0, says.secondWhen, [{at: 'rules.remove-step:' + place}]);
    if (right >= 0) return;
    if (isEmpty(trigger.id)) return add('when-open', 0, says.whenOpen, pickIn('rules.trigger:' + place, name));
    const other = trigger.id === GAME_START ? says.atStart : {say: wish.otherButton, hint: says.whenOpen.hint};
    add('when-wrong', 0, other, pickIn('rules.trigger:' + place, name));
  });

  // Do
  const steps = list(rule.actions);
  if (!steps.length) add('no-do', 1, says.noDo, [{at: 'rules.add-do:' + here}]);
  const move = steps.findIndex(s => s.id === MOVE);
  steps.forEach((step, i) => {
    const place = `${here}/actions/${i}`;
    if (move >= 0 && i !== move && step.id !== SHUFFLE) return add('second-do:' + i, 1, says.secondDo, [{at: 'rules.remove-step:' + place}]);
    if (i !== move && (move >= 0 || i > 0)) return;
    if (i === move) return moves(step, place);
    add(isEmpty(step.id) ? 'do-open' : 'do-wrong', 1, step.id === SHUFFLE ? says.shuffles : isEmpty(step.id) ? says.doOpen : says.otherStep, pickIn('rules.step:' + place, 'Move Cards'));
  });

  /** The options of Move Cards: from where, to where. */
  function moves(step: any, place: string) {
    const options = list(step.parameters);
    const cellOf = (ids: readonly number[]) => {
      const option = settings(step, ids)[0];
      return option ? {value: String(option.value ?? '').trim(), ref: `rules.value:${place}|${options.indexOf(option) + 1}`} : null;
    };
    const from = cellOf(FROM), to = cellOf(TO);
    const is = (it: { value: string } | null, cell: number) => !!it && /^\d+$/.test(it.value) && Number(it.value) === cell;
    const open = options.findIndex(p => isEmpty(p.id));
    /** An option that has no name yet is the place for the one that is missing. */
    const missing = (option: string, it: { hint: string }) => open >= 0 ? {hint: it.hint, light: pickIn(`rules.setting:${place}|${open + 1}`, option)} : comesBack(place, it.hint);

    if (from && to && is(from, wish.to) && is(to, wish.from)) return add('backwards', 1, says.backwards, [{at: [from.ref, to.ref]}]);
    if (!from) {
      const words = open >= 0 ? says.fromOpen : says.noFrom, {hint, light} = missing('From Position', words);
      add('no-from' + open, 1, {...words, hint}, light);
    }
    else if (!from.value) add('from-empty', 1, says.fromEmpty, cellBox(wish.from, from.ref));
    else if (!/^\d+$/.test(from.value)) add('from-odd', 1, says.odd, cellBox(wish.from, from.ref), {typed: from.value, cell: wish.from});
    else if (!is(from, wish.from)) add('from-wrong', 1, says.fromWrong, cellBox(wish.from, from.ref), {cell: Number(from.value)});
    if (!to) {
      const words = open >= 0 && from ? says.toOpen : says.noTo, {hint, light} = missing('To Position', words);
      add('no-to' + open, 1, {...words, hint}, light);
    }
    else if (!to.value) add('to-empty', 1, says.toEmpty, cellBox(wish.to, to.ref));
    else if (!/^\d+$/.test(to.value)) add('to-odd', 1, says.odd, cellBox(wish.to, to.ref), {typed: to.value, cell: wish.to});
    else if (!is(to, wish.to)) add('to-wrong', 1, {say: wish.lands[Number(to.value)] ?? wish.lands.other, hint: says.toEmpty.hint}, cellBox(wish.to, to.ref), {cell: Number(to.value)});
    // One card is what it does when nothing is said
    const count = settings(step, [COUNT])[0];
    if (count && !['', '1'].includes(String(count.value ?? '').trim()))
      add('count', 1, says.count, [{at: `rules.value:${place}|${options.indexOf(count) + 1}`}]);
    else if (from && to && open >= 0) add('option-open', 1, says.optionOpen, [{at: `rules.setting:${place}|${open + 1}`}]);
  }
  return found;
}
