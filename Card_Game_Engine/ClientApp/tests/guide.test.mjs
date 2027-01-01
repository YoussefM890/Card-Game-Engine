// "Show in guide" (v0.63): every page of the builder, every step and trigger and each of their settings has its part of the guide,
// no part that something names is missing, and what is clicked finds the part that explains it.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readdirSync, readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const client = join(dirname(fileURLToPath(import.meta.url)), '..'), app = join(client, 'src/app'), engine = join(client, '../Engine');
const bundle = await build({
  stdin: {
    contents: `export * from './guide/guide-index'; export * from './guide/guide-find'; export * from './guide/guide-pages'; export {PLACES} from './shared/places/places'; export {FEATURES} from './create-game/features/features';`,
    resolveDir: app, loader: 'ts',
  },
  bundle: true, write: false, format: 'esm',
});
const {readGuide, isIn, partNamed, partByWords, partOf, findPart, searchGuide, nameOfPart, likeness, wordsOf, GUIDE_PAGES, GUIDE_AREAS, PLACES, FEATURES} =
  await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const guide = readGuide(readFileSync(join(client, 'src/assets/Guide.md'), 'utf8'));
const read = (dir, end) => readdirSync(dir, {withFileTypes: true}).flatMap(f =>
  f.isDirectory() ? read(join(dir, f.name), end) : f.name.endsWith(end) ? [readFileSync(join(dir, f.name), 'utf8')] : []);
const templates = read(app, '.html').join('\n'), code = read(app, '.ts').join('\n'), pages = templates + code;

/** What the engine calls a feature (Definitions.cs) and its key in the builder: Timers → timers. */
const BUILDER_FEATURES = Object.fromEntries([...readFileSync(join(engine, 'Definitions.cs'), 'utf8').matchAll(/const string (\w+) = "(\w+)"/g)].map(m => [m[1], m[2]]));
/** The steps and the triggers as the engine offers them: the name in the list and the names of the settings. */
const offered = kind => read(join(engine, kind === 'step' ? 'Actions' : 'Triggers'), '.cs').flatMap(file => file.split(/\npublic (?:sealed )?class /)).flatMap(one => {
  const text = one.split(/public (?:void Execute|bool IsSatisfied|async )/)[0];
  const name = /Id = \(int\)(?:Action|Trigger)Enum\.\w+[^{}]*? Display = "([^"]+)"/.exec(text)?.[1];
  if (!name) return [];
  const head = text.slice(text.indexOf(`Display = "${name}"`)).split(/\bParameters = /)[0];
  const feature = BUILDER_FEATURES[(/\bFeature = BuilderFeatures\.(\w+)/.exec(head) ?? /\bModule = Modules\.(\w+)/.exec(head))?.[1]];
  return [{name, feature, settings: [...text.matchAll(/Id = \(int\)P\.\w+[^{}]*? Display = "([^"]+)"([^{}]*)/g)].map(m => ({name: m[1], look: /Look = true/.test(m[2])}))}];
});
const steps = offered('step'), triggers = offered('trigger');

/** What a click on something with these words (its own first) opens. */
const clicked = (page, words, ...names) => findPart(guide, {page, words: words.map((text, far) => ({text, far})), names}).part;
/** The names above a part and its own: "Defining Players › Perspective". */
const said = part => `${part.id} (${nameOfPart(part)})`;

test('every part has an address of its own', () => {
  const ids = guide.parts.map(part => part.id);
  assert.equal(new Set(ids).size, ids.length);
  assert.ok(ids.length > 300);
});

