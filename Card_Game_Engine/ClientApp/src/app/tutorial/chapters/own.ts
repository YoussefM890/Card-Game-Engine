import {defaultScoreVariable} from '../../create-game/namespace/classes/variable';
import {Chapter, Check, Idea, Light, Remark, State} from '../chapter';
import {OWN as SAYS} from '../sam-says';
import {dealt} from './deals';
import {list} from './high-card';
import {isWinRule, SCORE, variables} from './points';
import {cardValues} from './power';

/** v0.63: one game, without other ways to play it and without a name: what the player begins his own game with. The empty table is what "Create a new game" begins with. */
export function asOwn({variants, variantsLabel, baseName, ...game}: any): any {
  if (!list(game.startingDeck).length) return {...game, name: '', startingPosition: 0, modules: null, variables: [defaultScoreVariable()]};
  return {...game, name: '', modules: list(game.modules).filter(it => it !== 'variants')};
}

const rules = (game: any) => list(game.rules), lines = (game: any) => list(game.permissions?.entries), text = (value: unknown) => String(value ?? '').trim();
const isNamed: Check = now => !!text(now.game.name);
const cellsOf = (game: any) => Number(game.width) * Number(game.height);
const atTable = ({page}: State) => page === 'table';
/** Something can be done in it, and something happens. */
const isEmpty = (game: any) => !list(game.startingDeck).length || !rules(game).length && !list(game.manualTriggers).length && !lines(game).length;

const more = (of: (game: any) => number): Check => (now, last) => of(now.game) > of(last.game);
const other = (of: (game: any) => unknown): Check => (now, last) => now.game !== last.game && JSON.stringify(of(now.game)) !== JSON.stringify(of(last.game));
/** What he sees, the rarest last: of what comes at once he says one thing. Each line once: nobody hears "Ooh, pretty!" at every color he tries. */
const SEES: readonly Remark[] = ([
  ['feature', more(game => list(game.modules).length)], ['look', other(game => [game.appearance, game.cardShows])], ['deck', other(game => list(game.startingDeck).length)], ['board', more(cellsOf)],
  ['fewer', (now, last) => rules(now.game).length < rules(last.game).length], ['rule', more(game => rules(game).length)], ['variable', more(game => variables(game).length)], ['chair', more(game => list(game.players).length)],
  ['button', more(game => list(game.manualTriggers).length)], ['permission', more(game => lines(game).length)], ['timer', more(game => list(game.timers).length)],
] as const).map(([key, when]) => ({when, say: SAYS.sees[key], mood: 'wow', once: true}));

const IDEAS = SAYS.ideas, built = (game: any) => !isEmpty(game);
const idea = (at: string, say: string, when?: (game: any) => boolean): Idea => ({at, say, when});
const has = (name: string) => (game: any) => variables(game).some(it => it.name === name);
/** For a game that is empty first what it needs, one after the other; then what he could do with what is there. */
const ALL_IDEAS: readonly Idea[] = [
  idea('menu:board', IDEAS.board, game => !built(game)), idea('menu:deck', IDEAS.deck, game => !list(game.startingDeck).length), idea('menu:players', IDEAS.seats, game => list(game.players).length < 2),
  idea('menu:buttons', IDEAS.act, game => !list(game.manualTriggers).length && !lines(game).length), idea('menu:rules', IDEAS.rule, game => !rules(game).length),
  idea('menu:deck', IDEAS.power, game => cardValues(game).length > 0), idea('menu:rules', IDEAS.longer, game => rules(game).some(isWinRule)), idea('menu:look', IDEAS.look), idea('menu:rules', IDEAS.hands, game => !!dealt(game)),
  idea('menu:variables', IDEAS.secret, has(SCORE.name)), idea('menu:features', IDEAS.more), idea('menu:rules', IDEAS.small, game => rules(game).some(isWinRule)), idea('menu:deck', IDEAS.cards, built),
  idea('bar.guide', IDEAS.guide), idea('builder.checks', IDEAS.checks, built), idea('menu:about', IDEAS.how, built),
];

/** In the lobby: the quickest way to a game. */
const TO_START: readonly Light[] = [{at: 'table.bots', there: true}, {at: 'lobby.fill', there: true}, {at: 'table.start', there: true, say: SAYS.seats.all}];
const isAlone: Check = now => atTable(now) && !now.table.started && list(now.game.players).length < 2;

/** His own game: nobody checks it, and nothing is hidden, held back or put back. So every step is anywhere, and is over when he says so. */
export const OWN: Chapter = {
  key: 'own',
  own: true,
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.begin}, {from: 'build', name: SAYS.parts.build}, {from: 'play', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello, mood: 'wow'},
    {id: 'start', on: 'any', say: SAYS.start.say, choices: SAYS.start.choices, mood: 'think'},
    {
      id: 'name', on: 'any', say: SAYS.name.say, next: SAYS.name.next, light: [{at: 'builder.name', there: true}, {at: 'bar.build', there: true, say: SAYS.name.builder}].map(it => ({...it, when: now => !isNamed(now, now)})),
      asides: [{when: isNamed, say: SAYS.name.named, mood: 'laugh'}],
    },
    {id: 'build', on: 'any', say: SAYS.build.say, next: SAYS.build.next, ideas: ALL_IDEAS, remarks: SEES, asides: [{when: atTable, say: SAYS.build.table}]},
    {
      id: 'play', on: 'any', say: SAYS.play.say, light: [{at: 'builder.save', there: true}, {at: 'bar.build', there: true}], done: now => atTable(now) && !now.table.old, rest: 500,
    },
    {
      id: 'seats', on: 'any', say: SAYS.seats.say, done: now => now.table.started, light: [...TO_START, {at: 'bar.play', there: true, say: SAYS.seats.back}],
      asides: [{when: now => !atTable(now) && now.table.old, say: SAYS.match.builder, light: [{at: 'builder.save', there: true}]}, {when: isAlone, say: SAYS.seats.alone, light: TO_START}],
    },
    {
      id: 'match', on: 'any', say: SAYS.match.say, next: SAYS.match.next, mood: 'laugh',
      asides: [
        {when: now => !atTable(now), say: SAYS.match.builder, light: [{at: 'builder.save', there: true, when: now => now.table.old}]},
        {when: isAlone, say: SAYS.seats.alone, light: TO_START},
        {when: ({table}) => !table.started, say: SAYS.seats.say, light: TO_START},
        {when: ({table}) => table.ended && table.seat !== null && table.won.includes(table.seat), say: SAYS.match.won, mood: 'wow'},
        {when: ({table}) => table.ended && table.won.length > 0, say: SAYS.match.lost, mood: 'laugh'},
        {when: ({table}) => table.ended, say: SAYS.match.over},
      ],
    },
  ],
};
