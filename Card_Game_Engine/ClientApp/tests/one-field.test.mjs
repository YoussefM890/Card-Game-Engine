// "Visible to": one field for three settings of the game file (a choice 4, players 11, teams 17). A choice stands alone, players and
// teams add up, and a file stays as it is until something is picked. Run: npm test
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readdirSync, readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const here = dirname(fileURLToPath(import.meta.url)), app = join(here, '../src/app');
const bundle = await build({
  stdin: {
    contents: `import '@angular/compiler'; export * from './_reusable-components/_namespace/one-field.ts'; export {FormBuilder} from '@angular/forms';
      export {settingsFor, meaningsIn} from './_reusable-components/_namespace/needed-options.ts'; export {getAvailableParameters} from './_reusable-components/_namespace/functions.ts';
      export {renderSentence} from './_reusable-components/_namespace/sentence.ts'; export {Action} from './_reusable-components/action/namespace/classes/action.ts';
      export {Parameter} from './_reusable-components/parameter/namespace/classes/parameter.ts';`,
    resolveDir: app, loader: 'ts',
  },
  bundle: true, write: false, format: 'esm', tsconfig: join(here, '../tsconfig.json'),
});
const {withFields, entryOf, settingsIn, picksIn, textsIn, afterClick, settingsFrom, asFormula, isWritten, putField, removeField, FormBuilder, settingsFor, meaningsIn,
  getAvailableParameters, renderSentence, Action, Parameter} = await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const field = {key: 'visibleTo', display: 'Visible to', said: 'visible to', choice: 4, lists: [11, 17], settings: [4, 11, 17]};
const CHOICES = [['2', 'All Players', 'visible to all players'], ['3', 'No Players', 'visible to no players'], ['1', 'As the cell says', 'visible as the cell says'],
  ['0', 'As before', 'visible as before'], ['4', 'The player who did it', 'visible to the player who did it'], ['5', 'Their team', 'visible to their team']];
const PLAYERS = [[-1, 'Player 1'], [-2, 'Player 2'], [-3, 'Player 3']], TEAMS = [[1, 'North South'], [2, 'EW']];
const parameter = (id, key, display, more) => Object.assign(new Parameter(id, display), {key, ...more});
const settings = byDefault => [
  parameter(4, 'visibility', `Visible to (default is ${CHOICES.find(c => c[0] === byDefault)[1]})`, {type: 1, defaultValue: byDefault, cannotBeUsedWith: [11, 17], args: CHOICES.map(([value, display, said]) => ({value, display, said}))}),
  parameter(11, 'visibleToPlayers', 'Visible to: players', {type: 5, optionSource: 'players', cannotBeUsedWith: [4], args: PLAYERS.map(([value, display]) => ({value, display}))}),
  parameter(17, 'visibleToTeams', 'Visible to: teams', {type: 5, optionSource: 'teams', cannotBeUsedWith: [4], args: TEAMS.map(([value, display]) => ({value, display}))})];
const AT = parameter(5, 'atPositions', 'At Positions', {type: 2}), TO = parameter(8, 'toPositions', 'To Positions', {type: 2});
const action = (own, byDefault, sentence, offered = () => true) => {
  const known = [own, ...settings(byDefault)];
  return Object.assign(new Action(1, 'Step', withFields(known.filter(offered), [field]), sentence, undefined, [field]), {known});
};
const change = action(AT, '2', 'Change visibility of the cards at {atPositions}: {visibleTo}'), move = action(TO, '1', 'Move to {toPositions}[, {visibleTo}]');
const entry = entryOf(change.parameters, 4);
const set = (...pairs) => pairs.map(([id, value]) => ({id, value}));

