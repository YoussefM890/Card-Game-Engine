import {Chapter, Check, Light, ME, SAM, State, Step} from '../chapter';
import {AGAIN, LUCK as SAYS, NAMING, POINTS_SAY} from '../sam-says';
import {begins} from './cheating';
import {match, PLACING, roundOf, scoreOf, wins} from './first-to-three';
import {wrongIn} from './formula';
import {bothColours, checkDraw, checkFan, checkHands, checkMoves, DRAWS, FULL, HAND, HANDS, HIS_HAND, isDrawRight, landsIn, rowOf, ruleOf} from './hand';
import {buttonOf, HIS, hisCard, list, lookAt, MINE, myCard, playButton} from './high-card';
import {isVariable, POINTS_RULE} from './points';
import {doesMove} from './rule-check';
import {usableOf} from './usable';
import {Asks, checkRule, InnerWish, RuleWish, ruleWith} from './wishes';

/** The two new ways to play. (Sam gives them their names, so every player has the same ones.) */
export const BOOM = {id: 'boom', name: 'Boom!'}, THREE_CARDS = {id: 'three-cards', name: 'Three cards'};
export const inThree = {in: THREE_CARDS.id};
export const wayIn = (game: any, id: string) => list(game.variants).find(it => it.id === id);

/** Sam brings a new way to play: the button above the page, its name, and Add. */
export const newWay = (way: typeof BOOM, says: { say: string, ask: string, fill: string, create: string, again: string }): Pick<Step, 'opens' | 'say' | 'again' | 'done' | 'fill' | 'light'> => ({
  opens: way.id, say: says.say, again: says.again, done: now => !!wayIn(now.game, way.id),
  fill: {label: says.fill, say: says.ask, without: 'variants.add', until: 'variants.create', fields: [{type: 'variants.new-name', text: way.name}]},
  light: [{at: 'variants.create', there: true, say: says.create}, {at: 'variants.new-name', there: true, look: true, say: says.ask}, {at: 'variants.add'}],
});

// ---- Boom!

const SET = 6, TWINS = [[8, 8], [13, 13], [1, 1], [2, 2], [9, 4], [4, 9], [13, 1], [1, 13], [2, 3], [3, 2]].map(([mine, his]) => ({ranks: {[MINE]: mine, [HIS]: his}}));

/** The third If of the rule: both cards are the same, then every Score is 0. */
const TWINS_IF: InnerWish = {
  key: 'boom', copies: 'his', missing: SAYS.boom.noIf,
  when: {
    id: 8, option: 'Condition', missing: POINTS_SAY.noCondition, open: POINTS_SAY.conditionOpen, other: POINTS_SAY.conditionOpen,
    settings: [{
      ids: [13], option: 'Condition', comes: true, missing: SAYS.boom.same['none'],
      wrong: value => {
        const asks = (is: (mine: number, his: number) => boolean) => wrongIn(value, TWINS, it => is(it.ranks[MINE], it.ranks[HIS])), wrong = asks((mine, his) => mine === his), says = SAYS.boom.same;
        if (!wrong) return null;
        const words = says['why' in wrong ? wrong.why.why : !asks((mine, his) => mine > his) || !asks((mine, his) => mine < his) ? 'higher' : !asks((mine, his) => mine !== his) ? 'not' : !asks((mine, his) => mine >= his) || !asks((mine, his) => mine <= his) ? 'also' : 'wrong'];
        return {...words, say: words.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more: says['more'].hint};
      },
    }],
  },
  does: [{
    key: 'zero', id: SET, option: 'Set Variable', missing: SAYS.boom.noDo, instead: {7: SAYS.boom.adds},
    settings: [
      {...isVariable(12, 'Score'), missing: SAYS.boom.noVariable},
      {ids: [9], option: 'Value', comes: true, missing: SAYS.boom.noValue, wrong: value => value === '0' ? null : value ? SAYS.boom.otherValue : SAYS.boom.value},
      {
        ids: [10], option: 'For players', optional: true, missing: SAYS.boom.onlyMe, pick: value => value.includes(String(ME)) ? 'Player 2' : 'Player 1',
        wrong: value => value === String(ME) ? SAYS.boom.onlyMe : value === String(SAM) ? SAYS.boom.onlySam : null,
      },
    ],
  }],
};
const [IF_MINE, IF_HIS, ...REST] = POINTS_RULE.does, BACK = ['back-mine', 'back-his'];
export const BOOM_RULE: RuleWish = {
  ...POINTS_RULE, does: [IF_MINE, IF_HIS, TWINS_IF, ...REST],
  order: [...POINTS_RULE.order!, ...BACK.map(then => ({first: 'boom', then, words: SAYS.boom.order, pull: 'first' as const}))],
};
/** The whole rule as chapter 5 left it, and the piece that is new. */
export const BEFORE: Asks = {when: 0, mine: 0, 'mine.point': 0, his: 0, 'his.point': 0, pause: 0, 'back-mine': 0, 'back-his': 0, mix: 0, round: 0};
const BOOMS: Asks = {boom: 0, 'boom.zero': 1};
export const asBuilt = (game: any) => ruleWith(game, POINTS_RULE, BEFORE);
const boomRule = (game: any) => ruleWith(game, BOOM_RULE, {...BEFORE, ...BOOMS});
/** The new If of that rule: the one that is right without the others. */
export const isTwinsIf = (game: any, step: any) => !!step.rule && !!ruleWith({...game, rules: [{triggers: asBuilt(game)?.triggers, actions: [step]}]}, BOOM_RULE, BOOMS);
const twinsAt = (game: any) => {
  const rule = boomRule(game), i = list(rule?.actions).findIndex(step => isTwinsIf(game, step));
  return {at: `/${list(game.rules).indexOf(rule)}/actions/${i}/rule`, step: list(rule?.actions)[i]};
};

