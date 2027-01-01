/**
 * v0.63: which part of the guide each page of the app opens, by the address of the part (its heading in small letters).
 * The words that are clicked are looked for in these parts first, `part` before `also`, and only then in the rest of the
 * guide. A page test (tests/guide.test.mjs) holds this list, the builder's pages, its steps and the guide together: a heading
 * that is renamed has to be renamed here too.
 */
export interface GuidePage {
  /** What the ? beside its title opens, and where one lands when nothing fits better. */
  part: string;
  also?: string[];
}

/** Where one lands when even the page is unknown. */
export const BASE = 'home';

export const GUIDE_PAGES: Record<string, GuidePage> = {
  board: {part: 'the-board-page', also: ['who-sees-it', 'name', 'where-the-deck-starts', 'not-used', 'move-cells', 'hands-and-piles', 'gaps-between-the-cells', 'while-playing']},
  deck: {part: 'the-deck-page', also: ['on-the-card']},
  players: {part: 'defining-players', also: ['setting-up-players']},
  variables: {part: 'game-variables'},
  tables: {part: 'tables'},
  functions: {part: 'your-own-functions', also: ['formulas']},
  permissions: {part: 'move-permissions'},
  rules: {part: 'adding-a-rule', also: ['creating-game-rules', 'detailed-trigger-explanations', 'detailed-action-explanations', 'tips-for-creating-rules', 'formulas']},
  buttons: {part: 'player-actions', also: ['using-player-actions-in-rules']},
  timers: {part: 'timers'},
  features: {part: 'choosing-game-features'},
  goals: {part: 'what-counts-for-bots'},
  about: {part: 'how-to-play'},
  look: {part: 'look-and-sound'},
  test: {part: 'testing-with-simulate', also: ['what-counts-for-bots']},
  checks: {part: 'checking-your-game', also: ['notes']},
  map: {part: 'the-game-map'},
  import: {part: 'importing-a-game'},
  /** Not pages of the builder: the table before and after the start, and the first page. */
  lobby: {part: 'starting-the-game', also: ['before-starting-the-game', 'testing-with-bots', 'inviting-friends', 'variants-of-a-game', 'full-screen-and-panels', 'your-own-look']},
  table: {part: 'viewing-the-interface', also: ['during-gameplay', 'testing-with-bots', 'the-debugger', 'before-starting-the-game', 'ending-the-game']},
  home: {part: 'the-home-page', also: ['getting-started']},
};

/** The chapters that explain each step and each trigger, by the name it has in a rule's list. */
export const GUIDE_STEPS = 'detailed-action-explanations', GUIDE_TRIGGERS = 'detailed-trigger-explanations';

/**
 * Places that name their part by where they are, from the outside in. A template can do the same for what stands in it with
 * `data-guide="..."` (what GuideService.show takes); this list is for whole parts of the app, so that their own templates stay
 * as they are. `own` (in a template `data-guide-own`): the words in there are the maker's (names of their buttons, cards, players), so
 * they are not looked up.
 */
export interface GuideArea {
  /** What finds it: the tag of a component, or a class or mark of a template. */
  at: string;
  part?: string;
  own?: boolean;
}

