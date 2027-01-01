import {Chapter, Check, Finding, Light, ME, SAM, State, Step} from '../chapter';
import {AGAIN, POWER as SAYS} from '../sam-says';
import {begins} from './cheating';
import {END_RULE, START_RULE, STOP_RULE, WHOLE} from './clock';
import {dealt, refilled, REFILL_RULE} from './deals';
import {scoreOf} from './first-to-three';
import {Case, offIn, wrongIn} from './formula';
import {HAND, HIS_HAND} from './hand';
import {HIS, hisCard, list, lookAt, MINE, myCard} from './high-card';
import {CHOOSING, choosing, handMatch, inThree, newWay, wayIn, wentOn} from './luck';
import {AMOUNT, isWinRule, pointsAt, variables, WIN_RULE} from './points';
import {pickIn} from './rule-check';
import {Asks, checkRule, RuleWish, ruleWith, SettingWish, StepWish} from './wishes';
import {rewritten} from './yours';

/** v0.63: one more way to play Three cards: a 7 gives two points. What a card gives is a variable of its own. */
export const POWER_CARDS = {id: 'power-cards', name: 'Power cards'};
const inPower = {in: POWER_CARDS.id, elsewhere: SAYS.value.elsewhere};

const EACH_CARD = 3, LUCKY = 7, NAME = 'Points', RANKS = Array.from({length: 13}, (_, i) => i + 2);
const worth = (rank: number) => rank === LUCKY ? 2 : 1;
const text = (value: unknown) => String(value ?? '').trim();

// ---- The points of every card

/** The values of the game's own that every card has. */
export const cardValues = (game: any): any[] => variables(game).filter(it => Number(it.scope) === EACH_CARD);
const exceptions = (it: any): any[] => list(it?.exceptions);

/** What is wrong with a question to a card: only a 7 says yes. */
function whenWrong(when: string): { key: string, word?: string } | null {
  const cards = RANKS.map(card => ({card})), wrong = wrongIn(when, cards, it => it.card === LUCKY);
  if (!wrong) return null;
  if ('why' in wrong) return {key: wrong.why.why, word: wrong.why.word};
  const yes = wrong.is.filter(Boolean).length;
  return {key: yes === 1 ? 'other' : yes === RANKS.length - 1 && !wrong.is[RANKS.indexOf(LUCKY)] ? 'not' : 'wrong'};
}

/** What isn't right yet with the points of the cards. They are on the page Deck, in the part Values, and there only while theirs is open. */
export function checkValue({draft: game}: State): Finding[] {
  const all = cardValues(game), says = SAYS.value, inValues = (light: readonly Light[]): readonly Light[] => [...light, {at: 'deck.part:values', say: says.part}];
  // (our formula asks for its Points, and the builder gives a second one another name)
  const isOurs = (value: any) => text(value.name).toLowerCase() === NAME.toLowerCase(), it = all.find(isOurs) ?? all[0];
  if (!it) return [0, 1, 2].map(line => ({key: 'none' + line, line, ...says.none, light: inValues([{at: 'deck.add-value', there: true}])}));
  const at = (box: string, which?: string | number) => inValues([{at: `deck.${box}:${it.name}` + (which ? '|' + which : ''), there: true}]), found: Finding[] = [];
  const gone = (name: string) => inValues([{at: 'deck.delete-value:' + name, there: true}]);
  if (!isOurs(it)) return [{key: 'name:' + it.name, line: 0, ...says.name, say: says.name.say.replace('{name}', () => text(it.name)), light: gone(it.name)}];
  const spare = all.find(value => value !== it);
  if (spare) found.push({key: 'many', line: 0, ...says.many, light: gone(spare.name)});
  const every = text(it.initialValue);
  if (every !== '1') found.push({key: 'every:' + every, line: 1, ...(every ? {...says.every, say: says.every.say.replace('{number}', () => every)} : says.empty), light: at('every')});
  const some = exceptions(it), right = some.findIndex(one => !whenWrong(text(one.when))), i = Math.max(0, right);
  if (!some.length) return [...found, {key: 'no-seven', line: 2, ...says.noSeven, light: [{at: `deck.exception-when:${it.name}|new`, there: true, ...says.first}, ...at('add-exception')]}];
  const wrong = whenWrong(text(some[i].when)), gets = text(some[i].value);
  if (wrong) found.push({key: `when:${wrong.key}:${wrong.word ?? ''}`, line: 2, ...says.when[wrong.key], say: says.when[wrong.key].say.replace('{word}', () => wrong.word ?? ''), more: says.ask, light: at('exception-when', i + 1)});
  if (gets !== '2') found.push({key: 'gets:' + gets, line: 2, ...(gets ? {...says.getsOther, say: says.getsOther.say.replace('{number}', () => gets)} : says.gets), light: at('exception-value', i + 1)});
  const extra = some.findIndex((_, at) => at !== i);
  if (extra >= 0) found.push({key: 'extra', line: 2, ...says.extra, light: at('remove-exception', extra + 1)});
  return found;
}
const hasPoints = (game: any) => !checkValue({game, draft: game} as State).length;
/** They stand on the cards, in whatever look. */
export const showsPoints = (game: any): boolean => list(game.cardShows).some(show => new RegExp(`this\\.${NAME}\\b`, 'i').test(text(show.value)));

