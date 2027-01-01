import {Chapter, ME, SAM, State} from '../chapter';
import {AGAIN, NAMING, TWICE as SAYS} from '../sam-says';
import {asCard} from '../walk';
import {begins} from './cheating';
import {FACE_DOWN} from './face-down';
import {PLACING, scoreOf} from './first-to-three';
import {HAND, HIS_HAND} from './hand';
import {HIS, hisCard, list, lookAt, MINE, myCard} from './high-card';
import {CHOOSING, choosing, handMatch, inHand, inThree, samTakesThree, takesThree, wentOn} from './luck';
import {checkLine, keepsMine, lineOf, linesOf, mayBoth, mayMove} from './permissions';

const YOURS = {effect: 0, players: 0, moving: 1, cells: 1, when: 2}, SAMS = {effect: 0, players: 0, moving: 1, cells: 1, when: 2};
const BOTH = [ME, SAM];
const isClosed = (game: any) => !!game.permissions?.denyByDefault;
/** What a card says when it may not move, and the note beside it: what is not written yet. */
const unwritten = (game: any) => BOTH.flatMap(player => {
  const at = lineOf(game, player), line = linesOf(game)[at];
  return line ? [...line.reason?.trim() ? [] : [{type: 'permissions.reason:' + at, text: SAYS.his.reason[player]}], ...line.description?.trim() ? [] : [{type: 'permissions.note:' + at, text: SAYS.his.note[player]}]] : [];
});

const reasonOf = (game: any, player: number): string => linesOf(game)[lineOf(game, player)]?.reason?.trim() ?? '';
/** He tried a card that may not be played: it says why (or, without words, he pressed his hand). */
const tried = (now: State) => now.table.refused(ME) || !reasonOf(now.game, ME) && now.pressed('table.card:' + HAND);
const chosen = (now: State) => myCard(now) || wentOn(now, now), hisPlayed = (now: State) => hisCard(now) || wentOn(now, now);
/** (Whoever has the door already, and no line for himself, can't play here.) */
const mayNot = (now: State) => inHand(now) > 0 && !myCard(now) && !mayMove(now.game, ME, HAND, MINE, now.table.cards);
/** The cards of the match, and the player's own place: what he may not do there, the game itself tells him. */
const TRYING = (now: State) => now.table.ended ? [] : ['table.cell:' + HAND, 'table.cell:' + MINE];

/** The player's three cards, and Sam's: he has one for each of them that is just a little higher. */
const HANDS_DEALT = '10♥ 4♣ 8♠ J♦ 5♦ 9♣';
/** He saw the player's card: the smallest of his own that beats it, if that one is still in his hand. */
const justEnough = (now: State) => {
  const lies = Number(now.table.top(MINE)?.name.replace(/ of .*/, '')), his = HANDS_DEALT.split(' ').slice(3).map(card => ({card, rank: asCard(card).value}));
  return his.filter(it => it.rank > lies).sort((a, b) => a.rank - b.rank)[0]?.card;
};

