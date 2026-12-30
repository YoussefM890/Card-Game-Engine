// The keys of a game (src/app/play-game/namespace/game-keys.ts): which presses are the player's, without a browser. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/play-game/namespace/game-keys.ts')], bundle: true, write: false, format: 'esm'});
const {GameKeys} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const names = await build({entryPoints: [at('../src/app/shared/functions/keys.ts')], bundle: true, write: false, format: 'esm'});
const {GAME_KEYS, keyName, keyCap, keyRefusal} = await import('data:text/javascript;base64,' + Buffer.from(names.outputFiles[0].text).toString('base64'));

/** What has the focus: `kinds` are the kinds of place it is or lies in, as the selectors name them. */
const on = (...kinds) => ({
  blurred: false,
  blur() { this.blurred = true; },
  closest: selector => selector.split(/, ?/).some(part => kinds.includes(part.replace(/:not\(.*$/, ''))) ? {} : null,
  matches: selector => selector.split(/, ?/).some(part => kinds.includes(part)),
});

function table(keys, state = {}) {
  const listeners = {}, told = [];
  const place = {addEventListener: (type, act, {signal} = {}) => {
    const list = listeners[type] ??= [];
    list.push(act);
    signal?.addEventListener('abort', () => list.splice(list.indexOf(act), 1));
  }};
  const all = new GameKeys({keys: () => keys, shut: () => !!state.shut, press: key => told.push(key)}, place, place);
  const send = (type, key, more = {}) => {
    const event = {key, code: codeOf(key), target: on('body'), repeat: false, defaultPrevented: false, preventDefault() { this.defaultPrevented = true; }, ...more};
    [...listeners[type] ?? []].forEach(act => act(event));
    return event.defaultPrevented;
  };
  return {told, send, all, state, press: (key, more) => { const held = send('keydown', key, more); send('keyup', key, more); return held; }};
}
const codeOf = key => key === ' ' ? 'Space' : /^[a-z]$/i.test(key) ? 'Key' + key.toUpperCase() : /^\d$/.test(key) ? 'Digit' + key : key;

test('a key has the name that is printed on it', () => {
  assert.deepEqual([keyName({key: ' ', code: 'Space'}), keyName({key: 'ArrowLeft', code: 'ArrowLeft'}), keyName({key: 'd', code: 'KeyD'}), keyName({key: 'D', code: 'KeyD'})], ['Space', 'Left', 'D', 'D']);
  assert.equal(keyName({key: 'a', code: 'KeyQ'}), 'A', 'a French keyboard: A stands where others have Q');
  assert.equal(keyName({key: '&', code: 'Digit1'}), '1', 'and writes digits only with Shift');
  assert.equal(keyName({key: 'ي', code: 'KeyD'}), 'D', 'an Arabic one writes no Latin letters');
  assert.equal(keyName({key: 'ArrowUp', code: 'Numpad8'}), 'Up');
  assert.deepEqual([keyName({key: 'Escape', code: 'Escape'}), keyName({key: 'F5', code: 'F5'}), keyName({key: 'Shift', code: 'ShiftLeft'})], [null, null, null]);
});

test('a key held down is one press, two quick presses are two', () => {
  const t = table(['Up', 'Left']);
  t.send('keydown', 'ArrowUp');
  for (let i = 0; i < 40; i++) assert.equal(t.send('keydown', 'ArrowUp', {repeat: true}), true, 'nor does the page scroll meanwhile');
  t.send('keydown', 'ArrowUp'); // (some systems send the repeats without saying so)
  assert.deepEqual(t.told, ['Up']);
  t.send('keydown', 'ArrowLeft'); // the next turn before the first key is let go
  t.send('keyup', 'ArrowUp');
  t.press('ArrowUp');
  assert.deepEqual(t.told, ['Up', 'Left', 'Up']);
});

test('a key that was down when the player left the window counts again', () => {
  const t = table(['A']);
  t.send('keydown', 'a');
  t.send('blur', '');
  t.press('a');
  assert.deepEqual(t.told, ['A', 'A']);
});

test('only the keys of the game are taken from the page', () => {
  const t = table(['Space']);
  assert.deepEqual([t.press('ArrowDown'), t.press('g'), t.press('Escape'), t.press(' ')], [false, false, false, true]);
  assert.deepEqual(t.told, ['Space']);
});

test('no key while typing, with Ctrl, Alt or Meta, or while the table is shut', () => {
  const t = table(['Space', 'A']);
  for (const box of ['input', 'textarea', 'select', '[contenteditable]', '[role=combobox]', '.cdk-overlay-container']) assert.equal(t.press('a', {target: on(box)}), false, box);
  for (const held of ['ctrlKey', 'altKey', 'metaKey', 'isComposing', 'defaultPrevented']) t.press('a', {[held]: true});
  t.state.shut = true;
  assert.equal(t.press(' '), false);
  assert.deepEqual(t.told, []);
  t.state.shut = false;
  t.press('A', {shiftKey: true});
  assert.deepEqual(t.told, ['A']);
});

test('Space is the game’s after a click on a button, and the button’s for who walks the page with Tab', () => {
  const t = table(['Space', 'A']), button = on('button');
  t.send('pointerdown', '');
  assert.equal(t.press(' ', {target: button}), true);
  t.press('Tab');
  assert.equal(t.press(' ', {target: button}), false);
  t.press('a', {target: button});
  t.send('pointerdown', '');
  t.press(' ', {target: button});
  assert.deepEqual(t.told, ['Space', 'A', 'Space']);
});

test('a list set with the mouse gives the keys back', () => {
  const list = on('select'), box = on('input'), other = on('select');
  table(['A']).send('change', '', {target: list});
  table(['A']).send('change', '', {target: box});
  table([]).send('change', '', {target: other});
  assert.deepEqual([list.blurred, box.blurred, other.blurred], [true, false, false]);
});

test('nothing is heard after the table is closed', () => {
  const t = table(['A']);
  t.all.destroy();
  t.press('a');
  assert.deepEqual(t.told, []);
});

test('the builder says why a key can’t be a game’s', () => {
  const press = (key, code = codeOf(key)) => ({key, code});
  assert.match(keyRefusal(press('f')), /^F makes the table full screen/);
  assert.match(keyRefusal(press('Escape', 'Escape')), /^Esc /);
  assert.match(keyRefusal(press('F5', 'F5')), /^A game can have Space/);
  assert.deepEqual([' ', 'k', '7', 'ArrowUp'].map(key => keyRefusal(press(key))), [null, null, null, null]);
  assert.deepEqual(['Up', 'Right', 'Space', 'K'].map(keyCap), ['↑', '→', 'Space', 'K']);
});

test('a phone chooses from every key a game can have, as many as the server knows', () => {
  assert.equal(GAME_KEYS.length, 6 + 25 + 10); // (KeyTests.The_play_screens_own_keys_are_not_for_games)
  assert.equal(new Set(GAME_KEYS).size, GAME_KEYS.length);
  assert.ok(!GAME_KEYS.includes('F') && !GAME_KEYS.includes('Esc'));
});
