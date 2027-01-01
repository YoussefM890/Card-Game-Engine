import {ME, SAM, State, Step} from './chapter';
import {SAMS} from './chapters/break';
import {SHUFFLE_RULE} from './chapters/cheating';
import {CLOCK, clockOf, END_RULE, START_RULE, STOP_RULE, timers} from './chapters/clock';
import {buttonOf, DECK, EMPTY, HERS, HIS, list, MINE, SAM_PLAYS} from './chapters/high-card';
import {dealt, DEAL_RULE, drawRules, REFILL_RULE, refilled} from './chapters/deals';
import {DRAWS, HAND, HANDS, HIS_HAND, ruleOf, rulesOf} from './chapters/hand';
import {TURN} from './chapters/face-down';
import {HIS_MOVE} from './chapters/joins';
import {asBuilt, BOOM, isTwinsIf, THREE_CARDS} from './chapters/luck';
import {lineOf, linesOf, mayMine} from './chapters/permissions';
import {cardValues, MORE_RULE, pointsRuleAt, POWER_CARDS, POWER_RULE, winAt} from './chapters/power';
import {POINTS_RULE, ROUND, SCORE, variableOf, variables, VariableWish, WIN_RULE} from './chapters/points';
import {isShuffle} from './chapters/rule-check';
import {doTheRest, ifOf, isKnown, ownRule, PLACE, PLACES_RULE, pointsAt, sharedButton, TRIO} from './chapters/sister';
import {needsOf} from './finished';

/**
 * v0.63: makes what a step asks the player to build, as our own finished game of the chapter (`ours`) has it, from whatever he has made
 * of it so far. Only for whoever tries the chapters out: "Do it for me" is there when the page says so (`cge-try`, tutorial
 * component), and never online. The tests build with it too.
 */
type Work = (game: any, ours: any, step: Step) => void;

const copy = <T>(it: T): T => structuredClone(it);
/** What stands in these fields of the game. */
const fields = (...names: string[]): Work => (game, ours) => { for (const name of names) game[name] = copy(ours[name]); };
const look = (row: string): Work => (game, ours) => { game.appearance = {...game.appearance, [row]: ours.appearance[row]}; };
const cells = (...which: number[]): Work => (game, ours) => { for (const cell of which) game.grid[cell] = copy(ours.grid[cell]); };

/** A button of our game, for this player. The one he has worked on keeps its number, and those too many go. */
const button = (player: number): Work => (game, ours) => {
  const all = list(game.manualTriggers), others = player === ME ? [] : [buttonOf(game, ME)].filter(Boolean), free = all.filter(it => !others.includes(it));
  const mine = buttonOf(game, player) ?? free.at(-1), whole = copy(buttonOf(ours, player)), id = mine?.id ?? Math.min(0, ...all.map(it => Number(it.id))) - 1;
  game.manualTriggers = [...others, {...whole, id}];
};
const usable = (player: number): Work => (game, ours) => { buttonOf(game, player).availableWhen = buttonOf(ours, player).availableWhen; };

/** A variable of our game; the one he has worked on becomes it. */
const variable = (wish: VariableWish, ...others: VariableWish[]): Work => (game, ours) => {
  const kept = others.map(other => variableOf(game, other.name)).filter(Boolean), it = variableOf(game, wish.name) ?? variables(game).filter(v => !kept.includes(v)).at(-1);
  const id = it?.id ?? Math.max(0, ...variables(game).map(v => Number(v.id))) + 1;
  game.variables = [...kept, {...copy(variableOf(ours, wish.name)), id, ...it && {visibility: it.visibility}}];
};

/** Everybody sees it, as in our game. */
const shows = ({name}: VariableWish): Work => (game, ours) => { variableOf(game, name).visibility = copy(variableOf(ours, name).visibility); };

const TIMER = 70;
/** Our rule in the words of his game: the numbers of his buttons, variables and clocks. */
function inHis(rule: any, game: any, ours: any): any {
  const button = (id: number) => (player => player === undefined ? id : buttonOf(game, player)?.id ?? id)([ME, SAM].find(player => buttonOf(ours, player)?.id === id));
  const variable = (id: string) => (name => String(name ? variableOf(game, name)?.id ?? id : id))(variables(ours).find(v => String(v.id) === id)?.name);
  const settings = (step: any, ofVariable: number) => ({...step, parameters: list(step.parameters).map(p => p.id === ofVariable ? {...p, value: variable(String(p.value))} : p.id === TIMER ? {...p, value: String(clockOf(game)?.id ?? p.value)} : p)});
  return {
    ...rule, triggers: list(rule.triggers).map(trigger => ({...settings(trigger, 19), id: button(trigger.id)})),
    actions: list(rule.actions).map(step => step.rule ? {...step, rule: inHis(step.rule, game, ours)} : settings(step, 12)),
  };
}

