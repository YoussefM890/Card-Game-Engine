import {goalLines} from '../what-counts/what-counts';
import {itemKind, ruleNumberAt} from '../../_reusable-components/rule/namespace/rule-items';
import {ElementDefinition, EngineCatalog, ParameterDefinition} from '../../shared/models/classes/engine-catalog';

/**
 * v0.63: the builder's features. A new game shows only the basics; everything in this list is left out of the menu, the
 * pages and the lists of the rules until it is on. A feature is on when the maker switched it on (the game's "modules" keep
 * that) or when the game uses it, which is worked out from the game itself: so a game from the Library, a file or the AI has
 * what it uses without saying so, and nothing in use can be hidden.
 *
 * This is the only list: the menu, the Features page and the pickers read it. To add a feature: a line here, and on the
 * server `Feature` on the steps, triggers and settings that belong to it (Engine/Definitions.cs, BuilderFeatures).
 */
export type FeatureKey =
  'variables' | 'tables' | 'functions' | 'repeat' | 'questions' | 'timers' | 'teams' | 'permissions' | 'keys' | 'variants' |
  'cardValues' | 'effects' | 'botGoals' | 'test';

/** One place of the game that uses a feature: in words, and where it is in the game file (none: only the words). */
export interface FeaturePlace {
  words: string;
  pointer?: string;
}

export interface Feature {
  key: FeatureKey;
  name: string;
  /** What it is for, in a player's words. */
  about: string;
  /** Said where it lives, just after it is switched on. */
  how: string;
  icon: string;
  group: string;
  /** Where it lives: a page of the builder (none: the bar over every page), and the mark (data-focus) of its part there. */
  page?: string;
  part?: string;
  /** It is a page of the menu itself. */
  ownPage?: boolean;
  /** Words of a formula that are only of use with it: left out of the list while typing. */
  words?: string[];
  /** Where this game uses it. */
  uses: (game: GameParts) => FeaturePlace[];
}

const RULES = 'For your rules', PLAYERS = 'For the players', LOOKS = 'For how it looks', BOTS = 'For bots and testing';
export const FEATURE_GROUPS = [RULES, PLAYERS, LOOKS, BOTS];

