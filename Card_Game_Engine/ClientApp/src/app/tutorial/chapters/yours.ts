import {THEMES} from '../../shared/services/theme.service';
import {Chapter, Check, ME, SAM, State, Step} from '../chapter';
import {YOURS as SAYS} from '../sam-says';
import {begins} from './cheating';
import {match, PLACING, wins} from './first-to-three';
import {playButton} from './high-card';

type Row = 'theme' | 'table' | 'cardBack';
const picked = (row: Row): Check => now => !!now.game.appearance?.[row];
const themeName = (id: string) => THEMES.find(theme => theme.id === id)?.name;
const words = (game: any) => [game.description, game.howToPlay].every(text => String(text ?? '').trim());

/** One row of the look: he picks something, whatever he likes. */
const row = (id: string, on: Row, say: { say: string, same: string, go?: string }, more: Partial<Step> = {}): Step => ({
  id, on: 'look', gives: ['look.' + id], go: say.go, say: say.say, done: picked(on), light: [{at: 'look.' + id}], rest: 200,
  // (the first one of a row stands for "as it is")
  asides: [{when: now => now.pressed('look.' + id), say: say.same}],
  // (once he has chosen, "as it was" is a choice too)
  keeps: () => true, ...more,
});
/** ... and tries others as long as he likes. */
const nice = (id: string, say: string | ((now: State) => string), next: string, asides: Step['asides'] = []): Step => ({
  id: id + '-nice', on: 'look', say: typeof say === 'string' ? say : undefined, next, mood: 'laugh', light: [{at: 'look.preview', look: true}], works: ['look.' + id], asides,
});
const perPick = (on: Row, lines: Readonly<Record<string, string>>, more: string): Step['asides'] =>
  Object.entries(lines).map(([it, say]) => ({when: now => now.game.appearance?.[on] === it, say: `${say} ${more}`, mood: 'laugh'}));

export type Line = Readonly<Record<'was' | 'is', string>>;
const how = (game: any) => String(game.howToPlay ?? '');
export const rewritten = (text: string, lines: readonly Line[]) => lines.reduce((it, {was, is}) => it.replace(was, () => is), text);
/** The words for people: what is not true any more is written new, and all the rest stays as the player has it. */
export const rewrites = (says: Readonly<Record<'say' | 'fill', string>>, ...lines: readonly Line[]): Pick<Step, 'say' | 'done' | 'fill' | 'light'> => ({
  say: says.say, done: ({game}) => rewritten(how(game), lines) === how(game), light: [{at: 'about.how', look: true}],
  fill: {label: says.fill, fields: now => [{type: 'about.how', text: rewritten(how(now.game), lines)}]},
});

/** Chapter 6, Make it yours: the look of the game for everybody at the table, and its rules in words. */
export const YOURS: Chapter = {
  key: 'yours',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.look}, {from: 'words', name: SAYS.parts.words}, {from: 'how', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    row('theme', 'theme', SAYS.theme, {gives: ['menu:look', 'look.theme', 'look.preview'], talk: SAYS.theme.talk, tells: SAYS.theme.tells}),
    nice('theme', SAYS.theme.nice, SAYS.theme.next, [{when: now => !!now.game.appearance?.theme && themeName(now.game.appearance.theme) !== now.theme, say: SAYS.theme.own, mood: 'laugh'}]),
    row('table', 'table', SAYS.table),
    nice('table', SAYS.table.more, SAYS.table.next, perPick('table', SAYS.table.nice, SAYS.table.more)),
    row('back', 'cardBack', SAYS.back),
    nice('back', SAYS.back.more, SAYS.back.next, perPick('cardBack', SAYS.back.nice, SAYS.back.more)),

    {id: 'door', on: 'lobby', go: SAYS.door.go, say: SAYS.door.say, next: SAYS.door.next, mood: 'think'},
    {
      id: 'words', on: 'about', go: SAYS.words.go, way: SAYS.words.way, talk: SAYS.words.talk, gives: ['menu:about', 'about.what', 'about.how'], tells: SAYS.words.tells, say: SAYS.words.say,
      done: now => words(now.game), fill: {label: SAYS.words.fill, when: now => !words(now.game), fields: [{type: 'about.what', text: SAYS.words.what}, {type: 'about.how', text: SAYS.words.how}]},
    },
    {id: 'seen', on: 'about', gives: ['about.preview'], say: SAYS.seen.say, next: SAYS.seen.next, mood: 'laugh', light: [{at: 'about.preview', look: true}]},

    {id: 'how', on: 'lobby', go: SAYS.how.go, gives: ['lobby.how'], say: SAYS.how.say, done: now => now.pressed('lobby.how') && now.dialog, light: [{at: 'lobby.how'}], rest: 300},
    {id: 'read', on: 'lobby', say: SAYS.read.say, done: now => !now.dialog, light: [{at: 'lobby.how-close'}], mood: 'laugh', rest: 300},
    begins('start', 'end', SAYS.start),
    {
      id: 'real', on: 'table', say: SAYS.real.say, next: SAYS.real.next, light: [{at: 'table.again', there: true}, {at: playButton}], works: [...PLACING, 'table.result'], ...match(SAYS.real),
      asides: [{when: wins(ME), say: SAYS.real.won, mood: 'wow'}, {when: wins(SAM), say: SAYS.real.lost, mood: 'laugh'}],
    },
  ],
};