test('three settings are one entry of the list, whichever of them is set', () => {
  assert.deepEqual(change.parameters.map(p => p.display), ['At Positions', 'Visible to (default is All Players)']);
  for (const id of [4, 11, 17, '17']) assert.equal(entryOf(change.parameters, id), entry);
  assert.equal(entryOf(change.parameters, null), undefined);
  assert.deepEqual(settingsIn(change.parameters).map(p => p.id), [5, 4, 11, 17]);
  assert.deepEqual(getAvailableParameters(change.parameters, new Set([5])).map(p => p.key), ['visibleTo']);
  assert.deepEqual(getAvailableParameters(change.parameters, new Set([entry.id])).map(p => p.key), ['atPositions'], 'and it is there once');
});

test('without teams, or in a lesson that hands out players only, it has what there is', () => {
  const noTeams = action(AT, '2', '', p => p.id !== 17);
  assert.deepEqual(entryOf(noTeams.parameters, 4).parts.map(p => p.id), [4, 11]);
  assert.equal(withFields([AT], [field])[0], AT);
  assert.equal(entryOf(action(AT, '2', '', p => p.id === 5 || p.id === 11).parameters, 11).id, 11);
});

test('a choice stands alone, players and teams add up', () => {
  const click = (before, ...now) => afterClick(entry, before, now);
  assert.deepEqual(click([], '4:2'), ['4:2']);
  assert.deepEqual(click(['4:2'], '4:2', '4:3'), ['4:3'], 'another choice takes its place');
  assert.deepEqual(click(['4:2'], '4:2', '11:-1'), ['11:-1'], 'so does a player');
  assert.deepEqual(click(['11:-1'], '11:-1', '17:2'), ['11:-1', '17:2']);
  assert.deepEqual(click(['11:-1', '17:2'], '4:3', '11:-1', '17:2'), ['4:3'], 'and a choice takes them away');
  assert.deepEqual(click(['4:2']), ['4:2'], 'the choice that is clicked again stays');
  assert.deepEqual(click(['11:-1']), [], 'the last player can go');
});

test('what is picked goes into the settings of the file, and comes back from them', () => {
  for (const [picks, file] of [[['4:3'], [[4, '3']]], [['11:-1', '11:-2'], [[11, '-1,-2']]], [['17:1'], [[17, '1']]], [['11:-2', '17:1', '17:2'], [[11, '-2'], [17, '1,2']]]]) {
    assert.deepEqual(settingsFrom(entry, picks), set(...file));
    assert.deepEqual(picksIn(entry, set([5, '0'], ...file)), picks);
  }
  assert.deepEqual(settingsFrom(entry, []), set([4, '']));
  assert.deepEqual(picksIn(entry, set([5, '0'], [4, ''])), []);
  assert.deepEqual(picksIn(entry, set([4, '3'], [11, '-1'])), ['11:-1'], 'a file with both: the players count, as in play');
});

test('names and teams among the players are read as what they mean', () => {
  assert.deepEqual(picksIn(entry, set([11, 'Player_2, EW'])), ['11:-2', '17:2']);
  assert.deepEqual(picksIn(entry, set([11, '-1, game.Dealer'])), ['11:-1', '11:game.Dealer']);
  assert.deepEqual(textsIn(entry, set([11, '-1, game.Dealer'])), ['11:game.Dealer']);
  assert.deepEqual(settingsFrom(entry, ['11:-1', '11:game.Dealer']), set([11, '-1,game.Dealer']));
});

test('a formula shows as one, letter by letter; picks become their names', () => {
  assert.equal(isWritten(entry, set([11, 'game.Dealer'])), true);
  for (const file of [[[4, '3']], [[11, '-1']], [[17, '1']], [[4, '']], [[11, 'game.Dealer'], [17, '1']]]) assert.equal(isWritten(entry, set(...file)), false);
  assert.equal(asFormula(entry, set([11, 'game.Dealer ,'])), 'game.Dealer ,', 'somebody is typing');
  assert.equal(asFormula(entry, set([11, '-1,-2'], [17, '1'])), 'Player_1, Player_2, North_South');
  assert.equal(asFormula(entry, set([4, '3'])), '');
});