export const GUIDE_AREAS: GuideArea[] = [
  // Names and sentences the maker wrote, wherever they are shown
  {at: 'app-clamped-sentence, app-formula-text, .formula-ink', own: true},
  {at: 'app-board-page app-grid', part: 'the-board-page/click-a-cell', own: true},
  {at: 'app-board-page .over-board', part: 'the-board-page/undo-and-redo', own: true},
  {at: 'app-edit-tables table', part: 'tables/cells', own: true},
  {at: 'app-game-map', part: 'the-game-map', own: true},
  // The top bar
  {at: '.name-chip', part: 'inviting-friends/your-name-in-the-room', own: true},
  {at: '.invite-split', part: 'inviting-friends'},
  {at: '[aria-label="Open the formula words"]', part: 'formulas/every-word-in-one-list'},
  {at: '[aria-label="Mute sounds and music"]', part: 'your-own-look/the-speaker-button', own: true},
  {at: '[aria-label="Play this game\'s music"]', part: 'your-own-look/music', own: true},
  {at: '.leave-btn', part: 'ending-the-game/leave'},
  {at: '.builder-bar', part: 'the-builder'},
  // Over every page of the builder
  {at: 'app-variants-bar', part: 'variants-of-a-game'},
  {at: 'app-answer-thumbs', part: 'creating-a-game-with-ai/was-this-helpful', own: true},
  {at: 'app-ai-chat', part: 'creating-a-game-with-ai'},
  {at: 'app-missing-name', part: 'make-a-missing-name-where-you-type-it'},
  {at: 'app-made-for-you', part: 'make-a-missing-name-where-you-type-it'},
  {at: '.apply-bar', part: 'the-builder/apply', own: true},
  {at: 'app-used-in', part: 'where-a-name-is-used'},
  {at: 'app-rules-board[data-beside="permissions"]', part: 'move-permissions/the-board-beside-the-lines', own: true},
  {at: 'app-rules-board', part: 'reading-a-rule/the-side-panel-beside-the-rules', own: true},
  {at: 'app-formula-words', part: 'formulas/every-word-in-one-list', own: true},
  {at: 'app-theme-sample', own: true},
  {at: 'app-not-shuffled p', own: true},
  {at: 'app-game-checks .message', own: true},
  {at: 'app-game-checks .tip', part: 'checking-your-game/tips'},
  {at: 'app-game-checks .warning', part: 'checking-your-game/warnings'},
  {at: 'app-game-checks .error', part: 'checking-your-game/errors'},
  {at: 'app-look-library', part: 'on-the-card'},
  {at: 'app-card-shows', part: 'on-the-card'},
  {at: 'app-effect-library', part: 'effects'},
  {at: 'app-each-row', part: 'tables/for-each-row-of'},
  {at: 'app-test-game .goal > summary', part: 'what-counts-for-bots', own: true},
  {at: 'app-what-counts', part: 'what-counts-for-bots'},
  {at: 'app-appearance-settings', part: 'your-own-look'},
  {at: 'app-filter-modal', part: 'deck-card-count/parameters/card-filter'},
  {at: 'app-decks-dialog h4, app-decks-dialog p', own: true},
  {at: 'app-decks-dialog', part: 'the-deck-page/decks'},
  {at: 'app-positions-selector-modal', part: 'reading-a-rule/picking-cells', own: true},
  {at: 'app-edit-timers .name', part: 'timers/name', own: true},
  {at: 'app-edit-timers .add-row', part: 'timers/four-to-start-from', own: true},
  {at: 'app-edit-timers .end', part: 'timers/in-the-rules', own: true},
  {at: 'app-library-picker', part: 'the-builder/library'},
  {at: 'app-send-note', part: 'the-home-page/send-a-note'},
  {at: 'app-how-to-play, app-rules-text, [aria-label="How to play"]', part: 'how-to-play', own: true},
  // Sam, in the chapters where the guide is there, and on the first page
  {at: '.sam-strip, app-learn-with-sam', part: 'the-home-page/learn-with-sam', own: true},
  // The lobby
  {at: 'app-music-ask', part: 'your-own-look/music', own: true},
  {at: '.lobby-how', part: 'how-to-play', own: true},
  {at: 'app-seat-settings .seats-open', part: 'before-starting-the-game/players-may-choose-their-own-seat', own: true},
  {at: 'app-player-assignment-dialog', part: 'before-starting-the-game/assign-users-to-players'},
  {at: 'app-lobby-seats', part: 'before-starting-the-game'},
  {at: '.lobby-variants', part: 'variants-of-a-game/playing', own: true},
  {at: '.lobby-options', part: 'starting-the-game/start-game/options', own: true},
  // The table
  {at: 'app-play-game app-grid', part: 'moving-cards', own: true},
  {at: '.turn-banner', part: 'viewing-the-interface/banner', own: true},
  {at: '[data-place^="table.button:"]', part: 'viewing-the-interface/dock', own: true},
  {at: '.place-as', part: 'moving-cards/choose-how-it-lands'},
  {at: '.pick-bar, .pick-menu', part: 'picking-cards-for-an-action', own: true},
  {at: '.question-card, app-choose-card', part: 'viewing-the-interface/a-question', own: true},
  {at: '.win-card', part: 'ending-the-game'},
  {at: 'app-game-messages', part: 'show-message', own: true},
  {at: 'app-seat-plates, .panel-players', part: 'viewing-the-interface/players-panel', own: true},
  {at: '.panel-variables', part: 'viewing-the-interface/variables-panel', own: true},
  {at: '.panel-log', part: 'viewing-the-interface/table-log', own: true},
  {at: 'app-bot-panel .add-row', part: 'testing-with-bots/add-a-bot'},
  {at: '.panel-bots', part: 'testing-with-bots'},
  {at: '.panel-debug', part: 'the-debugger'},
  {at: '.panel-host', part: 'viewing-the-interface/host-box'},
  {at: 'app-clock-face', part: 'timers', own: true},
  {at: 'app-key-cap', part: 'picking-cards-for-an-action/keys', own: true},
  {at: 'app-waiting-for', part: 'before-starting-the-game/flexible-assignment'},
  {at: '.notes-btn, .notes', part: 'viewing-the-interface/when-a-rule-doesnt-work', own: true},
  {at: 'app-table-widget', part: 'full-screen-and-panels/on-the-table', own: true},
  {at: '.corner', part: 'full-screen-and-panels'},
  {at: '.game-title', part: 'viewing-the-interface', own: true},
];
