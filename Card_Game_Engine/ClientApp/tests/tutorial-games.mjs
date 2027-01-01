// The ready games of the tutorial (src/assets/tutorial), and each as one of its variants is played. The server lays a variant over its
// game (VariantMerge.cs); here is as much of that as the variants of the tutorial need.
import {readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const folder = join(dirname(fileURLToPath(import.meta.url)), '../src/assets/tutorial');
export const ready = chapter => JSON.parse(readFileSync(join(folder, (chapter ? 'chapter-' + chapter : 'start') + '.json'), 'utf8'));

const everyRule = rules => rules.flatMap(rule => [rule, ...everyRule(rule.actions.flatMap(step => step.rule ?? []))]);
const without = (it, ...keys) => Object.fromEntries(Object.entries(it).filter(([key]) => !keys.includes(key)));

/** The full game of a variant ('': the game itself). The names of the variants stay beside it, as in the builder. */
export function wayOf(file, id) {
  if (!id) return structuredClone(file);
  const {changes} = file.variants.find(it => it.id === id), game = structuredClone(file), known = new Map(everyRule(game.rules).map(rule => [rule.id, rule]));
  // (a rule that is only named by its number is the one of the game)
  const rule = it => {
    for (const inner of it.rules ?? []) known.set(inner.id, {...known.get(inner.id), ...without(inner, 'was')});
    const whole = {...known.get(it.id), ...without(it, 'was', 'rules')};
    return {...whole, actions: whole.actions.map(step => step.rule ? {...step, rule: rule(step.rule)} : step)};
  };
  const cell = (id, it) => Object.fromEntries(Object.entries({...game.grid[id], ...it}).filter(([, value]) => value !== null));
  const {rules = [], manualTriggers = [], players = [], variables = [], grid = {}, ...rest} = changes, stays = all => it => !all.find(change => change.id === it.id)?.remove;
  const parts = (all, changes) => [...all.filter(stays(changes)).map(it => ({...it, ...without(changes.find(change => change.id === it.id) ?? {}, 'was')})), ...changes.filter(it => it.was === 'new').map(it => without(it, 'was'))];
  return {
    ...game, ...rest,
    rules: [...game.rules.filter(stays(rules)).map(it => rule(rules.find(change => change.id === it.id) ?? it)), ...rules.filter(it => it.was === 'new').map(it => without(it, 'was'))],
    manualTriggers: parts(game.manualTriggers, manualTriggers), players: parts(game.players, players), variables: parts(game.variables ?? [], variables),
    grid: {...game.grid, ...Object.fromEntries(Object.entries(grid).map(([id, it]) => [id, cell(id, it)]))},
  };
}