test('every page of the builder has its part', () => {
  // (in the menu itself, or a feature with a page of its own)
  const menu = [...code.matchAll(/\{id: '(\w+)', label: [^\n]*icon: '|\bpage: '(\w+)'[^\n]*\bownPage: true/g)].map(m => m[1] ?? m[2]);
  assert.ok(menu.length >= 15, `the menu has only ${menu.length} pages`);
  for (const page of menu) assert.ok(GUIDE_PAGES[page], `the page "${page}" is not in GUIDE_PAGES`);
  for (const [page, {part, also = []}] of Object.entries(GUIDE_PAGES))
    for (const id of [part, ...also]) assert.ok(guide.parts.some(one => one.id === id), `${page}: the guide has no part "${id}"`);
});

test('every step and every trigger has its part', () => {
  assert.ok(steps.length >= 19 && triggers.length >= 8, `${steps.length} steps, ${triggers.length} triggers`);
  for (const [kind, list] of [['step', steps], ['trigger', triggers]])
    for (const {name} of list) assert.ok(partNamed(guide, `${kind}:${name}`), `the guide says nothing about the ${kind} "${name}"`);
});

test('what can be switched off is explained, and its part says where to switch it on', () => {
  const says = (part, feature) => guide.parts.some(one => isIn(one, part) && one.text.includes('More features') && one.text.includes(feature.name));
  const home = partNamed(guide, 'features');
  for (const feature of FEATURES) {
    const part = partNamed(guide, `features.${feature.name}`);
    assert.ok(part && isIn(part, home), `the guide doesn't say what the feature "${feature.name}" is`);
    if (feature.ownPage) assert.ok(says(partNamed(guide, feature.page), feature), `the part of the page "${feature.page}" doesn't say that it is in More features`);
  }
  for (const [part, key] of [['teams', 'teams'], ['variants-of-a-game', 'variants'], ['player-actions/add-a-key', 'keys'], ['the-deck-page/values', 'cardValues'], ['on-the-card', 'cardValues'],
    ['look-and-sound/animations-and-sounds', 'effects'], ['look-and-sound/music', 'effects'], ['how-cards-move', 'effects'], ['effects', 'effects']])
    assert.ok(says(partNamed(guide, part), FEATURES.find(one => one.key === key)), `"${part}" doesn't say that it is in More features`);
  const switched = [...steps.map(one => ['step', one]), ...triggers.map(one => ['trigger', one])].filter(([, one]) => one.feature);
  assert.ok(switched.length >= 14, `only ${switched.length} steps and triggers belong to a feature`);
  for (const [kind, {name, feature}] of switched)
    assert.ok(says(partNamed(guide, `${kind}:${name}`), FEATURES.find(one => one.key === feature)), `the ${kind} "${name}" doesn't say that it is in More features (${feature})`);
});

test('every setting of a step and of a trigger is explained in it', () => {
  let seen = 0;
  for (const [kind, list] of [['step', steps], ['trigger', triggers]]) for (const {name, settings} of list) {
    const top = partNamed(guide, `${kind}:${name}`);
    for (const setting of settings.filter(one => !one.look)) {
      const part = clicked('rules', [setting.name], `${kind}:${name}`);
      assert.ok(isIn(part, top) && part !== top, `${name}, "${setting.name}" opens ${said(part)}`);
      seen++;
    }
  }
  assert.ok(seen > 60, `only ${seen} settings read`);
});

test('no part that something names is missing', () => {
  const named = [
    ...GUIDE_AREAS.filter(area => area.part).map(area => area.part), ...PLACES.filter(place => place.guide).map(place => place.guide),
    ...[...pages.matchAll(/\bdata-guide="([^"]+)"/g)].map(m => m[1]).filter(ref => ref !== '...'),
    ...[...code.matchAll(/\bguide\.show\('([^']+)'/g)].map(m => m[1]).filter(ref => ref !== '...' && !PLACES.some(place => place.id === ref)),
    // what others ask for by a page and words
    ...[...code.matchAll(/'((?:features\.more|formulas\/)[\w./-]+)'/g)].map(m => m[1]),
    'players.perspective', 'buttons.starts-with', 'buttons.visible-to', 'buttons.bots-press-it', 'buttons.usable', 'effects', 'how-cards-move',
  ];
  for (const ref of named) assert.ok(partNamed(guide, ref) ?? (ref.includes(' ') && partByWords(guide, ref)), `the guide has no part "${ref}"`);
});

test('every place of the app has a part, and so has whatever asks for one by a place', () => {
  for (const {id} of PLACES) assert.ok(partOf(guide, id === 'menu' ? 'menu:players' : id), `the guide has nothing for the place "${id}"`);
  for (const ref of templates.matchAll(/data-place="(menu:[\w-]+)"/g)) assert.ok(partOf(guide, ref[1]), ref[1]);
});

test('what the guide itself points to is in it', () => {
  const refs = guide.parts.flatMap(part => [...part.text.matchAll(/(?:\(see|, see|\bSee) "([^"]+)"/g)].map(m => m[1]));
  assert.ok(refs.length > 15, `only ${refs.length}`);
  for (const ref of refs) assert.ok(guide.parts.some(part => part.names.some(name => likeness(wordsOf(ref), name) === 1)), `the guide says: see "${ref}", and has no such part`);
});

test('every place in the list of areas is in the app', () => {
  for (const {at} of GUIDE_AREAS) for (const word of at.matchAll(/\bapp-[\w-]+|\.([\w-]+)|\[(?:aria-label|data-place\^)="([^"]+)"\]/g)) {
    const [whole, name, label] = word;
    const there = label ? pages.includes(label.replaceAll("'", "\\'")) || pages.includes(label) || pages.includes(label.replaceAll("'", '&#39;'))
      : name ? new RegExp(`class[^\n]*[\\s"'\`.]${name}\\b|'panel-'`).test(pages) : code.includes(`selector: '${whole}'`);
    assert.ok(there, `"${whole}" of "${at}" is nowhere in the app`);
  }
});

// What a person clicks (the words the page has there, its own first, then those around it) and the part it opens.
// Collected in the browser: a row that changes is a right click that leads somewhere else than before.
const CLICKS = [
  ['players', ['Perspective'], [], 'defining-players/perspective'],
  ['players', ['Name'], [], 'defining-players/name-role'],
  ['buttons', ['Starts with'], [], 'player-actions/starts-with'],
  ['buttons', ['A button', 'Starts with'], [], 'player-actions/starts-with/a-button'],
  ['buttons', ['Visible to'], [], 'player-actions/visible-to'],
  ['buttons', ['Visible to / bots'], [], 'player-actions/visible-to'],
  ['buttons', ['Bots press it'], [], 'player-actions/bots-press-it'],
  ['buttons', ['Any time', 'Bots press it'], [], 'player-actions/bots-press-it/any-time'],
  ['buttons', ['Usable: always'], [], 'player-actions/usable'],
  ['buttons', ['Shown: always'], [], 'player-actions/shown'],
  ['board', ['Who sees it'], [], 'who-sees-it'],
  ['board', ['Not used'], [], 'not-used'],
  ['board', ['Height 8', 'Gaps between the cells'], [], 'gaps-between-the-cells/width'],
  ['board', ['Fill the table'], [], 'while-playing/fill-the-table'],
  ['deck', ['Values 6'], [], 'the-deck-page/values'],
  ['deck', ['Remove all'], [], 'the-deck-page/the-cards/remove-all'],
  ['variables', ['Belongs to'], [], 'game-variables/belongs-to'],
  ['variables', ['Starting cell'], [], 'game-variables/starting-value'],
  ['timers', ['Its last'], [], 'timers/its-last'],
  ['timers', ['Each player has one', 'Whose'], [], 'timers/whose'],
  ['timers', [], ['timers/name'], 'timers/name'],
  ['permissions', ['Add Line'], [], 'move-permissions/lines'],
  ['permissions', ['Note (optional)'], [], 'move-permissions/lines/note'],
  ['functions', ['Answer'], [], 'your-own-functions/answer'],
  ['test', ['Simulate'], [], 'testing-with-simulate/simulate'],
  ['test', ['Move limit per game'], [], 'testing-with-simulate/games'],
  ['rules', ['Variable'], ['step:Set Variable'], 'set-variable/parameters/variable'],
  ['rules', ['Card Count (default is 1)'], ['step:Move Cards'], 'move-cards/parameters/card-count'],
  ['rules', ['Finish first'], [], 'managing-rules/finish-first'],
  ['rules', ['WHEN'], [], 'reading-a-rule/when'],
  ['rules', ['Runs once'], ['tables/for-each-row-of'], 'tables/for-each-row-of'],
  // words of the page don't pull what stands in the bar of variants to a player's name
  ['variables', ['Names'], ['variants-of-a-game'], 'variants-of-a-game'],
  // the words of another page: only when it is called just that
  ['timers', ['Move up'], [], 'timers'],
  ['lobby', ['Seat players'], [], 'starting-the-game/start-game/seat-players'],
  ['lobby', ['Hard', 'How well all bots play'], [], 'testing-with-bots/hard'],
  ['lobby', ['Full screen'], [], 'full-screen-and-panels/full-screen'],
  ['table', ['Hint'], [], 'moving-cards/hint'],
  ['table', ['Restart'], ['viewing-the-interface/host-box'], 'viewing-the-interface/host-box/restart'],
  ['table', ['New picks'], ['testing-with-bots'], 'testing-with-bots/new-picks'],
  ['features', ['Timers'], [], 'choosing-game-features/for-your-rules/timers'],
  ['features', ['Switch on', 'Switch on Timers'], [], 'choosing-game-features/switch-on'],
  ['features', ['Effects and own sounds'], [], 'choosing-game-features/for-how-it-looks/effects-and-own-sounds'],
  ['rules', ['+ More in Features…'], ['features.more-in-features', 'step:Move Cards'], 'choosing-game-features/more-in-features'],
  ['players', ['Players can undo'], [], 'defining-players/players-can-undo'],
  ['look', ['Preview'], ['look-and-sound/table-and-cards/preview'], 'look-and-sound/table-and-cards/preview'],
  ['permissions', ['Side panel: open'], ['move-permissions/the-board-beside-the-lines'], 'move-permissions/the-board-beside-the-lines'],
  ['deck', ['Add a shuffle rule'], ['the-deck-page/the-cards/nothing-shuffles-this-deck-yet'], 'the-deck-page/the-cards/nothing-shuffles-this-deck-yet'],
  ['checks', ['Mark as safe'], ['checking-your-game/warnings'], 'notes/mark-as-safe'],
  // nothing fits: the part of the page
  ['checks', ['Rule 16 takes one of its cards twice'], [], 'checking-your-game'],
  ['map', [], ['the-game-map'], 'the-game-map'],
];
for (const [page, words, names, part] of CLICKS) test(`${page}: a click on "${words[0] ?? 'a name of the maker'}"${names.length ? ` in ${names[0]}` : ''}`, () => {
  assert.equal(clicked(page, words, ...names).id, part);
});

test('a page nobody knows still opens something', () => {
  assert.equal(clicked('nowhere', ['Blah']).id, GUIDE_PAGES.home.part);
});

test('free words find their part, and the page before them is looked at first', () => {
  assert.equal(partByWords(guide, 'bots press it').id, 'player-actions/bots-press-it');
  assert.equal(partByWords(guide, 'perspective', 'players').id, 'defining-players/perspective');
  assert.equal(partByWords(guide, 'xyzzy'), null);
});

test('the search finds by name first, by text after, and also half a word', () => {
  assert.equal(searchGuide(guide, 'perspective')[0].part.id, 'defining-players/perspective');
  assert.equal(searchGuide(guide, 'shuffle deck')[0].part.id, 'shuffle-deck');
  assert.ok(searchGuide(guide, 'perspec').some(hit => hit.part.id === 'defining-players/perspective'));
  assert.ok(searchGuide(guide, 'whole suit').length);
  assert.equal(searchGuide(guide, 'xyzzy').length, 0);
  assert.equal(searchGuide(guide, '  ').length, 0);
});
