/**
 * v0.63: what the steps before this one made is finished: it stays as it is, while everything in the thing the player builds now
 * works, also what is wrong. `base` is the game as it was when the step began, `draft` as it is on the page.
 */
const list = (value: any): any[] => Array.isArray(value) ? value : [];

/** Which of these were there before and are still the same (of two that are the same, the first). */
function unchanged(now: any[], before: any[]): Set<number> {
  const left = before.map(it => JSON.stringify(it)), same = new Set<number>();
  now.forEach((it, i) => {
    const at = left.indexOf(JSON.stringify(it));
    if (at < 0) return;
    left.splice(at, 1);
    same.add(i);
  });
  return same;
}

const PARTS = ['triggers', 'actions'] as const;
type Part = typeof PARTS[number];
/** The lines of the page Move permissions as the player made them: without the number they get when the game is saved, whatever order their parts have. */
const linesOf = (game: any) => list(game.permissions?.entries).map(({id, ...line}) => Object.entries(line).filter(([, value]) => value !== undefined && value !== '').sort(([a], [b]) => a < b ? -1 : 1));
const OF: Readonly<Record<string, string>> = {player: 'players', button: 'manualTriggers', variable: 'variables', timer: 'timers'};

/** The parts of the rule the player goes on with (Task.goesOn) that make it that rule: they are finished, the rest is his. */
export function needsOf(game: any, goesOn: (game: any) => any, part: Part): any[] {
  // (What was built too early may be wrong: without it, it is still the rule he goes on with.)
  const mine = goesOn(game);
  // (one after the other, from the end: of two that are the same the first one stays)
  return list(mine[part]).reduceRight((left: any[], it) => {
    const without = left.filter(other => other !== it);
    return goesOn({...game, rules: list(game.rules).map(rule => rule === mine ? {...mine, [part]: without} : rule)}) ? without : left;
  }, list(mine[part]));
}

/**
 * `thing`: as the pages mark it with data-focus: "player:0" and "button:0" by their row, "variable:3" by its id, "permission:1" and "timer:0" by their
 * place in the list, a rule or a part of it by its place in the game file, "/rules/2/actions/0/rule". `goesOn`: the rule the player goes on with (Task.goesOn): what it needs
 * to be that rule is finished, the rest of it is his. `adds`: a button that adds something to the thing.
 */
export function isFinished(thing: string, base: any, draft: any, goesOn?: (game: any) => any, adds = false): boolean {
  const [, kind, which] = thing.match(/^(player|button|variable|timer):(.+)$/) ?? [];
  if (kind) {
    const id = kind === 'variable' ? which : list(draft[OF[kind]])[+which]?.id;
    return list(base[OF[kind]]).some(it => String(it.id) === String(id));
  }
  const [, line] = thing.match(/^permission:(\d+)$/) ?? [];
  if (line) return unchanged(linesOf(draft), linesOf(base)).has(+line);
  const [, at, part, item] = thing.match(/^\/rules\/(\d+)(?:\/(triggers|actions)\/(\d+))?/) ?? [];
  if (!at) return false;
  const rules = list(draft.rules), mine = goesOn?.(base);
  const others = unchanged(rules, list(base.rules).filter(rule => rule !== mine));
  if (others.has(+at)) return true;
  const needs = (of: Part) => needsOf(base, goesOn!, of);
  const has = (rule: any) => PARTS.every(of => unchanged(list(rule[of]), needs(of)).size === needs(of).length);
  if (!mine || +at !== rules.findIndex((rule, i) => !others.has(i) && has(rule))) return false;
  return part ? unchanged(list(rules[+at][part]), needs(part as Part)).has(+item) : !adds;
}
