import {Chapter, Check, Finding, LOOKS, ME, SAM, State} from '../chapter';
import {AGAIN, NAMING, ONE as SAYS} from '../sam-says';
import {buttonOf, DECK, HIS, list, MINE, onlySeenBy, PLAY, playButton, seenBy} from './high-card';
import {checkMove, doesMove, MoveWish} from './rule-check';

const players = (now: State) => list(now.game.players).length;
const cards = (now: State) => list(now.game.startingDeck).length;
const wide = (now: State) => now.game.width, high = (now: State) => now.game.height;
const SEEN = 'board.tool:Who sees it';
/** Where the deck starts before the player says where. */
const MIDDLE = 4;
const themes = LOOKS.map(look => 'bar.theme:' + look);
/** The player tried a look in this step. */
const tried: Check = now => themes.some(theme => now.pressed(theme));

/** The player's rule: his button brings the top card of the deck to his place. */
export const MY_MOVE: MoveWish = {
  button: game => buttonOf(game, ME), from: DECK, to: MINE,
  otherButton: SAYS.rule.otherButton, lands: SAYS.rule.lands,
};

/** From Position or To Position, in the first rule. */
const asksForCell: Check = now => list(now.draft.rules).some(rule => list(rule.actions).some(step => list(step.parameters).some(it => [1, 2].includes(it.id))));

/** What isn't right yet with the deck: where it starts, and who can look into it. */
export function checkDeck(now: State): Finding[] {
  const at = Number(now.draft.startingPosition ?? DECK), who = seenBy(now.draft, DECK), {place, seen} = SAYS.deck, found: Finding[] = [];
  if (at !== DECK) found.push({
    key: 'place:' + at, line: 0, hint: place.here, say: at === MINE ? place.mine : at === HIS ? place.his : at === MIDDLE ? place.middle : place.other.replace('{cell}', '' + at),
    light: [{at: 'board.deck-here:' + DECK, there: true, say: place.here}, {at: 'board.tool:Pick', hold: true, say: place.tool}, {at: 'board.cell:' + DECK, say: place.cell}],
  });
  if (who !== 'nobody') found.push({
    key: 'seen:' + who, line: 1, hint: seen.who, say: onlySeenBy(now.draft, DECK, ME) ? seen.mine : onlySeenBy(now.draft, DECK, SAM) ? seen.his : seen.everyone,
    light: [{at: SEEN, hold: true, say: seen.tool}, {at: 'board.seen:No Players', hold: true, say: seen.who}, {at: 'board.cell:' + DECK, say: seen.cell}],
  });
  return found;
}

/** Paints who sees a cell: the tool, the colour, the cell. */
const paint = (id: string, say: { say: string, cell: string }, colour: string, cell: number, done: (now: State) => boolean, until?: string) => ({
  id, on: 'board', say: say.say, done, until,
  light: [{at: SEEN, hold: true}, {at: 'board.seen:' + colour, hold: true}, {at: 'board.cell:' + cell, say: say.cell}],
});