/**
 * The rule `which` of our game, with its steps up to `to`. What was finished before stays as he made it: the other rules (`others`),
 * and the parts of the rule he goes on with; the rest of that rule is ours, from the step `from` on.
 */
const rule = (which: number, others: (game: any) => any[], from = 0, to = 99): Work => (game, ours, step) => {
  const kept = others(game), whole = inHis(copy(ours.rules[which]), game, ours), goesOn = step.task!.goesOn?.(game) && step.task!.goesOn;
  const mine = goesOn ? goesOn(game) : list(game.rules).filter(it => !kept.includes(it)).at(-1);
  const made = {
    ...whole, description: mine?.description?.trim() ? mine.description : '',
    ...goesOn && {triggers: needsOf(game, goesOn, 'triggers')},
    actions: [...goesOn ? needsOf(game, goesOn, 'actions') : [], ...whole.actions.slice(from, to).map((it: any) => it.rule ? {...it, rule: {...it.rule, description: ''}} : it)],
  };
  game.rules = mine ? list(game.rules).filter(it => it === mine || kept.includes(it)).map(it => it === mine ? made : it) : [...list(game.rules), made];
};

/** Chapter 7: another way to play, and the words that stand beside its name. */
const way = ({id, name}: typeof BOOM): Work => game => { if (!list(game.variants).some(it => it.id === id)) game.variants = [...list(game.variants), {id, name, changes: {}}]; };
const aboutWay = (id: string): Work => (game, ours) => {
  const description = ours.variants.find((it: any) => it.id === id).description;
  game.variants = game.variants.map((it: any) => it.id === id ? {...it, description} : it);
};

/** A new step of our rule of the points, after the two Ifs that he has. What he made of it so far goes. */
const afterIfs = (which: (ours: any, step: any) => boolean): Work => (game, ours) => {
  const mine = asBuilt(game), kept = [...POINTS_RULE.others(game), ...HANDS.map(({player}) => game.rules[ruleOf(game, player)])], one = copy(asBuilt(ours).actions.find((step: any) => which(ours, step)));
  const steps = needsOf(game, asBuilt, 'actions'), at = steps.filter(step => step.rule).length;
  if (one.rule) {
    const {id, ...inner} = inHis(one.rule, game, ours);
    one.rule = {...inner, description: ''};
  }
  const made = {...mine, triggers: needsOf(game, asBuilt, 'triggers'), actions: [...steps.slice(0, at), one, ...steps.slice(at)]};
  game.rules = list(game.rules).filter(it => it === mine || kept.includes(it)).map(it => it === mine ? made : it);
};

/** Of the two hands, only who sees them, or only how their cards lie. */
const hands = (...names: string[]): Work => (game, ours) => {
  for (const {cell} of HANDS) game.grid[cell] = {...Object.fromEntries(Object.entries(game.grid[cell] ?? {id: cell, visibleTo: [], visibleToTeams: []}).filter(([name]) => name !== 'unused' && !names.includes(name))), ...copy(Object.fromEntries(names.map(name => [name, ours.grid[cell][name]])))};
};

/** The rules of the two buttons, and none beside those that were there. */
const draws: Work = (game, ours) => {
  const rules = list(game.rules), kept = rules.filter(it => isShuffle(it) || DRAWS[ME].others!(game).includes(it) && DRAWS[SAM].others!(game).includes(it));
  const made = HANDS.map(({player}) => {
    const mine = rules[ruleOf(game, player)];
    const {id, ...rule} = inHis(copy(ours.rules[ruleOf(ours, player)]), game, ours);
    return {...mine?.id ? {id: mine.id} : {}, ...rule, description: mine?.description ?? ''};
  });
  game.rules = [...made, ...kept];
};

