// The library of moves (src/app/shared/card-moves: only the parts that need no page), and cards to move in the tests
import {build} from 'esbuild';
import {fileURLToPath} from 'node:url';

const made = await build({
  stdin: {
    contents: ['animations', 'looks', 'moves', 'path', 'sounds', 'timing'].map(file => `export * from './${file}';`).join('\n'),
    resolveDir: fileURLToPath(new URL('../src/app/shared/card-moves/', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm',
});
export const {
  ANIMATION_LINES, BREAKS_AT, BURNT_AT, darkness, endOf, fillHand, FLYING, heardOf, heardStill, LANDS, LEAVES, meant, MOVE_MS, normalizeAnimations, planStep, shareOf, SHOWN, sortedAsChosen, TRAVELS, waiting, weaveTicks, weaveWays,
} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

export const ROOM = {x: 0, y: 0, width: 1200, height: 800};
export const spot = (x, y) => ({x, y, width: 60, height: 80, rotate: 0});
export const card = (i, look = {}, more = {}) => ({from: spot(100 + i * 70, 500), to: spot(600, 200), lies: true, lands: true, offPile: false, look, ...more});
export const move = (cards, more = {}) => ({from: 1, to: 9, part: 0, swap: false, spread: false, ownPlaces: false, cards, ...more});
