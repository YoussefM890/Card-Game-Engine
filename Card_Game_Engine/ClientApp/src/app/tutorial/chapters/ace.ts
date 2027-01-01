import {Chapter, ME, SAM, State, Step} from '../chapter';
import {ACE as SAYS, AGAIN} from '../sam-says';
import {begins} from './cheating';
import {roundOf, scoreOf} from './first-to-three';
import {HIS, hisCard, list, lookAt, MINE, myCard, playButton, samPlays} from './high-card';
import {handMatch, inThree, samTakesThree, takesThree} from './luck';
import {rewrites} from './yours';

/** v0.63: the ace counts as 1 for the engine, below a 2. */
const ACE = 1, KING = 13;

/** What the ace counts as in this game. */
export const aceIn = (game: any): number => list(game.cardColumns?.rank?.options).find(it => it.id === ACE)?.number ?? ACE;
const isHighest = (game: any) => aceIn(game) > KING;

const {words: ACE_LINE, wordsThree: CLOCK_LINE} = SAYS;

const wentOn = (now: State) => roundOf(now) > 1;

/** One round of High Card: the player's card, then Sam's. */
const round = (redo: string, you: { id: string, say: string, again: string }, sam: { id: string, say: string }): readonly Step[] => [
  {id: you.id, on: 'table', redo, say: you.say, again: you.again, done: now => myCard(now) || wentOn(now), light: [{at: playButton}], rest: 1300},
  {id: sam.id, on: 'table', redo, say: sam.say, again: AGAIN.sam, mood: 'laugh', done: now => hisCard(now) || wentOn(now), samPlays, light: lookAt(MINE), rest: 1500},
];

/** Chapter 11, The ace lost!: what a card counts as is a number, and it is the maker of a game who says which. */
export const ACE_LOST: Chapter = {
  key: 'beats',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.lost}, {from: 'features', name: SAYS.parts.number}, {from: 'start-high', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello, mood: 'laugh'},
    {...begins('start', 'why', SAYS.start, ['2♥ A♠']), elsewhere: SAYS.start.elsewhere},
    ...round('why', {id: 'you', ...SAYS.you}, {id: 'sam', say: SAYS.sam}),
    {
      id: 'lost', on: 'table', say: SAYS.lost.same, next: SAYS.lost.next, mood: 'laugh', light: [{at: 'table.players', look: true}],
      asides: [{when: now => scoreOf(now, ME) > 0, say: SAYS.lost.say, mood: 'wow'}],
    },
    {id: 'why', on: 'any', say: SAYS.why.say, choices: SAYS.why.choices, mood: 'sad'},
    {id: 'numbers', on: 'any', talk: SAYS.numbers},

    {
      id: 'features', on: 'features', go: SAYS.features.go, gives: ['features.feature:cardValues'], tells: SAYS.features.tells, say: SAYS.features.say,
      done: now => list(now.game.modules).includes('cardValues'), light: [{at: 'features.switch:cardValues'}], rest: 500,
    },
    {
      id: 'number', on: 'deck', go: SAYS.number.go, gives: ['deck.parts', 'deck.part:cards', 'deck.part:values', 'deck.value:rank', 'deck.number'], tells: SAYS.number.tells, say: SAYS.number.say,
      done: now => isHighest(now.game), rest: 900, // (the page Deck has no Apply, and he may still be writing)
      light: [{at: 'deck.number:Ace', there: true}, {at: 'deck.open:rank', there: true, unless: 'deck.number:Ace', say: SAYS.number.open, name: SAYS.number.rank}, {at: 'deck.part:values', say: SAYS.number.part}],
      asides: [{when: now => aceIn(now.draft) === KING, say: SAYS.number.king, mood: 'think'}, {when: now => aceIn(now.draft) > ACE && aceIn(now.draft) < KING, say: SAYS.number.low, mood: 'think'}],
    },
    {id: 'words', on: 'about', go: SAYS.words.go, ...rewrites(SAYS.words, ACE_LINE)},

    {...begins('start-high', 'won', SAYS.startHigh, ['K♦ A♣'])},
    ...round('won', {id: 'you-high', ...SAYS.youHigh}, {id: 'sam-high', say: SAYS.samHigh}),
    {
      id: 'won', on: 'table', say: SAYS.won.same, next: SAYS.won.next, mood: 'laugh', light: [{at: 'table.players', look: true}],
      asides: [{when: now => scoreOf(now, SAM) > 0, say: SAYS.won.say, mood: 'laugh'}],
    },

    {id: 'words-three', on: 'about', ...inThree, go: SAYS.wordsThree.go, way: SAYS.wordsThree.go, ...rewrites(SAYS.wordsThree, ACE_LINE, CLOCK_LINE)},
    {...begins('start-three', 'real', SAYS.startThree, ['A♥ 5♣ 9♦ K♠ 7♥ 3♣']), ...inThree},
    takesThree('take', 'real', SAYS.take),
    samTakesThree('sam-takes', 'real', SAYS.samTakes),
    {id: 'real', ...handMatch(SAYS.real)},
  ],
};