test('in the step they change as one, and the row keeps its box', () => {
  const fb = new FormBuilder(), form = fb.array([]);
  for (const s of set([5, '0'], [4, '3'], [23, 'this.Rank = 2'])) form.push(fb.group({id: [s.id], value: [s.value]}));
  const box = form.at(1);
  let changes = 0;
  form.valueChanges.subscribe(() => changes++);
  putField(form, box, entry, settingsFrom(entry, ['11:-1', '17:2']), fb);
  assert.deepEqual(form.value, set([5, '0'], [11, '-1'], [17, '2'], [23, 'this.Rank = 2']));
  assert.equal(form.at(1), box);
  putField(form, box, entry, settingsFrom(entry, ['4:2']), fb);
  assert.deepEqual(form.value, set([5, '0'], [4, '2'], [23, 'this.Rank = 2']));
  assert.equal(changes, 2, 'each time one change');
  putField(form, box, entry, settingsFrom(entry, ['11:-1', '17:2']), fb);
  removeField(form, field);
  assert.deepEqual(form.value, set([5, '0'], [23, 'this.Rank = 2']));
});

test('a sentence says it once, and the default where it has to say something', () => {
  const said = (step, ...pairs) => renderSentence(step, set(...pairs), undefined, false);
  assert.equal(said(change, [5, '0']), 'Change visibility of the cards at cell 0: visible to all players');
  assert.equal(said(change, [5, '0'], [4, '4']), 'Change visibility of the cards at cell 0: visible to the player who did it');
  assert.equal(said(change, [5, '0'], [11, '-1'], [17, '1']), 'Change visibility of the cards at cell 0: visible to Player 1, North South');
  assert.equal(said(move, [8, '1']), 'Move to cell 1');
  assert.equal(said(move, [8, '1'], [4, '1']), 'Move to cell 1, visible as the cell says');
  const swap = new Action(17, 'Swap Cards', [AT, settings('1')[0]], 'Swap {atPositions}[, {visibility}]');
  assert.equal(said(swap, [5, '0'], [4, '0']), 'Swap cell 0, visible as before', 'a step with the choices only says them the same way');
});

test('another step that has the field keeps what it says', () => {
  const kept = (...pairs) => settingsFor(change, move, set([8, '1'], ...pairs), meaningsIn({})).map(s => [s.id, s.value]);
  assert.deepEqual(kept([4, '3']), [[4, '3']]);
  assert.deepEqual(kept([11, '-1'], [17, '1']), [[11, '-1'], [17, '1']]);
});

test('every Library game: what its steps say is picked again as it stands', () => {
  const folder = join(here, '../src/assets/library'), games = readdirSync(folder).filter(f => f.endsWith('.json') && f !== 'index.json');
  const plain = text => String(text).split(',').map(p => p.trim()).join(',');
  let found = 0;
  const look = (part, game) => {
    if (Array.isArray(part)) return part.forEach(p => look(p, game));
    if (!part || typeof part !== 'object') return;
    if ((part.id === 2 || part.id === 14) && Array.isArray(part.parameters)) {
      const own = part.parameters.filter(p => field.settings.includes(Number(p.id)));
      if (own.length) {
        const lists = settings('2');
        lists[1].args = (game.players ?? []).map(p => ({value: p.id, display: p.role}));
        lists[2].args = (game.teams ?? []).map(t => ({value: t.id, display: t.name}));
        const one = withFields(lists, [field])[0];
        found++;
        assert.deepEqual(settingsFrom(one, picksIn(one, part.parameters)).map(s => [s.id, s.value]), own.map(p => [Number(p.id), plain(p.value)]).sort((a, b) => a[0] - b[0]), game.name);
      }
    }
    Object.values(part).forEach(p => look(p, game));
  };
  for (const file of games) {
    const game = JSON.parse(readFileSync(join(folder, file), 'utf8').replace(/^\uFEFF/, ''));
    look(game, game.game ?? game);
  }
  assert.ok(found >= 8, `${found} steps in ${games.length} games`);
});
