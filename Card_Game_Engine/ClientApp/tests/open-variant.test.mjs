// v0.63: the builder and the variant that is open in it (src/app/shared/services/game-variants.service.ts): it follows what the host picks
// at the table, but not what the room plays for a moment while a game is on its way to it. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({
  stdin: {
    contents: `import '@angular/compiler'; export {Injector} from '@angular/core'; export {FormBuilder} from '@angular/forms'; export {ConfigService} from './src/app/shared/services/config.service';
      export {GameVariantsService} from './src/app/shared/services/game-variants.service';`,
    resolveDir: fileURLToPath(new URL('..', import.meta.url)), loader: 'ts',
  },
  bundle: true, write: false, format: 'esm', tsconfigRaw: {compilerOptions: {experimentalDecorators: true}},
});
const {Injector, FormBuilder, ConfigService, GameVariantsService} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const service = () => Injector.create({providers: [{provide: ConfigService, useValue: {baseUrl: ''}}, {provide: FormBuilder, useValue: new FormBuilder()}, {provide: GameVariantsService}]}).get(GameVariantsService);

test('what the host picks at the table opens in the builder', () => {
  const variants = service();
  variants.roomPlays('');
  variants.roomPlays('boom');
  assert.equal(variants.roomVariant(), 'boom');
  variants.roomPlays('');
  assert.equal(variants.roomVariant(), '');
});

test('a game that is sent with its variant open: the builder stays in it', () => {
  const variants = service();
  variants.roomPlays('boom');
  variants.roomVariant.set(null); // (the builder opened it)
  variants.awaited = 'boom';
  variants.roomPlays(''); // (the room has the game now, and plays the game itself until the variant is picked)
  assert.equal(variants.roomVariant(), null);
  variants.roomPlays('boom');
  variants.awaited = null;
  assert.ok([null, 'boom'].includes(variants.roomVariant()));
  variants.roomPlays('three');
  assert.equal(variants.roomVariant(), 'three', 'and from then on it follows again');
});
