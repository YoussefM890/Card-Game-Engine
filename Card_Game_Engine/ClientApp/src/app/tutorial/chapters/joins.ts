import {Chapter, Finding, ME, SAM, State} from '../chapter';
import {AGAIN, JOINS as SAYS, NAMING} from '../sam-says';
import {
  bothSit, BOTTOM, buttonOf, buttons, DECK, EMPTY, HIS, hisCard, isFor, isUnused, list, lookAt, MINE, myCard, perspective, playButton, SAM_PLAYS, samPlays, seenBy, started, TOP,
} from './high-card';
import {MY_MOVE} from './one';
import {checkMove, doesMove, MoveWish} from './rule-check';

/** Sam's rule: his button brings the top card of the deck to his place. The player's own rule is there already. */
export const HIS_MOVE: MoveWish = {
  button: game => buttonOf(game, SAM), from: DECK, to: HIS,
  others: game => list(game.rules).filter(rule => doesMove(rule, MY_MOVE, game)).slice(0, 1),
  otherButton: SAYS.rule.otherButton, lands: SAYS.rule.lands,
};

/** Both cards lie on the table and both players see them. */
const hidden = (now: State) => [MINE, HIS].filter(cell => seenBy(now.game, cell) !== 'everyone');
const SEEN = 'board.tool:Who sees it', NOT_USED = 'board.tool:Not used';

/** What isn't right yet with the two buttons. */
function checkButton(now: State): Finding[] {
  const all = buttons(now.draft), says = SAYS.button;
  if (all.length < 2) return [{key: 'none', line: 0, ...says.none, light: [{at: 'buttons.duplicate:' + Math.max(0, all.length - 1)}]}, {key: 'none-his', line: 1, ...says.none, light: []}];
  if (all.length > 2) return [{key: 'many', line: 0, ...says.many, light: [{at: 'buttons.delete:' + (all.length - 1)}]}];
  if (all.some(b => isFor(b, SAM))) return [];
  const who = list(all.at(-1).visibleTo).map(Number), box = 'buttons.visible-to:' + (all.length - 1);
  return [{
    key: 'whose', line: 1, ...(!who.length ? says.open : who.includes(SAM) ? says.both : says.same),
    light: [
      {at: 'list.option:Player 2', there: true, of: box, when: () => !who.includes(SAM)}, {at: 'list.option:Player 1', there: true, of: box, when: () => who.includes(ME)},
      {at: box},
    ],
  }];
}

/** What isn't right yet with the cells nobody needs. */
export function checkUnused(now: State): Finding[] {
  const says = SAYS.unused, left = EMPTY.filter(cell => !isUnused(now.draft, cell));
  const lost = [{cell: MINE, key: 'mine', words: says.mine}, {cell: HIS, key: 'his', words: says.his}].filter(it => isUnused(now.draft, it.cell));
  const light = (cells: readonly number[]) => [{at: NOT_USED, hold: true, say: says.tool}, {at: cells.map(cell => 'board.cell:' + cell)}];
  return [
    ...lost.map(({cell, key, words}): Finding => ({key, line: 1, ...words, light: light([cell])})),
    ...left.length ? [{
      key: 'left', line: 0, hint: says.hint, light: light(left),
      say: left.length === EMPTY.length ? says.none : left.length === 1 ? says.one.replace('{cell}', '' + left[0]) : says.some.replace('{count}', '' + left.length),
    }] : [],
  ];
}

