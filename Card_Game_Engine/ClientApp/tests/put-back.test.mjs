// What the owner reads before a file of the whole Library is put back (src/app/shared/functions/return-words.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/shared/functions/return-words.ts')], bundle: true, write: false, format: 'esm'});
const {fileText, returnText} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const game = more => ({id: 'war', title: 'War', kind: 'Changed', byItself: true, basedOn: 1, everyone: true, fileAt: 'Monday', hereAt: 'Friday', versions: 2, problem: null, blocked: null, ...more});
const text = (more, seenNow = true) => returnText(game(more), seenNow, at => at);

test('a game that takes the place of the one here says what stays', () => {
  assert.equal(text({}), 'The file has one of Monday. It takes the place of the one here (Friday), which stays under the versions.');
  assert.match(text({everyone: false}), /Only you see it then, as in the file\.$/);
  assert.doesNotMatch(text({everyone: false}, false), /Only you/);
});

test('a game that comes in says who sees it', () => {
  assert.equal(text({kind: 'New'}), 'Comes in with 2 versions. Everyone sees it then.');
  assert.equal(text({kind: 'Deleted', versions: 1, everyone: false}), 'You deleted it here. Comes in with 1 version. Only you see it then.');
  assert.match(text({kind: 'New', everyone: false, problem: 'Unknown action 9999.'}), /It doesn't work with this app any more: Unknown action 9999\.$/);
});

test('only versions, or only who sees it', () => {
  assert.equal(text({kind: 'Versions', versions: 1}), 'The same as here. One earlier version comes back.');
  assert.equal(text({kind: 'Versions', versions: 3}), 'The same as here. 3 earlier versions come back.');
  assert.match(text({kind: 'Versions', problem: 'Unknown action 9999.'}), /only comes under the versions: Unknown action 9999\.$/);
  assert.match(text({kind: 'Hide'}), /Only you see it then\.$/);
});

test('the file itself', () => {
  const plan = more => fileText({made: 'Monday', app: '0.62', all: 3, same: 1, games: [game()], ...more}, at => at);
  assert.equal(plan({}), 'Made Monday with v0.62 of the app. It has 3 games, and 1 of them is the same here.');
  assert.equal(plan({same: 0}), 'Made Monday with v0.62 of the app. It has 3 games.');
  assert.match(plan({games: [], same: 3}), /nothing to put back\.$/);
});