export const FEATURES: Feature[] = [
  {
    key: 'variables', name: 'Variables', icon: 'data_object', group: RULES, page: 'variables', ownPage: true,
    about: 'Things the game remembers: points, whose turn it is, the round.',
    how: 'Add one here. A rule changes it, and a formula reads it by its name, such as game.Round.',
    uses: game => [
      ...game.list('variables', v => Number(v?.scope) !== CARD, 'variable'),
      ...game.elements('variables'),
    ],
  },
  {
    key: 'tables', name: 'Tables', icon: 'table_chart', group: RULES, page: 'tables', ownPage: true,
    about: 'A list of things that belong together, such as each player with their hand and their pile.',
    how: 'Add a table here. Rules can then look things up in it.',
    words: ['tables'],
    uses: game => [...game.list('tables', () => true, 'table'), ...game.formulas(/(^|[^\w.])tables\s*\./i)],
  },
  {
    key: 'functions', name: 'Functions', icon: 'functions', group: RULES, page: 'functions', ownPage: true,
    about: 'Give a long formula a name once, and use the name in many rules.',
    how: 'Add one here. Every formula can then use it by its name.',
    uses: game => game.list('functions', () => true, 'function'),
  },
  {
    key: 'repeat', name: 'Repeating in rules', icon: 'repeat', group: RULES, page: 'rules', part: 'add-steps',
    about: 'Write a step once and let it happen for every player or every pile. Or let steps happen at the same time.',
    how: 'In a rule, below its steps: “For each row” and “At the same time”.',
    uses: game => game.repeats(),
  },
  {
    key: 'questions', name: 'Questions and votes', icon: 'how_to_vote', group: RULES, page: 'rules',
    about: 'Ask a player to choose something, such as a colour or a bid. Or let everybody vote.',
    how: 'In a rule, add a step with “Do” and choose Ask or Call a Vote.',
    uses: game => game.elements('questions'),
  },
  {
    key: 'timers', name: 'Timers', icon: 'timer', group: RULES, page: 'timers', ownPage: true,
    about: 'A clock for a turn, a round or the whole game, and what happens when the time is over.',
    how: 'Add a timer here. A rule starts it, and another rule says what happens when it ends.',
    uses: game => [...game.list('timers', () => true, 'timer'), ...game.elements('timers')],
  },
  {
    key: 'teams', name: 'Teams', icon: 'groups', group: PLAYERS, page: 'players', part: 'teams',
    about: 'Players who play together as one side, such as 2 against 2.',
    how: 'Add the teams here, then choose a team for each player.',
    words: ['teams', 'team'],
    uses: game => [
      ...game.list('teams', t => Number(t?.id) > 0, 'team'),
      ...game.list('variables', v => Number(v?.scope) === TEAM || (v?.visibility?.audiences ?? []).some((a: number) => a === 2 || a === 4), 'team variable'),
      ...game.elements('teams'),
      ...game.formulas(/\.\s*teams?\b|(^|[^\w.])teams\s*\(/i, ['team', 'teams']),
    ],
  },
  {
    key: 'permissions', name: 'Move permissions', icon: 'lock_person', group: PLAYERS, page: 'permissions', ownPage: true,
    about: 'Who may move cards by hand, from where, to where and when.',
    how: 'Add a line here for every move that is allowed or not.',
    uses: game => {
      const settings = game.file.permissions, lines = settings?.entries?.length ?? 0;
      return !lines && !settings?.denyByDefault ? []
        : [{words: lines ? count(lines, 'line') : 'nobody moves cards by hand', pointer: lines ? '/permissions/entries/0' : '/permissions'}];
    },
  },
  {
    key: 'keys', name: 'Keys', icon: 'keyboard', group: PLAYERS, page: 'buttons', part: 'keys',
    about: 'Keys of the keyboard that do a player action, such as Space to draw a card.',
    how: 'Each player action now has “Keys” at its end. Add a player action first if there is none.',
    uses: game => game.each('manualTriggers', (action, i) => action?.keys?.length
      ? {words: named('Player action', action.name), pointer: `/manualTriggers/${i}/keys`} : null),
  },
  {
    key: 'variants', name: 'Variants', icon: 'alt_route', group: PLAYERS, part: 'variants',
    about: 'Other ways to play the same game: with 3 players, with a smaller deck, with other rules.',
    how: 'Use “+ Variant” at the top. It starts as a copy, then change what is different.',
    uses: game => game.each('variants', variant => ({words: `“${variant?.name || variant?.id}”`})),
  },
  {
    key: 'cardValues', name: 'Values on cards', icon: 'pin', group: LOOKS, page: 'deck', part: 'cardValues',
    about: 'Give cards something of your own, such as power, a price or points, and show it on the card.',
    how: 'Under “Values” say what each card has. Under “On the card” choose how players see it.',
    uses: game => [
      ...game.list('variables', v => Number(v?.scope) === CARD, 'value'),
      ...Object.keys(game.file.cardColumns ?? {}).filter(key => game.file.cardColumns[key])
        .map(key => ({words: `${key[0].toUpperCase()}${key.slice(1)} was changed`, pointer: `/cardColumns/${key}`})),
      ...game.list('cardShows', () => true, 'value shown on cards', 'values shown on cards'),
      ...game.elements('cardValues'),
    ],
  },
  {
    key: 'effects', name: 'Effects and own sounds', icon: 'auto_fix_high', group: LOOKS, page: 'look', part: 'effects',
    about: 'Choose how cards move and what one hears, and use your own sounds and music. Without it, cards still fly and sound.',
    how: 'Here are your animations, sounds and music. In a rule, each step now has “Look & sound” too.',
    uses: game => {
      const look = game.file.appearance ?? {}, places: FeaturePlace[] = [];
      const holds = (kind: string) => Object.values<any>(game.file.files ?? {}).some(file => file?.kind === kind);
      if (Object.keys(look.animations ?? {}).length || (look.animationSpeed && look.animationSpeed !== 'normal'))
        places.push({words: 'how cards move', pointer: '/appearance/animations'});
      if (Object.keys(look.sounds ?? {}).length || holds('sound')) places.push({words: 'sounds', pointer: '/appearance/sounds'});
      if (look.music || holds('music')) places.push({words: 'music', pointer: '/appearance/music'});
      const own = Object.keys(game.file.effects ?? {}).length;
      if (own) places.push({words: count(own, 'effect') + ' of its own'});
      return [...places, ...game.elements('effects')];
    },
  },
  {
    key: 'botGoals', name: 'Bot goals', icon: 'smart_toy', group: BOTS, page: 'goals', ownPage: true,
    about: 'Tell bots what is good for them, so they play better.',
    how: 'Write what a bot should want, such as me.Score.',
    uses: game => goalLines(game.file.botGoal).some(line => line) ? [{words: 'what counts for bots', pointer: '/botGoal'}] : [],
  },
  {
    key: 'test', name: 'Test', icon: 'science', group: BOTS, page: 'test', ownPage: true,
    about: 'Let bots play your game hundreds of times and see what goes wrong and who wins.',
    how: 'Press Simulate to let bots play the game many times.',
    uses: game => game.list('tests', () => true, 'test'),
  },
];

export const featureOf = (key: string): Feature | undefined => FEATURES.find(feature => feature.key === key);
/** The feature a page of the menu belongs to: the page is in the menu while that one is on (none: it always is). */
export const featureOfPage = (page: string): Feature | undefined => FEATURES.find(feature => feature.ownPage && feature.page === page);

/** The feature a step or trigger belongs to (none: a basic one, always offered). */
export const featureOfElement = (element: ElementDefinition | undefined): string | undefined =>
  element?.feature ?? (element?.module === 'core' ? undefined : element?.module);

/** The same for one setting: how a step looks and sounds is chosen with the effects. */
export const featureOfParameter = (parameter: ParameterDefinition | undefined): string | undefined =>
  parameter?.feature ?? (parameter?.look ? 'effects' : parameter?.module);

/** VariableScopeEnum: a side's own, a card's own. */
const TEAM = 2, CARD = 3;

const count = (n: number, one: string, more = one + 's') => `${n} ${n === 1 ? one : more}`;
const named = (what: string, name: unknown) => String(name ?? '').trim() ? `${what} “${String(name).trim()}”` : what;

/** What is written for people, never read as a formula. */
const PROSE = new Set(['name', 'description', 'howToPlay', 'safeChecks', 'files', 'pictures', 'variants', 'effects', 'appearance', 'modules', 'role', 'variantsLabel', 'baseName']);

/** A game file (or the part of one that a variant changes) as the features above ask it. */
export class GameParts {
  private steps: { pointer: string, element: ElementDefinition | undefined, settings: any[] }[] = [];
  private repeated: FeaturePlace[] = [];

  constructor(readonly file: any, private catalog: EngineCatalog) {
    const actions = new Map(catalog.actions.map(a => [Number(a.id), a])), triggers = new Map(catalog.triggers.map(t => [Number(t.id), t]));
    const step = (one: any, pointer: string, known: Map<number, ElementDefinition>) => {
      if (one && typeof one === 'object') this.steps.push({pointer, element: known.get(Number(one.id)), settings: settingsOf(one)});
    };
    const repeats = (one: any, pointer: string, words: string) => {
      if (String(one?.each ?? '').trim() || one?.atOnce) this.repeated.push({words, pointer});
    };
    const items = (list: any, at: string) => (Array.isArray(list) ? list : []).forEach((item, i) => {
      const pointer = `${at}/${i}`;
      if (itemKind(item) !== 'rule') repeats(item, pointer, this.rule(pointer));
      if (itemKind(item) === 'rule') rule(item.rule, `${pointer}/rule`);
      else if (itemKind(item) === 'block') items(item.actions, `${pointer}/actions`);
      else step(item, pointer, actions);
    });
    const rule = (one: any, pointer: string) => {
      if (!one || typeof one !== 'object') return;
      repeats(one, pointer, this.rule(pointer));
      (Array.isArray(one.triggers) ? one.triggers : []).forEach((t: any, i: number) => step(t, `${pointer}/triggers/${i}`, triggers));
      items(one.actions, `${pointer}/actions`);
      (Array.isArray(one.rules) ? one.rules : []).forEach((r: any, i: number) => rule(r, `${pointer}/rules/${i}`));
    };
    this.array('rules').forEach((r, i) => rule(r, `/rules/${i}`));
    this.array('manualTriggers').forEach((action, i) => repeats(action, `/manualTriggers/${i}`, named('Player action', action?.name)));
    (Array.isArray(file?.permissions?.entries) ? file.permissions.entries : [])
      .forEach((line: any, i: number) => repeats(line, `/permissions/entries/${i}`, `Move permission ${i + 1}`));
    this.array('tests').forEach((test, i) => repeats(test, `/tests/${i}`, named('Test', test?.name)));
  }

  private array(key: string): any[] {
    return Array.isArray(this.file?.[key]) ? this.file[key].filter((one: any) => one && typeof one === 'object') : [];
  }

  private rule = (pointer: string) => `Rule ${ruleNumberAt(this.file, pointer) ?? ''}`.trim();

  /** "3 timers", going to the first: the things of a list that count for the feature. */
  list(key: string, counts: (one: any) => boolean, one: string, more?: string): FeaturePlace[] {
    const all = this.array(key), first = all.findIndex(counts);
    return first < 0 ? [] : [{words: count(all.filter(counts).length, one, more), pointer: `/${key}/${first}`}];
  }

  each(key: string, place: (one: any, index: number) => FeaturePlace | null): FeaturePlace[] {
    return this.array(key).map(place).filter(found => !!found);
  }

  /** The steps and triggers that belong to a feature, or have one of its settings filled in. */
  elements(feature: string): FeaturePlace[] {
    return once(this.steps.filter(({element, settings}) => featureOfElement(element) === feature || settings.some(setting =>
      said(setting?.value) && featureOfParameter(element?.parameters.find(p => p.id === Number(setting?.id))) === feature))
      .map(({pointer}) => ({words: this.rule(pointer), pointer})));
  }

  repeats(): FeaturePlace[] {
    return once(this.repeated);
  }

  /** Formulas that say these words. `unless`: a variable, table or column of the game has this name, so the word is its own. */
  formulas(words: RegExp, unless: string[] = []): FeaturePlace[] {
    const taken = new Set([...this.array('variables'), ...this.array('tables'), ...this.array('tables').flatMap(t => t?.columns ?? [])]
      .map(thing => String(thing?.name ?? '').trim().toLowerCase()));
    if (unless.some(name => taken.has(name))) return [];
    const found: FeaturePlace[] = [];
    const look = (value: any, pointer: string) => {
      if (typeof value === 'string') {
        if (formulasIn(value).some(formula => words.test(formula)))
          found.push({words: pointer.startsWith('/rules/') ? this.rule(pointer) : 'a formula', pointer});
      } else if (Array.isArray(value)) value.forEach((one, i) => look(one, `${pointer}/${i}`));
      else if (value && typeof value === 'object')
        for (const [key, one] of Object.entries(value)) if (!PROSE.has(key)) look(one, `${pointer}/${key}`);
    };
    look(this.file, '');
    return once(found);
  }
}

const said = (value: unknown) => value != null && String(value).trim() !== '';

/** A step's settings: a list, or the short {"12": "4"} of a file. */
const settingsOf = (step: any): any[] => Array.isArray(step.parameters) ? step.parameters
  : Object.entries(step.parameters ?? {}).map(([id, value]) => ({id: Number(id), value}));

/** The formulas in a text: a message's {parts}, else the whole text; without what stands in quotes. */
const formulasIn = (text: string): string[] =>
  (text.includes('{') ? [...text.matchAll(/\{([^{}]*)\}/g)].map(part => part[1]) : [text]).map(formula => formula.replace(/"[^"]*"/g, '""'));

/** One line for each place: five steps of one rule are one. */
const once = (places: FeaturePlace[]): FeaturePlace[] =>
  places.filter((place, i) => places.findIndex(other => other.words === place.words) === i);

/**
 * Every feature this game uses, with where. `kept` is the game itself while one of its variants is open; what the variants
 * change counts too, so opening one never takes a page out of the menu.
 */
export function usedFeatures(file: any, catalog: EngineCatalog, kept?: any): Map<FeatureKey, FeaturePlace[]> {
  const used = new Map<FeatureKey, FeaturePlace[]>();
  const add = (part: any, say: (places: FeaturePlace[]) => FeaturePlace[]) => {
    const parts = new GameParts(part, catalog);
    for (const feature of FEATURES) {
      if (used.has(feature.key)) continue;
      const places = feature.uses(parts);
      if (places.length) used.set(feature.key, say(places));
    }
  };
  add(file ?? {}, places => places);
  if (kept) add(kept, () => [{words: 'in the game itself'}]);
  for (const variant of Array.isArray(file?.variants) ? file.variants : [])
    if (variant?.changes) add(variant.changes, () => [{words: `in the variant “${variant.name || variant.id}”`}]);
  return used;
}