// ---- The two rules

/** Two cards, and who of the two is higher: this one against that one, and what each gives. */
const ROUNDS: readonly Case[] = [[7, 4], [9, 7], [13, 5], [14, 7], [7, 2], [3, 2], [8, 6], [14, 13]].flatMap(([a, b]) => [[a, b], [b, a]]).map(([mine, his]) => ({
  ranks: {[MINE]: mine, [HIS]: his}, points: {[MINE]: worth(mine), [HIS]: worth(his)},
}));
/** The one who wins gets what the card gives. (So it is only asked when this card is the higher one.) */
const whatItGives = (player: number, mine: number, his: number): SettingWish => ({
  ids: [AMOUNT], option: 'Amount', missing: {...SAYS.points.none[player], more: SAYS.points.more[player]},
  wrong: value => {
    const says = SAYS.points.wrong, won = ROUNDS.filter(({ranks}) => ranks![mine] > ranks![his]), off = offIn(value, won, it => it.points![mine]);
    if (!off) return null;
    const is = (wanted: (it: Case) => number) => !offIn(value, won, wanted);
    const key = 'why' in off ? off.why.why : is(() => 1) ? 'one' : is(() => 2) ? 'two' : is(it => it.points![his]) ? 'other' : is(it => it.ranks![mine]) ? 'rank' : 'wrong';
    return {...says[key], say: says[key].say.replace('{word}', () => 'why' in off ? off.why.word : ''), more: SAYS.points.more[player]};
  },
});
const gives = (wish: RuleWish['does'][number]): RuleWish['does'][number] => {
  const amount = wish.key === 'mine' ? whatItGives(ME, MINE, HIS) : wish.key === 'his' ? whatItGives(SAM, HIS, MINE) : null;
  return amount && 'when' in wish ? {...wish, does: wish.does.map((step): StepWish => ({...step, settings: step.settings.map(it => it.ids.includes(AMOUNT) ? amount : it)}))} : wish;
};
const clocks = (game: any): any[] => [START_RULE, END_RULE, STOP_RULE].map(wish => ruleWith(game, wish, WHOLE)).filter(Boolean);

/** Who wins the round gets the points of the card. */
export const POWER_RULE: RuleWish = {...REFILL_RULE, others: game => [dealt(game), ...list(game.rules).filter(isWinRule), ...clocks(game)].filter(Boolean), does: REFILL_RULE.does.map(gives)};
const GIVES: Asks = {when: 0, mine: 0, 'mine.point': 0, his: 1, 'his.point': 1};
export const givesPoints = (game: any): any => ruleWith(game, POWER_RULE, GIVES);
/** The boxes the player writes in: each Amount, and the way to one where there is none. */
const amounts = ({draft}: State): string[] => pointsAt(draft).flatMap(({place, amount, open}) => ['rules.option:' + place, ...[amount, open].filter(Boolean).flatMap(at => [`rules.value:${place}|${at}`, `rules.setting:${place}|${at}`])]);

