// What a vote is on and what can hold its result, in the builder (vote-step.ts), and who voted for what on the table (votes.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async file => {
  const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/' + file, import.meta.url))], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {canHold, voteOnOf, VOTE_RESULTS, onOf} = await load('_reusable-components/action/vote-settings/vote-step.ts');
const {votedFor} = await load('play-game/vote-list/votes.ts');

const choice = (id, ...names) => ({id, name: 'V' + id, type: 2, scope: 0, options: names.map((name, i) => ({id: i + 1, name}))});
const variables = [{id: 1, name: 'Go_On', type: 1, scope: 0}, choice(2, 'Open', 'Passed', 'Declined'), choice(3, 'Attack', 'Hide', 'Tie'), {id: 4, name: 'Thief', type: 3, scope: 0}];
const step = (variable, on) => [{id: 27, value: 'Well?'}, ...variable ? [{id: 12, value: variable}] : [], ...on ? [{id: 79, value: on}] : []];

test('the variable says what they vote on, unless the step does', () => {
  assert.deepEqual([null, 1, '2', 3, 4].map(v => voteOnOf(step(v), variables)), ['yesno', 'yesno', 'yesno', 'choices', 'player']);
  assert.equal(voteOnOf(step(2, 'choices'), variables), 'choices');
});

test('a result goes only where it can lie', () => {
  const holds = on => variables.filter(v => canHold(v, on)).map(v => v.id);
  assert.deepEqual([holds('yesno'), holds('choices'), holds('player')], [[1, 2], [2, 3], [4]]);
  assert.equal(canHold({...variables[3], scope: 1}, 'player'), false);
  // what a new variable starts with is always one that fits
  for (const on of ['yesno', 'choices', 'player']) assert.deepEqual([canHold(VOTE_RESULTS[on], on), onOf(VOTE_RESULTS[on])], [true, on]);
});

test('votes are read by choice, the most first, a player by the name at the table', () => {
  const votes = [{player: -1, yes: null, choice: 'Hide'}, {player: -2, yes: null}, {player: -3, yes: null, choice: 'Attack', won: true}, {player: -4, yes: null, choice: 'Attack', won: true}];
  assert.deepEqual(votedFor(votes, String).map(g => [g.name, g.won, g.voters]), [['Attack', true, [-3, -4]], ['Hide', false, [-1]]]);
  assert.deepEqual(votedFor([{player: -1, yes: null, choice: 'Red', chosen: -2}], p => p === -2 ? 'You' : 'Red').map(g => g.name), ['You']);
});