/** Chapter 8, Sam plays twice: he plays before his turn, and two cards at once. So the player writes down who may move what, and when. */
export const SAM_TWICE: Chapter = {
  key: 'twice',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.trick}, {from: 'idea', name: SAYS.parts.yours}, {from: 'his', name: SAYS.parts.his}, {from: 'start-lines', name: SAYS.parts.play}, {from: 'unfair', name: SAYS.parts.down}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    // (a small card for Sam, and then his king on top of it)
    {...begins('start', 'why', SAYS.start, ['9♦ 5♣ 7♥ 3♠ K♥ 6♣']), ...inThree, elsewhere: SAYS.start.elsewhere},
    takesThree('take', 'why', SAYS.take),
    samTakesThree('sam-takes', 'why', SAYS.samTakes),
    {
      id: 'first', on: 'table', ...inThree, redo: 'why', say: SAYS.first, again: AGAIN.sam, mood: 'laugh', done: hisPlayed, light: lookAt(HIS_HAND), rest: 1500,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS, card: '3♠'},
    },
    {
      id: 'two', on: 'table', ...inThree, redo: 'why', say: SAYS.two, again: AGAIN.sam, mood: 'laugh', done: now => now.table.cards(HIS) > 1 || wentOn(now, now), light: lookAt(HIS), rest: 1500,
      samMoves: now => now.table.cards(HIS) > 1 ? null : {from: HIS_HAND, to: HIS, card: 'K♥'},
    },
    {id: 'you', on: 'table', ...inThree, redo: 'why', say: SAYS.you.say, again: SAYS.you.again, done: now => chosen(now) || mayNot(now), works: CHOOSING, light: choosing(SAYS.you.put), rest: 1800},
    {id: 'why', on: 'any', say: SAYS.why.say, choices: SAYS.why.choices, mood: 'think'},

    {id: 'idea', on: 'any', talk: SAYS.idea},
    {
      id: 'features', on: 'features', ...inThree, go: SAYS.features.go, gives: ['features.feature:permissions'], tells: SAYS.features.tells, say: SAYS.features.say,
      done: now => list(now.game.modules).includes('permissions'), light: [{at: 'features.switch:permissions'}], rest: 500,
    },
    {
      id: 'closed', on: 'permissions', ...inThree, go: SAYS.closed.go, gives: ['menu:permissions', 'permissions.default'], tells: SAYS.closed.tells, say: SAYS.closed.say, again: SAYS.closed.again,
      done: now => isClosed(now.game), unapplied: true, redo: 'yours', light: [{at: 'permissions.deny'}], rest: 500,
    },
    {
      id: 'add-line', on: 'permissions', ...inThree, gives: ['permissions.add'], say: SAYS.addLine.say, again: SAYS.addLine.again,
      done: now => linesOf(now.game).length > 0, unapplied: true, redo: 'yours', light: [{at: 'permissions.add'}],
    },
    {
      id: 'yours', on: 'permissions', ...inThree, gives: ['permissions.effect', 'permissions.players', 'permissions.moving', 'permissions.cells', 'permissions.when'], tells: SAYS.yours.tells, say: SAYS.yours.say,
      later: [{gives: ['permissions.delete'], when: now => linesOf(now.draft).length > 1, say: SAYS.yours.two}],
      task: {lines: SAYS.yours.lines, good: SAYS.yours.good, check: now => checkLine(now, ME, YOURS)},
      keeps: now => keepsMine(now.game),
    },
    {
      id: 'his', on: 'permissions', ...inThree, talk: SAYS.his.talk, gives: ['permissions.copy'], tells: [{at: now => 'permissions.copy:' + Math.max(0, lineOf(now.draft, ME)), say: SAYS.his.copy}], say: SAYS.his.say,
      later: [{gives: ['permissions.reason', 'permissions.note'], when: now => linesOf(now.draft).length > 1, say: SAYS.his.extra}],
      task: {
        lines: SAYS.his.lines, good: SAYS.his.good, check: now => checkLine(now, SAM, SAMS),
        name: {...NAMING, ask: SAYS.his.name, has: game => mayBoth(game) && !unwritten(game).length, fields: now => unwritten(now.draft)},
      },
      keeps: now => mayBoth(now.game),
    },

    {...begins('start-lines', 'whose', SAYS.startLines, [HANDS_DEALT]), ...inThree},
    takesThree('take-again', 'whose', SAYS.takeAgain),
    samTakesThree('sam-takes-again', 'whose', SAYS.samTakesAgain),
    {
      id: 'tries', on: 'table', ...inThree, say: SAYS.tries, mood: 'laugh', done: now => now.table.refused(SAM) || hisPlayed(now), light: lookAt(HIS_HAND), rest: 900,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS, refused: reasonOf(now.game, SAM)},
    },
    {
      id: 'you-first', on: 'table', ...inThree, redo: 'whose', say: SAYS.youFirst.say, again: SAYS.youFirst.again, mood: 'wow', done: chosen, works: CHOOSING, light: choosing(SAYS.youFirst.put), rest: 700,
      asides: [{when: hisCard, say: SAYS.youFirst.other}],
    },
    {
      id: 'second', on: 'table', ...inThree, say: SAYS.second, mood: 'laugh', done: now => tried(now) || now.table.cards(MINE) > 1 || hisPlayed(now), rest: 2300,
      // (one of his cards: between two of them there is only the table)
      light: [{at: 'table.card:' + HAND, name: choosing('')[1].name}], works: ['table.cell:' + HAND],
    },
    {
      id: 'his-turn', on: 'table', ...inThree, redo: 'whose', say: SAYS.hisTurn.say, again: AGAIN.sam, mood: 'laugh', done: hisPlayed, light: lookAt(HIS_HAND), rest: 1500,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS, card: justEnough(now)},
    },
    {
      id: 'whose', on: 'table', ...inThree, say: SAYS.whose.same, next: SAYS.whose.next, light: [{at: 'table.players', look: true}],
      asides: [{when: now => scoreOf(now, SAM) > 0, say: SAYS.whose.his, mood: 'laugh'}, {when: now => scoreOf(now, ME) > 0, say: SAYS.whose.mine, mood: 'wow'}],
    },

    ...FACE_DOWN,
    {id: 'real', ...handMatch(SAYS.real, TRYING)},
  ],
};