/** Two cards of the same height lie there, or did just now: round 2 or later, and nobody has a point. */
const same = (now: State) => {
  const [mine, his] = [MINE, HIS].map(cell => now.table.top(cell)?.name.replace(/ of .*/, ''));
  return !!mine && mine === his;
};
const noPoints = (now: State) => !scoreOf(now, ME) && !scoreOf(now, SAM);
const boomed: Check = now => noPoints(now) && (same(now) || roundOf(now) > 1);

// ---- Three cards

export const inHand = (now: State) => now.table.cards(HAND), inHis = (now: State) => now.table.cards(HIS_HAND);
/** The round is over: the cards that lay there went back already. */
export const wentOn: Check = now => roundOf(now) > 1 || !noPoints(now);
/** From the hand to the place, and never a second card on top of the first. */
export const CHOOSING = (now: State) => myCard(now) || now.table.ended ? [] : ['table.cell:' + HAND, 'table.cell:' + MINE];
const drawsCard = (now: State) => inHis(now) < FULL ? buttonOf(now.game, SAM)?.id ?? null : null;

type Said = Readonly<Record<'say' | 'again', string>>;
/** The player takes his cards, and then Sam takes his. `redo`: the step after which nobody needs them any more. */
export const takesThree = (id: string, redo: string, says: Said): Step =>
  ({id, on: 'table', ...inThree, redo, say: says.say, again: says.again, done: now => inHand(now) >= FULL || myCard(now) || wentOn(now, now), light: [{at: playButton}], rest: 700});
export const samTakesThree = (id: string, redo: string, say: string): Step =>
  ({id, on: 'table', ...inThree, redo, say, again: AGAIN.sam, mood: 'laugh', done: now => inHis(now) >= FULL || hisCard(now) || wentOn(now, now), samPlays: drawsCard, light: lookAt(HIS_HAND), rest: 900});
/** First a card in the hand, then the place. */
export const choosing = (put: string): readonly Light[] => [
  {at: 'table.cell:' + MINE, when: now => now.table.picked(HAND) && !myCard(now), say: put, name: SAYS.myPlace}, {at: 'table.cell:' + HAND, when: now => !myCard(now), name: SAYS.inHand},
];

/** A match with a hand: Sam fills his before the round, and waits for the player's card. `works`: what can be pressed on the table besides. */
export const handMatch = (says: Parameters<typeof match>[0] & Readonly<Record<'say' | 'next' | 'put' | 'won' | 'lost', string>>, works: (now: State) => readonly string[] = CHOOSING): Omit<Step, 'id'> => ({
  on: 'table', ...inThree, deck: [], say: says.say, next: says.next, remarks: match(says).remarks,
  light: [
    {at: 'table.again', there: true}, choosing(says.put)[0], {at: playButton, when: now => !!buttonOf(now.game, ME) && inHand(now) < FULL && !myCard(now)}, choosing(says.put)[1], {at: 'table.cell:' + HIS_HAND, look: true},
  ],
  works: now => [...PLACING, 'table.result', playButton(now), ...works(now)],
  samPlays: now => now.table.ended || hisCard(now) ? null : drawsCard(now),
  samMoves: now => now.table.ended || !myCard(now) || hisCard(now) || !inHis(now) ? null : {from: HIS_HAND, to: HIS},
  asides: [{when: wins(ME), say: says.won, mood: 'wow'}, {when: wins(SAM), say: says.lost, mood: 'laugh'}],
});