/** Chapter 8: who may move what. The line that is right already stays as he made it; what a card says, and the notes, are Sam's to write. */
const doors = (entries: (game: any, ours: any) => any[]): Work => (game, ours) => { game.permissions = {denyByDefault: true, entries: entries(game, ours)}; };
const line = (player: number) => (game: any, ours: any) => {
  const mine = linesOf(game)[lineOf(game, player)], {id, reason, ...whole} = copy(linesOf(ours)[lineOf(ours, player)]);
  return {...mine?.id ? {id: mine.id} : {}, ...whole, description: ''};
};
const kept = (game: any, ours: any) => {
  const mine = linesOf(game)[lineOf(game, ME)];
  return mine && mayMine({permissions: {denyByDefault: true, entries: [mine]}}) ? mine : line(ME)(game, ours);
};

/** Chapter 9: only what Sam broke. */
const drawsAgain: Work = (game, ours) => {
  const whole = inHis(copy(ours.rules[ruleOf(ours, SAM)]), game, ours), {id, ...rule} = whole;
  const kept = list(game.rules).filter(it => isShuffle(it) || SAMS.others!(game).includes(it)), at = ruleOf(game, ME) + 1;
  game.rules = [...kept.slice(0, at), {...rule, description: ''}, ...kept.slice(at)];
};

/** Chapter 9: the player's card comes into his hand again. */
const landsAgain: Work = (game, ours) => {
  const [rule, ...more] = rulesOf(game, ME);
  rule.actions = copy(ours.rules[ruleOf(ours, ME)].actions);
  game.rules = game.rules.filter((it: any) => !more.includes(it));
};

/** Chapter 10: the clock, one is enough. (How his looks stays as he likes it.) */
const clock: Work = (game, ours) => { game.timers = [{...copy(clockOf(ours)), id: clockOf(game)?.id ?? 1, name: clockOf(game)?.name ?? CLOCK, ...clockOf(game)?.look && {look: clockOf(game).look}}]; };

/** Chapter 12: one rule and one button for everybody. Sam's old ones go, and the player's keep their number and name. */
const shared: Work = (game, ours) => {
  const mine = game.rules[ownRule(game)], whole = copy(ours.rules[ownRule(ours)]);
  if (mine) mine.actions = whole.actions; else game.rules.unshift(whole);
  game.rules = game.rules.filter((it: any) => isKnown(game, it));
};
const sharedOne: Work = (game, ours) => {
  const mine = game.manualTriggers[sharedButton(game)], {visibleTo, availableWhen} = ours.manualTriggers[sharedButton(ours)];
  game.manualTriggers = [{...mine, visibleTo: [...visibleTo], availableWhen}];
};
/** ... and the two boxes of the rule about the points. */
const highest: Work = (game, ours) => {
  const [mine, whole] = [game, ours].map(it => it.rules[pointsAt(it)]);
  mine.triggers = copy(whole.triggers);
  mine.actions[ifOf(mine, ME)].rule.triggers = copy(whole.actions[ifOf(whole, ME)].rule.triggers);
  game.rules = game.rules.filter((it: any) => isKnown(game, it));
};

/** Chapter 13: the last two steps of a rule of ours, where the cards are given out. */
const gives = (which: (ours: any) => any, others: (game: any) => any[]): Work => (game, ours, step) => {
  const at = ours.rules.indexOf(which(ours)), {length} = ours.rules[at].actions;
  rule(at, others, length - 2)(game, ours, step);
};

/** Chapter 14: every card has its points, and no other value beside them. */
const points: Work = (game, ours) => {
  const mine = cardValues(game)[0], [whole] = cardValues(ours), id = mine?.id ?? Math.max(0, ...variables(game).map(it => Number(it.id))) + 1;
  game.variables = [...variables(game).filter(it => !cardValues(game).includes(it)), {...copy(whole), id}];
};
/** ... and the Amounts of the one rule, or the When of the other, are ours. What was there besides them goes. */
const ofRule = (at: (game: any) => number, others: (game: any) => any[], takes: (mine: any, whole: any) => void): Work => (game, ours) => {
  const mine = game.rules[at(game)], kept = others(game);
  takes(mine, inHis(copy(ours.rules[at(ours)]), game, ours));
  game.rules = game.rules.filter((it: any) => it === mine || kept.includes(it));
};
const amounts = (mine: any, whole: any) => {
  const ifs = (rule: any): any[] => list(rule.actions).filter(step => step.rule);
  ifs(mine).forEach((step, i) => { step.rule.actions = ifs(whole)[i].rule.actions; });
};