const EQUAL = 7, GREATER = 6, GREATER_THAN = 'Greater Than >';
/** More than 2 points: the game is over, and that player won. */
export const MORE_RULE: RuleWish = {
  ...WIN_RULE, others: game => [dealt(game), refilled(game), ...clocks(game)].filter(Boolean),
  when: {
    ...WIN_RULE.when, settings: [WIN_RULE.when.settings[0], {
      ids: [GREATER], option: GREATER_THAN, missing: SAYS.more.none,
      wrong: value => value === '2' ? null : SAYS.more[!value ? 'empty' : value === '3' ? 'three' : 'other'],
    }],
  },
};
const MORE: Asks = {when: 0, end: 0};
export const winsWithMore = (game: any): any => ruleWith(game, MORE_RULE, MORE);
/** The rule about the points, and the one about the winner, by their place. */
export const pointsRuleAt = (game: any) => Number(pointsAt(game)[0]?.place.split('/')[1] ?? -1);
export const winAt = (game: any) => list(game.rules).findIndex(isWinRule);
/** Where "Equal To" stands in its When (0: nowhere). */
const equalAt = (game: any) => list(list(game.rules)[winAt(game)]?.triggers?.[0]?.parameters).findIndex(it => it.id === EQUAL) + 1;
/** The quickest way is to pick the other one in its place. */
const checkMore = (now: State): Finding[] => checkRule(now, MORE_RULE, MORE).map(it => {
  const at = equalAt(now.draft);
  return it.key === `when-${GREATER}-none` && at ? {...it, ...SAYS.more.equal, light: pickIn(`rules.setting:/${winAt(now.draft)}/triggers/0|${at}`, GREATER_THAN)} : it;
});
const itsWhen = ({draft}: State): string[] => {
  const place = `/${winAt(draft)}/triggers/0`;
  return ['rules.option:' + place, ...[1, 2, 3].flatMap(at => [`rules.value:${place}|${at}`, `rules.setting:${place}|${at}`, `rules.remove-option:${place}|${at}`])];
};

// ---- The words

const about = (game: any) => text(wayIn(game, POWER_CARDS.id)?.description), whole = (written: unknown, lines: Parameters<typeof rewritten>[1]) => rewritten(text(written), lines);
const isWritten = ({game}: State) => !!about(game) && whole(game.description, SAYS.what) === text(game.description) && whole(game.howToPlay, SAYS.lines) === text(game.howToPlay);

const chosen = (now: State) => myCard(now) || wentOn(now, now), hisPlayed = (now: State) => hisCard(now) || wentOn(now, now);
const scored = (player: number, points: number): Check => now => scoreOf(now, player) === points;