/** Chapter 1, A table for two: a seat for Sam, the board, the cards, a button of the player's own and what it does. */
export const ONE: Chapter = {
  key: 'two',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.table}, {from: 'cards', name: SAYS.parts.cards}, {from: 'button', name: SAYS.parts.button}, {from: 'sit', name: SAYS.parts.first}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello, asksName: true},
    {
      id: 'theme', on: 'any', say: SAYS.theme.say, next: SAYS.theme.next,
      light: [
        {at: themes, there: true, say: SAYS.theme.pick},
        {at: 'bar.look', when: now => !tried(now, now)},
        {at: 'bar.look', look: true},
      ],
      asides: LOOKS.map(look => ({when: (now, before) => tried(now, before) && now.theme === look, say: `${SAYS.theme.looks[look]} ${SAYS.theme.more}`, mood: 'laugh' as const})),
    },
    {id: 'only-you', on: 'any', say: SAYS.theme.yours, next: SAYS.theme.go, light: [{at: 'bar.look', look: true}]},
    {id: 'today', on: 'any', talk: SAYS.today},

    {id: 'players', on: 'players', gives: ['players.role', 'players.add', 'players.remove'], tells: SAYS.players.tells},
    {
      id: 'add-me', on: 'players', say: SAYS.addMe.say, apply: SAYS.addMe.apply,
      done: now => players(now) === 2,
      light: [{at: 'players.add'}],
      asides: [{when: now => players({...now, game: now.draft}) > 2, say: SAYS.addMe.many, mood: 'wow', light: [{at: 'players.remove'}]}],
    },

    {
      id: 'size', on: 'board', go: SAYS.size.go, talk: SAYS.size.talk, gives: ['menu:board', 'board.size', 'board.fewer-columns', 'board.more-columns', 'board.fewer-rows', 'board.more-rows'],
      say: SAYS.size.say,
      done: now => wide(now) === 3 && high(now) === 3,
      light: [{at: now => [...(wide(now) > 3 ? ['board.fewer-columns'] : []), ...(high(now) > 3 ? ['board.fewer-rows'] : [])]}],
      asides: [
        {
          when: now => wide(now) < 3 || high(now) < 3, say: SAYS.size.small, mood: 'wow',
          light: [{at: now => [...(wide(now) < 3 ? ['board.more-columns'] : []), ...(high(now) < 3 ? ['board.more-rows'] : [])]}],
        },
        {when: now => wide(now) < 9 || high(now) < 5, say: SAYS.size.smaller},
      ],
      // (too small for a joke, but never so small that the cell of the deck is gone)
      works: now => ['board.more-columns', 'board.more-rows', ...(wide(now) > 2 ? ['board.fewer-columns'] : []), ...(high(now) > 2 ? ['board.fewer-rows'] : [])],
    },
    {id: 'secrets', on: 'board', talk: SAYS.secrets, gives: [SEEN, 'board.seen']},
    paint('mine', SAYS.mine, 'Player 1', MINE, now => onlySeenBy(now.game, MINE, ME), 'joins/open'),
    paint('his', SAYS.his, 'Player 2', HIS, now => onlySeenBy(now.game, HIS, SAM), 'joins/open'),

    {
      id: 'cards', on: 'deck', go: SAYS.cards.go, talk: SAYS.cards.talk, gives: ['menu:deck', 'deck.decks'], say: SAYS.cards.say,
      done: now => cards(now) === 52,
      light: [
        {at: 'decks.sure', there: true},
        {at: 'decks.use:Standard 52', there: true, say: SAYS.cards.use},
        {at: 'deck.decks'},
      ],
      asides: [{when: now => cards(now) > 0, say: SAYS.cards.some, mood: 'think'}],
      works: ['decks.use'],
      rest: 1200,
    },
    {
      id: 'deck', on: 'board', go: SAYS.deck.go, talk: SAYS.deck.talk, say: SAYS.deck.say, gives: ['board.tool:Pick', 'board.picked', 'board.deck-here'],
      task: {lines: SAYS.deck.lines, good: SAYS.deck.good, check: checkDeck},
      keeps: now => !checkDeck({...now, draft: now.game}).length,
    },

    {
      id: 'button', on: 'buttons', go: SAYS.button.go, talk: SAYS.button.talk, tells: SAYS.fields.tells,
      gives: ['menu:buttons', 'buttons.name', 'buttons.description', 'buttons.visible-to', 'buttons.add'],
      say: SAYS.fields.say, apply: SAYS.fields.apply,
      done: now => !!buttonOf(now.game, ME)?.name?.trim(),
      fill: {
        label: SAYS.fields.fill,
        when: now => !buttonOf(now.draft, ME)?.name?.trim(),
        fields: now => {
          const row = Math.max(0, list(now.draft.manualTriggers).indexOf(buttonOf(now.draft, ME)));
          return [
            {type: 'buttons.name:' + row, text: PLAY},
            {type: 'buttons.description:' + row, text: SAYS.fields.description},
            {pick: 'buttons.visible-to:' + row, options: ['Player 1']},
          ];
        },
      },
    },

    {
      id: 'rule', on: 'rules', go: SAYS.rule.go, talk: SAYS.rule.talk, say: SAYS.rule.say,
      gives: ['menu:rules', 'rules.add', 'rules.name', 'rules.add-when', 'rules.add-do', 'rules.trigger', 'rules.step', 'rules.setting', 'rules.value',
        'rules.remove-step', 'rules.delete', 'piece:gameStart', 'piece:moveCard', 'piece:moveCard.fromPosition', 'piece:moveCard.toPosition', 'piece:shuffleDeck'],
      later: [{gives: ['rules.pick-cell'], when: asksForCell, say: SAYS.rule.grid}],
      task: {
        lines: SAYS.rule.lines, good: SAYS.rule.good,
        check: now => checkMove(now, MY_MOVE),
        name: {
          ...NAMING, ask: SAYS.rule.name,
          has: game => !!list(game.rules).find(rule => doesMove(rule, MY_MOVE, game))?.description?.trim(),
          fields: now => [{type: `rules.name:/${list(now.draft.rules).findIndex(rule => doesMove(rule, MY_MOVE, now.draft))}`, text: PLAY}],
        },
      },
      keeps: now => list(now.game.rules).some(rule => doesMove(rule, MY_MOVE, now.game)),
      rest: 1000,
    },

    {
      id: 'sit', on: 'lobby', go: SAYS.sit.go, gives: ['builder.save'], redo: 'end', say: SAYS.sit.say, again: AGAIN.sit, first: AGAIN.seat,
      done: now => now.table.seat === ME,
      light: [{at: 'lobby.sit:' + ME}],
    },
    {
      id: 'start', on: 'lobby', redo: 'end', say: SAYS.start.say, again: SAYS.start.again, mood: 'sad',
      done: now => now.table.started,
      light: [{at: 'lobby.start-anyway'}],
    },
    {
      id: 'first-card', on: 'table', redo: 'end', say: SAYS.first.say, again: SAYS.first.again, mood: 'laugh',
      done: now => now.table.cards(MINE) > 0,
      light: [{at: playButton}],
      rest: 1500,
    },
    {
      id: 'look', on: 'table', say: SAYS.look.say, next: SAYS.look.next, mood: 'wow',
      light: [{at: 'table.cell:' + MINE, look: true}],
      asides: [{when: now => !!now.table.top(MINE)?.name.startsWith('Ace '), say: SAYS.look.ace, mood: 'laugh'}],
    },
  ],
};