/** By chapter and step. */
export const WORK: Readonly<Record<string, Work>> = {
  'two/add-me': (game, ours) => { game.players = [list(game.players)[0], copy(ours.players[1])]; },
  'two/size': (game, ours) => {
    const {width, height} = ours;
    Object.assign(game, {width, height, startingPosition: Math.floor(width * height / 2), grid: Object.fromEntries(Array.from({length: width * height}, (_, id) => [id, {id, visibility: 2, visibleTo: [], visibleToTeams: []}]))});
  },
  'two/mine': cells(MINE), 'two/his': cells(HIS),
  'two/cards': (game, ours) => { game.startingDeck = copy(ours.startingDeck); },
  'two/deck': (game, ours, step) => { game.startingPosition = DECK; cells(DECK)(game, ours, step); },
  'two/button': button(ME), 'two/rule': rule(0, () => []),
  'joins/button': button(SAM), 'joins/rule': rule(1, game => HIS_MOVE.others!(game)),
  'joins/perspective': (game, ours) => { for (const player of game.players) player.perspective = ours.players.find((p: any) => p.id === player.id)?.perspective ?? player.perspective; },
  'joins/open': cells(MINE, HIS), 'joins/unused': cells(...EMPTY, MINE, HIS),
  'cheating/mix': rule(2, SHUFFLE_RULE.others), 'cheating/usable': usable(ME), 'cheating/usable-his': usable(SAM),
  'won/features': game => { game.modules = [...new Set([...list(game.modules), 'variables'])]; },
  'won/add-score': (game, ours) => { if (!variables(game).length) game.variables = [{...copy(ours.variables[0]), name: 'Variable', scope: 0}]; },
  'won/score': variable(SCORE), 'won/when': rule(3, POINTS_RULE.others, 0, 0), 'won/mine': rule(3, POINTS_RULE.others, 0, 1), 'won/his': rule(3, POINTS_RULE.others, 1, 2),
  'won/see': shows(SCORE), 'three/show-round': shows(ROUND),
  'three/round': variable(ROUND, SCORE), 'three/back': rule(3, POINTS_RULE.others, 2, 5), 'three/next': rule(3, POINTS_RULE.others, 5, 7), 'three/win': rule(4, WIN_RULE.others),
  'yours/theme': look('theme'), 'yours/table': look('table'), 'yours/back': look('cardBack'), 'yours/words': fields('description', 'howToPlay'),
  'luck/features': game => { game.modules = [...new Set([...list(game.modules), 'variants'])]; },
  'luck/add': way(BOOM), 'luck/three': way(THREE_CARDS), 'luck/boom': afterIfs(isTwinsIf),
  'luck/about': (game, ours, step) => { game.baseName = ours.baseName; aboutWay(BOOM.id)(game, ours, step); },
  'luck/hands': (game, ours, step) => { hands('visibility', 'visibleTo', 'visibleToTeams')(game, ours, step); cells(...EMPTY.filter(cell => cell !== HAND && cell !== HIS_HAND))(game, ours, step); },
  'luck/fan': hands('layout', 'take'),
  'luck/draw': (game, ours, step) => { game.manualTriggers = [buttonOf(game, ME), buttonOf(game, SAM)]; for (const player of [ME, SAM]) usable(player)(game, ours, step); },
  'luck/moves': draws, 'luck/words': (game, ours, step) => { fields('description', 'howToPlay')(game, ours, step); aboutWay(THREE_CARDS.id)(game, ours, step); },
  'twice/features': game => { game.modules = [...new Set([...list(game.modules), 'permissions'])]; },
  'twice/closed': doors(linesOf),
  'twice/add-line': (game, ours, step) => { if (!linesOf(game).length) doors(() => [{effect: 1, playerIds: [], teamIds: [], cells: [], direction: 0, when: '', description: '', visibilities: [1]}])(game, ours, step); },
  'twice/yours': doors((game, ours) => [line(ME)(game, ours)]),
  'twice/his': doors((game, ours) => [kept(game, ours), line(SAM)(game, ours)]),
  'twice/down': cells(MINE, HIS), 'twice/turn': afterIfs((_, step) => step.id === TURN), 'twice/words-down': fields('howToPlay'),
  'forever/features': game => { game.modules = [...new Set([...list(game.modules), 'timers'])]; },
  'forever/add': game => { game.timers = timers(game).length ? timers(game).map((it, i) => i ? it : {...it, name: CLOCK}) : [{id: 1, name: CLOCK, time: '30'}]; },
  'forever/clock': clock, 'forever/starts': rule(5, START_RULE.others), 'forever/ends': rule(6, END_RULE.others), 'forever/stop': rule(7, STOP_RULE.others),
  'beats/features': game => { game.modules = [...new Set([...list(game.modules), 'cardValues'])]; },
  'beats/number': (game, ours) => { game.cardColumns = copy(ours.cardColumns); },
  'beats/words': (game, ours) => { game.howToPlay = ours.howToPlay; }, 'beats/words-three': (game, ours) => { game.howToPlay = ours.howToPlay; },
  'break/fix': landsAgain, 'break/fix-four': landsAgain,
  'sister/add': way(TRIO),
  'sister/chair': (game, ours) => { game.players = [...list(game.players).slice(0, 2), copy(ours.players[2])]; }, 'sister/place': cells(HERS),
  'sister/where': (game, ours, step) => {
    variable(PLACE, SCORE, ROUND)(game, ours, step);
    variableOf(game, PLACE.name).visibility = copy(variableOf(ours, PLACE.name).visibility);
  },
  'sister/places': rule(4, PLACES_RULE.others), 'sister/shared': shared, 'sister/button': sharedOne, 'sister/points': highest, 'sister/rest': doTheRest,
  'sister/words': (game, ours, step) => { fields('description', 'howToPlay')(game, ours, step); aboutWay(TRIO.id)(game, ours, step); },
  'deals/deal': gives(dealt, DEAL_RULE.others), 'deals/refill': gives(refilled, REFILL_RULE.others), 'deals/words': fields('howToPlay'),
  'deals/rules-go': game => { const gone = drawRules(game); game.rules = game.rules.filter((it: any) => !gone.includes(it)); }, 'deals/buttons-go': game => { game.manualTriggers = []; },
  'power/add': (game, ours, step) => {
    way(POWER_CARDS)(game, ours, step);
    Object.assign(game.variants.find((it: any) => it.id === POWER_CARDS.id), {changes: copy(list(game.variants).find(it => it.id === THREE_CARDS.id)?.changes ?? {})});
  },
  'power/value': points, 'power/show': (game, ours) => { game.cardShows = copy(ours.cardShows); },
  'power/points': ofRule(pointsRuleAt, POWER_RULE.others, amounts), 'power/more': ofRule(winAt, MORE_RULE.others, (mine, whole) => { mine.triggers = whole.triggers; }),
  'power/words': (game, ours, step) => { fields('description', 'howToPlay')(game, ours, step); aboutWay(POWER_CARDS.id)(game, ours, step); },
  'break/fix-two': doors((game, ours) => linesOf(game).filter((_, i) => [ME, SAM].some(player => i === lineOf(game, player))).map((it, i) => i === lineOf(game, ME) ? {...it, when: linesOf(ours)[lineOf(ours, ME)].when} : it)),
  'break/alone': drawsAgain,
  'break/named': (game, ours) => { const rule = game.rules[ruleOf(game, SAM)]; if (rule) rule.description = ours.rules[ruleOf(ours, SAM)].description; },
};