/** Chapter 14, Power cards: a variable of the cards, seen on the table by everybody, and a rule that asks the card. */
export const POWER: Chapter = {
  key: 'power',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.value}, {from: 'points', name: SAYS.parts.points}, {from: 'four', name: SAYS.parts.more}, {from: 'start-real', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello, mood: 'wow'},
    {id: 'add', on: 'builder', ...inThree, elsewhere: SAYS.add.elsewhere, ...newWay(POWER_CARDS, SAYS.add)},
    {
      id: 'value', on: 'deck', ...inPower, go: SAYS.value.go, way: SAYS.value.go, talk: SAYS.value.talk, tells: SAYS.value.tells, say: SAYS.value.say,
      gives: ['deck.add-value', 'word:this'], later: [{gives: ['deck.every', 'deck.exceptions'], when: now => cardValues(now.draft).length > 0, say: SAYS.value.boxes}],
      task: {lines: SAYS.value.lines, good: SAYS.value.good, check: checkValue},
      keeps: now => hasPoints(now.game),
    },
    {
      id: 'show', on: 'deck', ...inPower, gives: ['deck.show-value', 'deck.part:on'], say: SAYS.show.say, done: now => showsPoints(now.game), rest: 600,
      light: [
        {at: 'looks.all', there: true, say: SAYS.show.pick}, {at: 'deck.open:' + NAME, there: true, unless: 'deck.show-value:' + NAME, say: SAYS.show.open}, {at: 'deck.show-value:' + NAME, there: true},
        {at: 'deck.part:values', say: SAYS.show.tab},
      ],
    },
    {
      id: 'placed', on: 'deck', ...inPower, gives: ['deck.on-card', 'deck.change-look'], tells: SAYS.placed.tells, say: SAYS.placed.say, next: SAYS.placed.next, mood: 'wow',
      light: [{at: 'looks.all', there: true}, {at: 'deck.on-card', there: true, look: true}, {at: 'deck.part:on', say: SAYS.placed.tab}], works: ['deck.on-card', 'deck.change-look', 'looks.all'],
    },
    {
      id: 'points', on: 'rules', ...inPower, go: SAYS.points.go, way: SAYS.points.go, talk: SAYS.points.talk, gives: ['word:points'], say: SAYS.points.say, works: amounts,
      task: {lines: SAYS.points.lines, good: SAYS.points.good, check: now => checkRule(now, POWER_RULE, GIVES)},
      keeps: now => !!givesPoints(now.game),
    },

    {...begins('start', 'four', SAYS.start, ['7♥ 4♣ J♦ 3♠ 2♦ 5♣', '7♠ 6♣']), ...inPower, elsewhere: SAYS.start.elsewhere},
    {id: 'look', on: 'table', ...inPower, say: SAYS.look.say, next: SAYS.look.next, mood: 'wow', light: lookAt(HAND)},
    {id: 'choose', on: 'table', ...inPower, redo: 'four', say: SAYS.choose.say, again: SAYS.choose.again, done: chosen, works: CHOOSING, rest: 700, light: choosing(SAYS.choose.put)},
    {
      id: 'sam-chooses', on: 'table', ...inPower, redo: 'four', say: SAYS.samChooses, again: AGAIN.sam, mood: 'think', done: hisPlayed, light: lookAt(HIS_HAND), rest: 2200,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS},
    },
    {
      id: 'two', on: 'table', ...inPower, say: SAYS.two.same, next: SAYS.two.next, light: [{at: 'table.players', look: true}],
      asides: [{when: scored(ME, 2), say: SAYS.two.mine, mood: 'wow'}, {when: now => scoreOf(now, ME) > 0, say: SAYS.two.one}, {when: now => scoreOf(now, SAM) > 0, say: SAYS.two.his, mood: 'laugh'}],
    },
    {id: 'four', on: 'any', say: SAYS.four.say, choices: SAYS.four.choices, mood: 'think', mended: {when: now => !!winsWithMore(now.game)}},
    {
      id: 'more', on: 'rules', ...inPower, go: SAYS.more.go, way: SAYS.more.go, gives: ['piece:variable.greaterThan'], say: SAYS.more.say, works: itsWhen,
      task: {lines: SAYS.more.lines, good: SAYS.more.good, check: checkMore},
      keeps: now => !!winsWithMore(now.game),
    },
    {
      id: 'words', on: 'about', ...inPower, go: SAYS.words.go, way: SAYS.words.go, say: SAYS.words.say, done: isWritten, light: [{at: ['variants.about', 'about.what', 'about.how'], look: true}],
      fill: {
        label: SAYS.words.fill, without: 'variants.this',
        fields: now => [{type: 'variants.about', text: SAYS.words.about}, {type: 'about.what', text: whole(now.game.description, SAYS.what)}, {type: 'about.how', text: whole(now.game.howToPlay, SAYS.lines)}],
      },
    },

    {...begins('start-real', 'end', SAYS.startReal), ...inPower, elsewhere: SAYS.start.elsewhere},
    {id: 'real', ...handMatch(SAYS.real), ...inPower, elsewhere: SAYS.start.elsewhere},
  ],
};