const HIGH_CARD = SAYS.about.game;
const wordsOf = (game: any, id: string) => String(wayIn(game, id)?.description ?? '').trim();
const inBoom = {in: BOOM.id};

/** Chapter 7, Only luck is boring: other ways to play the same game. First a small one (twins explode), then one where the player decides. */
export const LUCK: Chapter = {
  key: 'luck',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.boom}, {from: 'question', name: SAYS.parts.hand}, {from: 'draw', name: SAYS.parts.rules}, {from: 'start-hand', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {
      id: 'features', on: 'features', go: SAYS.features.go, gives: ['features.feature:variants'], tells: SAYS.features.tells, say: SAYS.features.say,
      done: now => list(now.game.modules).includes('variants') || list(now.game.variants).length > 0, light: [{at: 'features.switch:variants'}], rest: 500,
    },
    {id: 'add', on: 'rules', go: SAYS.add.go, gives: ['variants.add'], ...newWay(BOOM, SAYS.add)},
    {id: 'ways', on: 'rules', ...inBoom, gives: ['variants.open'], tells: SAYS.ways},
    {
      id: 'boom', on: 'rules', ...inBoom, talk: SAYS.boom.talk, gives: ['piece:setVariable', 'piece:setVariable.variable', 'piece:setVariable.value', 'piece:setVariable.players'], say: SAYS.boom.say,
      task: {
        goesOn: asBuilt, lines: SAYS.boom.lines, good: SAYS.boom.good,
        check: now => checkRule(now, BOOM_RULE, {when: 0, 'back-mine': 0, 'back-his': 0, ...BOOMS}),
        name: {
          ...NAMING, ask: SAYS.boom.name,
          has: game => twinsAt(game).step?.rule.description === SAYS.boom.note,
          fields: now => [{type: 'rules.name:' + twinsAt(now.draft).at, text: SAYS.boom.note}],
        },
      },
      keeps: now => !!boomRule(now.game),
    },
    {
      id: 'about', on: 'rules', ...inBoom, gives: ['variants.this'], say: SAYS.about.say,
      done: now => now.game.baseName === HIGH_CARD && !!wordsOf(now.game, BOOM.id),
      fill: {label: SAYS.about.fill, say: SAYS.about.ask, without: 'variants.this', fields: [{type: 'variants.game-name', text: HIGH_CARD}, {type: 'variants.about', text: SAYS.about.what}]},
      light: [{at: ['variants.game-name', 'variants.about'], look: true}],
    },

    // (two points for the player, and then twins)
    {...begins('start', 'question', SAYS.start, ['K♣ 5♦', '9♠ 3♥', '7♦ 7♣', 'J♥ 6♠', '4♠ 10♣']), ...inBoom, gives: ['lobby.variant'], tells: SAYS.start.tells},
    {
      id: 'twins', on: 'table', ...inBoom, say: SAYS.twins.say, light: [{at: playButton}], works: PLACING, ...match(SAYS.twins),
      done: now => boomed(now, now) || now.table.ended, rest: 1300,
    },
    {
      id: 'bang', on: 'table', ...inBoom, say: SAYS.bang.say, next: SAYS.bang.next, mood: 'wow', light: [{at: 'table.again', there: true}, {at: playButton}], works: [...PLACING, 'table.result'], ...match(SAYS.bang),
      // (the twins that exploded were in the game he came with, if it wasn't over already)
      asides: [
        {when: (now, before) => now.table.ended && before.table.ended && now.table.game === before.table.game, say: SAYS.bang.over},
        {when: wins(ME), say: SAYS.bang.won, mood: 'wow'}, {when: wins(SAM), say: SAYS.bang.lost, mood: 'laugh'},
        {when: (now, before) => now.table.game !== before.table.game, say: SAYS.bang.again, mood: 'laugh'},
      ],
    },

    {id: 'question', on: 'any', say: SAYS.question.say, choices: SAYS.question.choices, mood: 'think'},
    {id: 'three', on: 'board', go: SAYS.three.go, way: SAYS.three.way, elsewhere: SAYS.three.elsewhere, talk: SAYS.three.talk, ...newWay(THREE_CARDS, SAYS.three)},
    {
      id: 'hands', on: 'board', ...inThree, say: SAYS.hands.say, task: {lines: SAYS.hands.lines, good: SAYS.hands.good, check: checkHands, notes: bothColours(HANDS)},
      keeps: now => !checkHands({...now, draft: now.game}).length,
    },
    {
      id: 'fan', on: 'board', ...inThree, gives: ['board.tool:Card layout', 'board.layout', 'board.take'], tells: SAYS.fan.tells, say: SAYS.fan.say,
      task: {cells: HANDS.map(it => it.cell), lines: SAYS.fan.lines, good: SAYS.fan.good, check: checkFan},
      keeps: now => !checkFan({...now, draft: now.game}).length,
    },

    {
      id: 'draw', on: 'buttons', ...inThree, go: SAYS.draw.go, way: SAYS.draw.way, talk: SAYS.draw.talk, say: SAYS.draw.say, works: now => HANDS.flatMap(({player}) => usableOf(player)(now)),
      task: {
        lines: SAYS.draw.lines, good: SAYS.draw.good, check: checkDraw,
        name: {
          ...NAMING, ask: SAYS.draw.name,
          has: game => buttonOf(game, ME)?.name === SAYS.draw.mine && buttonOf(game, SAM)?.name === SAYS.draw.his,
          fields: now => HANDS.flatMap(({player}) => {
            const row = rowOf(now.draft, player);
            return [{type: 'buttons.name:' + row, text: player === ME ? SAYS.draw.mine : SAYS.draw.his}, {type: 'buttons.description:' + row, text: SAYS.draw.about[player]}];
          }),
        },
      },
      keeps: now => HANDS.every(({player}) => isDrawRight(now.game, player)), until: 'deals/hello',
    },
    {
      id: 'moves', on: 'rules', ...inThree, go: SAYS.moves.go, way: SAYS.moves.go, say: SAYS.moves.say, works: landsIn,
      task: {
        lines: SAYS.moves.lines, good: SAYS.moves.good, check: checkMoves,
        name: {
          ...NAMING, ask: SAYS.moves.name,
          has: game => HANDS.every(({player}) => game.rules[ruleOf(game, player)]?.description === (player === ME ? SAYS.draw.mine : SAYS.draw.his)),
          fields: now => HANDS.map(({player}) => ({type: 'rules.name:/' + ruleOf(now.draft, player), text: player === ME ? SAYS.draw.mine : SAYS.draw.his})),
        },
      },
      keeps: now => HANDS.every(({player}) => list(now.game.rules).some(rule => doesMove(rule, DRAWS[player], now.game))), until: 'deals/hello',
    },
    {
      id: 'words', on: 'about', ...inThree, go: SAYS.words.go, way: SAYS.words.go, say: SAYS.words.say,
      done: now => !!wordsOf(now.game, THREE_CARDS.id) && /three cards/i.test(now.game.description ?? '') && /three cards/i.test(now.game.howToPlay ?? ''),
      fill: {
        label: SAYS.words.fill, say: SAYS.words.ask, without: 'variants.this',
        fields: [{type: 'variants.about', text: SAYS.words.about}, {type: 'about.what', text: SAYS.words.what}, {type: 'about.how', text: SAYS.words.how}],
      },
      light: [{at: ['variants.about', 'about.what', 'about.how'], look: true}],
    },

    // (Sam holds a king and plays his 2)
    {...begins('start-hand', 'end', SAYS.startHand, ['4♦ Q♠ 9♥ K♣ 2♠ 7♦']), ...inThree, tells: SAYS.startHand.tells},
    takesThree('take', 'why', SAYS.take),
    samTakesThree('sam-takes', 'why', SAYS.samTakes.say),
    {
      id: 'choose', on: 'table', ...inThree, redo: 'why', say: SAYS.choose.say, again: SAYS.choose.again, done: now => myCard(now) || wentOn(now, now), works: CHOOSING, rest: 700,
      light: choosing(SAYS.choose.put),
    },
    {
      id: 'sam-chooses', on: 'table', ...inThree, redo: 'why', say: SAYS.samChooses.say, again: AGAIN.sam, mood: 'think', done: now => hisCard(now) || wentOn(now, now), light: lookAt(HIS_HAND), rest: 1500,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS, card: '2♠'},
    },
    {
      id: 'why', on: 'table', ...inThree, say: SAYS.why.same, next: SAYS.why.next, mood: 'sad', light: lookAt(HIS_HAND),
      asides: [{when: now => scoreOf(now, ME) > 0, say: SAYS.why.say, mood: 'sad'}, {when: now => scoreOf(now, SAM) > 0, say: SAYS.why.his, mood: 'laugh'}],
    },
    {id: 'real', ...handMatch(SAYS.real)},
  ],
};