/** Does nothing where all is right already. The names are left to Sam. */
export function doWork(chapter: string, step: Step, game: any, ours: any) {
  if (!step.task || step.task.check({game, draft: game} as State).length) WORK[`${chapter}/${step.id}`]?.(game, ours, step);
}

/** ... and he writes them. */
export function nameIt(step: Step, game: any) {
  const name = step.task?.name;
  if (!name || name.has(game)) return;
  for (const field of name.fields({game, draft: game} as State)) {
    if (!('type' in field)) continue;
    const [place, which = ''] = field.type.split(':'), [on, what] = place.split('.');
    if (on === 'rules') which.split('/').slice(1).reduce((it: any, part) => it[part], game.rules).description = field.text;
    else if (on === 'permissions') linesOf(game)[+which][what === 'note' ? 'description' : what] = field.text;
    else if (on === 'variables') (variableOf(game, field.text) ?? {}).name = field.text;
    else (which ? list(game.manualTriggers)[+which] : buttonOf(game, SAM))[what] = field.text;
  }
}

/** The whole step: the game as it is when the player has done it, Sam has checked it, and it has its name. */
export function doIt(chapter: string, step: Step, draft: any, ours: any): any {
  const game = copy(draft);
  doWork(chapter, step, game, ours);
  nameIt(step, game);
  return game;
}