/** Chapter 2, Sam joins: he comes in by the link, gets a button and a rule, and the player looks at the table from his chair. */
export const JOINS: Chapter = {
  key: 'joins',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.comes}, {from: 'button', name: SAYS.parts.button}, {from: 'perspective', name: SAYS.parts.seats}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {id: 'sit', on: 'lobby', go: SAYS.sit.go, say: SAYS.sit.say, again: AGAIN.sit, first: AGAIN.seat, redo: 'end', done: now => now.table.seat !== null, light: [{at: 'lobby.sit:' + ME}]},
    {
      id: 'invite', on: 'lobby', gives: ['bar.invite'], say: SAYS.invite.say, again: SAYS.invite.again, redo: 'end', mood: 'laugh',
      done: now => !!now.table.sam, asksLink: true,
      light: [{at: 'bar.invite', once: true}],
      asides: [{when: now => now.pressed('bar.invite'), say: SAYS.invite.give}],
    },
    {
      id: 'chair', on: 'lobby', gives: ['lobby.seat-players'], say: SAYS.chair.say, again: SAYS.chair.again, redo: 'end', samComes: 'again',
      done: bothSit,
      light: [
        {at: 'list.option:Player 2', there: true, of: 'seats.who:Sam', say: SAYS.chair.seat},
        {at: 'seats.save', there: true, when: now => now.pressed('list.option:Player 2'), say: SAYS.chair.save},
        {at: 'seats.who:Sam', there: true, say: SAYS.chair.list},
        {at: 'lobby.seat-players'},
      ],
    },
    {
      id: 'start', on: 'lobby', redo: 'button', gives: ['table.side', 'table.players'], tells: SAYS.start.tells, say: SAYS.start.say, again: SAYS.start.again,
      done: started, light: [{at: 'table.start'}],
    },
    {id: 'you', on: 'table', redo: 'button', say: SAYS.you.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 1200},
    {id: 'nothing', on: 'table', say: SAYS.nothing.say, next: SAYS.nothing.next, mood: 'sad', light: lookAt(HIS)},

    {
      id: 'button', on: 'buttons', go: SAYS.button.go, way: SAYS.button.page, gives: ['buttons.duplicate', 'buttons.delete'], say: SAYS.button.say, apply: SAYS.button.apply,
      task: {
        lines: SAYS.button.lines, good: SAYS.button.good, check: checkButton,
        name: {
          ...NAMING, ask: SAYS.button.name,
          has: game => {
            const [mine, his] = [ME, SAM].map(player => buttonOf(game, player)?.name?.trim());
            return !!his && his !== mine;
          },
          fields: now => {
            const row = buttons(now.draft).indexOf(buttonOf(now.draft, SAM));
            return [{type: 'buttons.name:' + row, text: SAM_PLAYS}, {type: 'buttons.description:' + row, text: SAYS.button.description}];
          },
        },
      },
      keeps: now => !!buttonOf(now.game, SAM),
    },
    {
      id: 'rule', on: 'rules', gives: ['rules.duplicate'], tells: SAYS.rule.tells, say: SAYS.rule.say,
      task: {
        lines: SAYS.rule.lines, good: SAYS.rule.good, check: now => checkMove(now, HIS_MOVE),
        name: {
          ...NAMING, ask: SAYS.rule.name,
          has: game => {
            const [mine, his] = [MY_MOVE, HIS_MOVE].map(wish => list(game.rules).find(rule => doesMove(rule, wish, game))?.description?.trim());
            return !!his && his !== mine;
          },
          fields: now => [{type: `rules.name:/${list(now.draft.rules).findIndex(rule => doesMove(rule, HIS_MOVE, now.draft))}`, text: SAM_PLAYS}],
        },
      },
      keeps: now => list(now.game.rules).some(rule => doesMove(rule, HIS_MOVE, now.game)),
      rest: 1000,
    },

    {id: 'again', on: 'lobby', go: SAYS.again.go, redo: 'perspective', say: SAYS.again.say, again: AGAIN.start, done: started, light: [{at: 'table.start'}]},
    {id: 'you-again', on: 'table', redo: 'perspective', say: SAYS.youAgain.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 900},
    {id: 'sam', on: 'table', redo: 'perspective', say: SAYS.sam.say, again: AGAIN.sam, mood: 'laugh', done: hisCard, samPlays, light: lookAt(HIS), rest: 1500},
    {id: 'own', on: 'table', say: SAYS.own.say, next: SAYS.own.next, mood: 'laugh', light: lookAt(HIS)},
    {
      id: 'play-as', on: 'table', seat: null, gives: ['table.host', 'table.play-as'], say: SAYS.playAs.say,
      done: now => now.table.seat === SAM, light: [{at: 'table.play-as'}], rest: 1200,
    },
    {
      id: 'caught', on: 'table', caught: true, seat: SAM, say: SAYS.caught.say, next: SAYS.caught.next, mood: 'sad', light: lookAt(HIS),
      asides: [{when: now => !!now.table.top(HIS)?.name.startsWith('King'), say: SAYS.caught.king, mood: 'laugh'}],
    },
    {id: 'odd', on: 'table', seat: SAM, say: SAYS.odd.say, next: SAYS.odd.next, mood: 'sad', light: lookAt(HIS)},
    {id: 'boxes', on: 'table', seat: SAM, say: SAYS.boxes.say, next: SAYS.boxes.next, mood: 'think', light: lookAt(...EMPTY)},
    {id: 'back', on: 'table', seat: null, say: SAYS.back.say, done: now => now.table.seat === ME, light: [{at: 'table.play-as'}]},

    {
      id: 'perspective', on: 'players', go: SAYS.perspective.go, way: SAYS.perspective.page, gives: ['players.perspective'], tells: SAYS.perspective.tells, say: SAYS.perspective.say,
      apply: SAYS.perspective.apply,
      done: now => perspective(now.game, SAM) === TOP && perspective(now.game, ME) === BOTTOM,
      light: [
        {at: 'list.option:Top', there: true, of: 'players.perspective:1', when: now => perspective(now.draft, SAM) !== TOP}, {at: 'list.option:Bottom', there: true, of: 'players.perspective:0', when: now => perspective(now.draft, ME) !== BOTTOM},
        {at: 'players.perspective:1', when: now => perspective(now.draft, SAM) !== TOP}, {at: 'players.perspective:0'},
      ],
      works: ['players.perspective', 'list.option'],
      asides: [{when: now => perspective(now.draft, SAM) === TOP && perspective(now.draft, ME) !== BOTTOM, say: SAYS.perspective.mine, mood: 'wow'}],
    },
    {
      id: 'open', on: 'board', go: SAYS.open.go, say: SAYS.open.say,
      done: now => hidden(now).length === 0,
      light: [
        {at: SEEN, hold: true}, {at: 'board.seen:All Players', hold: true, say: SAYS.open.all},
        {at: now => hidden(now).map(cell => 'board.cell:' + cell), say: SAYS.open.cells},
      ],
    },
    {
      id: 'unused', on: 'board', gives: [NOT_USED], tells: SAYS.unused.tells, say: SAYS.unused.say,
      task: {lines: SAYS.unused.lines, good: SAYS.unused.good, check: checkUnused},
      keeps: now => !checkUnused({...now, draft: now.game}).length,
    },

    {id: 'last', on: 'lobby', go: SAYS.last.go, redo: 'end', say: SAYS.last.say, again: AGAIN.start, mood: 'laugh', done: started, light: [{at: 'table.start'}]},
    {id: 'you-last', on: 'table', redo: 'end', say: SAYS.youLast.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 900},
    {id: 'sam-last', on: 'table', redo: 'end', say: SAYS.samLast.say, again: AGAIN.sam, mood: 'think', done: hisCard, samPlays, light: lookAt(HIS), rest: 1200},
    {id: 'both', on: 'table', say: SAYS.both.say, next: SAYS.both.next, mood: 'laugh', light: lookAt(MINE, HIS)},
    {id: 'play-as-last', on: 'table', seat: null, say: SAYS.playAsLast.say, done: now => now.table.seat === SAM, light: [{at: 'table.play-as'}], rest: 1000},
    {id: 'better', on: 'table', seat: SAM, say: SAYS.better.say, next: SAYS.better.next, mood: 'laugh', light: lookAt(HIS)},
  ],
};
