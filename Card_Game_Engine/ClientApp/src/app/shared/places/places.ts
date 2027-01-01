/**
 * v0.63: the places of the app that can light up: a control or a part of a page, each with an id of its own. Whoever shows
 * somebody the way (the tutorial, "Show me" of the helper) names a place by its id and never by a CSS class.
 *
 * The control wears the id in its template: `data-place="players.add"`. One of a kind says which after a colon:
 * `[attr.data-place]="'board.cell:' + id"`, asked for as `board.cell:7`. What has a mark of its own already says how to find it
 * (`find`). A page test looks that every place here is worn by a template (tests/tutorial.test.mjs).
 */
export interface Place {
  id: string;
  /** Where it is: a page of the builder (its id in the menu), every page of it, the table, or the top bar of both. */
  page: string;
  /** What a person reads for it: "Press Add Player". `{}` is which one (what comes after the colon). Empty: the control says it. */
  name: string;
  /** How to find it, when it does not wear data-place (`{}`: which one). */
  find?: string;
  /**
   * It stands in a card that can be closed: the place that opens it, of the same which one (of a part of a rule, the rule). What is
   * lit there is never the same thing in another card, and while its card is closed the card is lit first (walk.ts).
   */
  card?: string;
  /** Several look the same (one a row): the last is meant, the newest. */
  last?: boolean;
  /** Its part of the guide, where its words alone don't find it (see guide/guide.service.ts). */
  guide?: string;
  /** The one that reads so (`which`), of all that `find` gives: "list.option:Move Cards". */
  says?: boolean;
  /**
   * What goes with it when it isn't there (handed-out.ts): more than the control that lights up, such as a column with its head.
   * "always": it is never taken away.
   */
  whole?: string;
}

export const BUILDER = 'builder', TABLE = 'table', BAR = 'bar', ANY = 'any';

export const ALWAYS = 'always';

export const PLACES: readonly Place[] = [
  // The top bar, in the builder and at the table
  {id: 'bar.build', page: BAR, name: 'Build', guide: 'the-builder', whole: ALWAYS},
  {id: 'bar.play', page: BAR, name: 'Play', guide: 'the-builder', whole: ALWAYS},
  {id: 'bar.invite', page: BAR, name: 'Invite', whole: '.invite-split'},
  {id: 'bar.words', page: BAR, name: 'Formula words'},
  // (handed out by no chapter: the guide speaks of what Sam hasn't given yet, see GuideService.offered)
  {id: 'bar.guide', page: BAR, name: 'Guide', guide: 'show-in-guide'},
  {id: 'bar.look', page: BAR, name: 'Look & feel', guide: 'your-own-look', whole: ALWAYS},
  {id: 'bar.theme', page: BAR, name: '{}', guide: 'your-own-look', whole: ALWAYS},

  // An entry of the list that is open now, by what it says
  {id: 'list.option', page: ANY, name: '{}', find: '.cdk-overlay-pane mat-option', says: true, whole: ALWAYS},

  // The builder, whatever page is open
  {id: 'menu', page: BUILDER, name: ''},
  {id: 'builder.name', page: BUILDER, name: 'the name of the game'},
  {id: 'builder.checks', page: BUILDER, name: 'the checks', guide: 'checks'},
  {id: 'builder.ai', page: BUILDER, name: 'Ask AI'},
  {id: 'builder.library', page: BUILDER, name: 'Library'},
  {id: 'builder.to-library', page: BUILDER, name: 'Put this game in the Library'},
  {id: 'builder.save', page: BUILDER, name: 'Save & play'},
  {id: 'builder.apply', page: BUILDER, name: 'Apply', whole: ALWAYS},
  {id: 'builder.discard', page: BUILDER, name: 'Discard changes', whole: ALWAYS},
  // (a name in a formula that the game doesn't have: the offers to make it)
  {id: 'builder.missing', page: BUILDER, name: 'a name that is missing', find: 'app-missing-name'},
  {id: 'builder.used-in', page: BUILDER, name: 'where it is used', find: 'app-used-in'},

  // The bar of the ways to play, above every page: "variants.open:boom" opens one, "variants.open:game" the game itself
  {id: 'variants.add', page: BUILDER, name: '+ Variant'},
  {id: 'variants.new-name', page: BUILDER, name: 'the name of the new variant', whole: ALWAYS},
  {id: 'variants.create', page: BUILDER, name: 'Add', whole: ALWAYS},
  {id: 'variants.cancel', page: BUILDER, name: 'Cancel'},
  {id: 'variants.open', page: BUILDER, name: ''},
  {id: 'variants.this', page: BUILDER, name: 'This variant'},
  {id: 'variants.game-name', page: BUILDER, name: 'The game itself is called', whole: ALWAYS},
  {id: 'variants.about', page: BUILDER, name: 'In a few words', whole: ALWAYS},
  {id: 'variants.names', page: BUILDER, name: 'the other names'},
  {id: 'variants.tools', page: BUILDER, name: 'what can be done with a variant'},

  {id: 'board.tool', page: 'board', name: '{}'},
  {id: 'board.seen', page: 'board', name: '{}'},
  // The tool Card layout: how the cards lie, and which of them may be taken ("board.lies:fan" is there while Fan is picked)
  {id: 'board.layout', page: 'board', name: 'Cards lie as a'},
  {id: 'board.lies', page: 'board', name: '{}', find: '[data-place="board.layout"] [data-is="{}"]', whole: ALWAYS},
  {id: 'board.take', page: 'board', name: 'Players may take'},
  {id: 'board.takes', page: 'board', name: '{}', find: '[data-place="board.take"] [data-is="{}"]', whole: ALWAYS},
  {id: 'board.reorder', page: 'board', name: 'Players may reorder them'},
  {id: 'board.picked', page: 'board', name: 'the cell you picked'},
  {id: 'board.deck-here', page: 'board', name: 'Deck starts here'},
  // (all the rest that can be set for the cells picked)
  {id: 'board.cell-settings', page: 'board', name: 'the settings of a cell', find: '.cell-card :is(.field, .pair, .last-card, .check, .lines, .chips > .chip:not([data-place]))'},
  {id: 'board.hint', page: 'board', name: 'what the tool does'},
  {id: 'board.size', page: 'board', name: 'Board size'},
  {id: 'board.gaps', page: 'board', name: 'Gaps between the cells'},
  {id: 'board.playing', page: 'board', name: 'While playing'},
  {id: 'board.fewer-columns', page: 'board', name: 'minus (wide)'},
  {id: 'board.more-columns', page: 'board', name: 'plus (wide)'},
  {id: 'board.fewer-rows', page: 'board', name: 'minus (high)'},
  {id: 'board.more-rows', page: 'board', name: 'plus (high)'},
  {id: 'board.undo', page: 'board', name: 'Undo'},
  {id: 'board.redo', page: 'board', name: 'Redo'},
  // (not on the small board beside the rules and Move permissions: nothing is pressed there)
  {id: 'board.cell', page: 'board', name: 'cell {}', find: '[data-place="board.cell:{}"]:not(app-rules-board *)', whole: ALWAYS},

  {id: 'deck.parts', page: 'deck', name: 'the parts of the deck'},
  {id: 'deck.add', page: 'deck', name: 'Add cards'},
  {id: 'deck.add-tools', page: 'deck', name: 'the cards to add'},
  {id: 'deck.save-as', page: 'deck', name: 'Save as deck'},
  {id: 'deck.remove-all', page: 'deck', name: 'Remove all'},
  {id: 'deck.group', page: 'deck', name: 'Group same cards'},
  // (says that nothing shuffles the deck: the player finds that out by himself in chapter 3, so it isn't handed out before)
  {id: 'deck.shuffle', page: 'deck', name: 'Add a shuffle rule', guide: 'the-deck-page/the-cards/nothing-shuffles-this-deck-yet'},
  {id: 'deck.card', page: 'deck', name: 'the card you picked'},
  {id: 'deck.decks', page: 'deck', name: 'Decks'},
  // (its parts: "deck.part:values")
  {id: 'deck.part', page: 'deck', name: 'the part {}'},
  {id: 'deck.counts', page: 'deck', name: 'how many there are'},
  // What every card has: "deck.value:rank" is one of them, "deck.open:rank" opens it, "deck.number:Ace" is what this choice of it counts as
  {id: 'deck.add-value', page: 'deck', name: 'Add a value'},
  {id: 'deck.value', page: 'deck', name: '{}'},
  {id: 'deck.open', page: 'deck', name: '{}', whole: ALWAYS},
  {id: 'deck.value-settings', page: 'deck', name: 'the name of a value'},
  {id: 'deck.number', page: 'deck', name: 'the number of the {}', find: '[data-focus^="cardColumn:"] [aria-label="Number of {}"]', whole: '.deck-page .choice-number'},
  {id: 'deck.choices', page: 'deck', name: 'Add Choice'},
  // (the words above the values, and the table of every card)
  {id: 'deck.values-help', page: 'deck', name: 'Table of every card'},
  // A value of the game's own ("deck.open:Points" opens it): what every card gets, which cards get something else (of the exceptions "1" is the first, "new" one that doesn't say yet for which cards), and its look on the card
  // (each of them by the name of its value: "deck.every:Points", "deck.exception-when:Points|1")
  {id: 'deck.every', page: 'deck', card: 'deck.open', name: 'Value for every card', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.every"]', whole: '.deck-page .card-value:has([data-place="deck.every"])'},
  {id: 'deck.exceptions', page: 'deck', name: 'the exceptions'},
  {id: 'deck.add-exception', page: 'deck', card: 'deck.open', name: 'Add Exception', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.add-exception"]', whole: ALWAYS},
  {id: 'deck.exception-when', page: 'deck', card: 'deck.open', name: 'the box after “Cards where”', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.exception-when:{}"]', whole: ALWAYS},
  {id: 'deck.exception-value', page: 'deck', card: 'deck.open', name: 'the box after “get”', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.exception-value:{}"]', whole: ALWAYS},
  {id: 'deck.remove-exception', page: 'deck', card: 'deck.open', name: 'the × of the exception', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.remove-exception:{}"]', whole: ALWAYS},
  {id: 'deck.delete-value', page: 'deck', card: 'deck.open', name: 'the bin of {}', whole: ALWAYS},
  {id: 'deck.show-value', page: 'deck', card: 'deck.open', name: 'Show it on the card', find: ':has(> [data-place="deck.open:{}"]) [data-place="deck.show-value"]', whole: '[data-place="deck.show-value"]'},
  {id: 'looks.all', page: 'deck', name: 'the look you like best', whole: ALWAYS},
  {id: 'deck.on-card', page: 'deck', name: 'your card'},
  {id: 'deck.change-look', page: 'deck', name: 'Change look'},
  {id: 'deck.look-settings', page: 'deck', name: 'the settings of a look'},
  {id: 'decks.use', page: 'deck', name: 'Use this deck', whole: ALWAYS},
  {id: 'decks.sure', page: 'deck', name: 'Use this deck', whole: ALWAYS},

  // A column, in the row of a player by its number: "players.perspective:1" is the second one's
  {id: 'players.role', page: 'players', name: 'Role', find: '[data-focus="player:{}"] .mat-column-role mat-form-field', whole: '.mat-column-role'},
  {id: 'players.description', page: 'players', name: 'Description', find: '[data-focus="player:{}"] .mat-column-description mat-form-field', whole: 'app-edit-players .mat-column-description'},
  {id: 'players.perspective', page: 'players', name: 'Perspective', find: '[data-focus="player:{}"] .mat-column-side mat-form-field', whole: '.mat-column-side'},
  {id: 'players.add', page: 'players', name: 'Add Player'},
  {id: 'players.remove', page: 'players', name: 'Delete', last: true, whole: '.mat-column-delete'},
  {id: 'players.more', page: 'players', name: 'More'},

  {id: 'variables.add', page: 'variables', name: 'Add Variable', guide: 'variables'},
  // The card of a variable by its number in the game file: "variables.row:2" opens it, "variables.start:2" is a box in it
  {id: 'variables.row', page: 'variables', name: '{}', find: '[data-focus="variable:{}"] > [data-place^="variables.row:"]', whole: '[data-place^="variables.row:"]'},
  {id: 'variables.name', page: 'variables', card: 'variables.row', name: 'Name', find: '[data-focus="variable:{}"] [data-place="variables.name"]', whole: '[data-place="variables.name"]'},
  {id: 'variables.duplicate', page: 'variables', card: 'variables.row', name: 'Duplicate', find: '[data-focus="variable:{}"] [data-place="variables.duplicate"]', whole: '[data-place="variables.duplicate"]'},
  {id: 'variables.delete', page: 'variables', card: 'variables.row', name: 'Delete', find: '[data-focus="variable:{}"] [data-place="variables.delete"]', whole: '[data-place="variables.delete"]'},
  {id: 'variables.shown-as', page: 'variables', card: 'variables.row', name: 'Shown as', find: '[data-focus="variable:{}"] [data-place="variables.shown-as"]', whole: '[data-place="variables.shown-as"]'},
  {id: 'variables.type', page: 'variables', card: 'variables.row', name: 'Type', find: '[data-focus="variable:{}"] [data-place="variables.type"]', whole: '[data-place="variables.type"]'},
  {id: 'variables.belongs-to', page: 'variables', card: 'variables.row', name: 'Belongs to', find: '[data-focus="variable:{}"] [data-place="variables.belongs-to"]', whole: '[data-place="variables.belongs-to"]'},
  {id: 'variables.start', page: 'variables', card: 'variables.row', name: 'Starting value', find: '[data-focus="variable:{}"] [data-place="variables.start"]', whole: '[data-place="variables.start"]'},
  {id: 'variables.formula', page: 'variables', name: 'a formula', find: '.variables-body app-formula-switch'},
  {id: 'variables.ask', page: 'variables', card: 'variables.row', name: 'Ask when the game starts', find: '[data-focus="variable:{}"] [data-place="variables.ask"]', whole: '[data-place="variables.ask"]'},
  {id: 'variables.limits', page: 'variables', card: 'variables.row', name: 'Limit what players can choose', find: '[data-focus="variable:{}"] [data-place="variables.limits"]', whole: '[data-place="variables.limits"]'},
  {id: 'variables.seen-by', page: 'variables', card: 'variables.row', name: 'Who can see it', find: '[data-focus="variable:{}"] [data-place="variables.seen-by"] .mat-mdc-text-field-wrapper', whole: '[data-place="variables.seen-by"]'},

  // How the game looks for everybody (the rows of the picker; a player's own look has the same ones in the top bar)
  {id: 'look.theme', page: 'look', name: 'one of the themes', find: 'app-look-page [data-place="look.theme"]'},
  {id: 'look.table', page: 'look', name: 'one of the tables', find: 'app-look-page [data-place="look.table"]'},
  {id: 'look.back', page: 'look', name: 'one of the card backs', find: 'app-look-page [data-place="look.back"]'},
  {id: 'look.face', page: 'look', name: 'one of the card faces', find: 'app-look-page [data-place="look.face"]'},
  {id: 'look.own', page: 'look', name: 'a table of your own', find: 'app-look-page .own-option'},
  {id: 'look.more', page: 'look', name: 'More', find: 'app-look-page .page-more'},
  {id: 'look.preview', page: 'look', name: 'the small picture', guide: 'look-and-sound/table-and-cards/preview'},

  // The game in words, for people
  {id: 'about.what', page: 'about', name: 'What the game is'},
  {id: 'about.how', page: 'about', name: 'How to play'},
  {id: 'about.preview', page: 'about', name: 'What players see'},

  // What the builder can do beyond the basics, one card each ("features.feature:variables")
  {id: 'features.feature', page: 'features', name: '{}'},
  {id: 'features.switch', page: 'features', name: 'Switch on', find: '[data-feature="{}"] .switch', whole: ALWAYS},

  // Who may move which card by hand: what counts for everything, then the lines ("permissions.effect:0" is the first one's)
  {id: 'permissions.default', page: 'permissions', name: 'what counts when no line fits'},
  {id: 'permissions.deny', page: 'permissions', name: 'Deny every move', whole: ALWAYS},
  {id: 'permissions.add', page: 'permissions', name: 'Add Line'},
  {id: 'permissions.line', page: 'permissions', name: 'this line', find: '[data-focus="permission:{}"]', whole: ALWAYS},
  {id: 'permissions.effect', page: 'permissions', name: 'Effect', find: '[data-focus="permission:{}"] [data-place="permissions.effect"]', whole: '[data-place="permissions.effect"]'},
  {id: 'permissions.players', page: 'permissions', name: 'Players', find: '[data-focus="permission:{}"] [data-place="permissions.players"]', whole: '[data-place="permissions.players"]'},
  {id: 'permissions.moving', page: 'permissions', name: 'Moving', find: '[data-focus="permission:{}"] [data-place="permissions.moving"]', whole: '[data-place="permissions.moving"]'},
  {id: 'permissions.cells', page: 'permissions', name: 'the button under Cells', find: '[data-focus="permission:{}"] .cells-btn', whole: '[data-place="permissions.cells"]'},
  // (the small board that button opens, in the line itself: "permissions.cell:0|8")
  {id: 'permissions.cell', page: 'permissions', name: 'cell {}', find: '[data-focus="permission:{}"] [data-place="board.cell:{}"]', whole: ALWAYS},
  {id: 'permissions.when', page: 'permissions', name: 'Only when', find: '[data-focus="permission:{}"] [data-place="permissions.when"]', whole: '[data-place="permissions.when"]'},
  {id: 'permissions.reason', page: 'permissions', name: 'When a card can’t be played, say', find: '[data-focus="permission:{}"] [data-place="permissions.reason"]', whole: '[data-place="permissions.reason"]'},
  {id: 'permissions.note', page: 'permissions', name: 'Note', find: '[data-focus="permission:{}"] [data-place="permissions.note"]', whole: '[data-place="permissions.note"]'},
  {id: 'permissions.copy', page: 'permissions', name: 'Duplicate line', find: '[data-focus="permission:{}"] [data-place="permissions.copy"]', whole: '[data-place="permissions.copy"]'},
  {id: 'permissions.delete', page: 'permissions', name: 'Delete line', find: '[data-focus="permission:{}"] [data-place="permissions.delete"]', whole: '[data-place="permissions.delete"]'},
  {id: 'permissions.when-words', page: 'permissions', name: 'the words of this formula'},
  {id: 'permissions.formula', page: 'permissions', name: 'a formula', find: '.permissions-body app-formula-switch'},
  {id: 'permissions.each', page: 'permissions', name: 'For each row'},
  {id: 'permissions.visibility', page: 'permissions', name: 'Visibility choices'},
  {id: 'permissions.order', page: 'permissions', name: 'the order of the lines', find: '[data-place="permissions.order"], .permissions-body .drag-handle'},
  {id: 'permissions.findings', page: 'permissions', name: 'what the checks say'},
  {id: 'permissions.panel', page: 'permissions', name: 'Side panel', guide: 'move-permissions/the-board-beside-the-lines', whole: 'app-rules-board[data-beside="permissions"], [data-place="permissions.panel"]'},

  // The clocks of the game, one card each by its place in the list: "timers.time:0" is the first one's
  {id: 'timers.add', page: 'timers', name: 'New timer'},
  {id: 'timers.examples', page: 'timers', name: 'a timer to start from'},
  {id: 'timers.name', page: 'timers', name: 'the name of the timer', find: '[data-focus="timer:{}"] [data-place="timers.name"]', whole: '[data-place="timers.name"]'},
  {id: 'timers.tools', page: 'timers', name: 'Duplicate'},
  {id: 'timers.remove', page: 'timers', name: 'Remove the timer', find: '[data-focus="timer:{}"] [data-place="timers.remove"]', whole: '[data-place="timers.remove"]'},
  {id: 'timers.time', page: 'timers', name: 'How long', find: '[data-focus="timer:{}"] [data-place="timers.time"] .field', whole: '[data-place="timers.time"]'},
  {id: 'timers.host', page: 'timers', name: 'The host can choose another time'},
  {id: 'timers.whose', page: 'timers', name: 'Whose'},
  {id: 'timers.where', page: 'timers', name: 'Where', find: '[data-focus="timer:{}"] [data-place="timers.where"]', whole: '[data-place="timers.where"]'},
  // ("timers.at:0|middle": one of the places the first one can be shown at)
  {id: 'timers.at', page: 'timers', name: '{}', find: '[data-focus="timer:{}"] [data-place="timers.where"] [data-is="{}"]', whole: ALWAYS},
  {id: 'timers.look', page: 'timers', name: 'Looks like', find: '[data-focus="timer:{}"] [data-place="timers.look"]', whole: '[data-place="timers.look"]'},
  {id: 'timers.figure', page: 'timers', name: 'Icon'},
  {id: 'timers.colors', page: 'timers', name: 'Colors'},
  {id: 'timers.size', page: 'timers', name: 'Size'},
  {id: 'timers.last', page: 'timers', name: 'Its last seconds'},
  {id: 'timers.shown-as', page: 'timers', name: 'Shown as'},
  {id: 'timers.end', page: 'timers', name: 'what its end does'},
  {id: 'timers.formulas', page: 'timers', name: 'what formulas read of it'},

  // The checks: what is wrong, with a button that goes there (tips are only ideas)
  {id: 'checks.finding', page: 'checks', name: 'what is wrong'},
  {id: 'checks.go', page: 'checks', name: 'Go to'},
  {id: 'checks.safe', page: 'checks', name: 'Mark as safe'},
  {id: 'checks.approve', page: 'checks', name: 'It’s right'},
  {id: 'checks.tips', page: 'checks', name: 'the tips', guide: 'checking-your-game/tips'},

  {id: 'buttons.add', page: 'buttons', name: 'Add an action'},
  {id: 'buttons.row', page: 'buttons', name: 'this button', find: '[data-focus="button:{}"]', whole: ALWAYS},
  // (of one button, by its place in the list: "buttons.name:0"; without it, the newest)
  {id: 'buttons.name', page: 'buttons', name: 'Name', find: '[data-focus="button:{}"] [data-place="buttons.name"]', last: true, whole: '[data-place="buttons.name"]'},
  {id: 'buttons.description', page: 'buttons', name: 'Description', find: '[data-focus="button:{}"] [data-place="buttons.description"]', last: true, whole: '[data-place="buttons.description"]'},
  {id: 'buttons.visible-to', page: 'buttons', name: 'Visible to', find: '[data-focus="button:{}"] [data-place="buttons.visible-to"]', last: true, whole: '[data-place="buttons.visible-to"]'},
  {id: 'buttons.visible-formula', page: 'buttons', name: 'a formula', find: '[data-place="buttons.visible-to"] .mat-mdc-form-field-icon-suffix', last: true},
  {id: 'buttons.starts-with', page: 'buttons', name: 'Starts with', last: true},
  {id: 'buttons.bots', page: 'buttons', name: 'Bots press it', last: true},
  {id: 'buttons.shown', page: 'buttons', name: 'Shown', last: true},
  {id: 'buttons.usable', page: 'buttons', name: 'Usable', find: '[data-focus="button:{}"] [data-place="buttons.usable"]', whole: '[data-place="buttons.usable"]'},
  {id: 'buttons.otherwise', page: 'buttons', name: 'Otherwise'},
  {id: 'buttons.when', page: 'buttons', name: 'Shown / available when', find: '.mat-column-availableWhen', last: true},
  {id: 'buttons.asks', page: 'buttons', name: 'Ask for cards', last: true},
  {id: 'buttons.duplicate', page: 'buttons', name: 'Duplicate', find: '[data-focus="button:{}"] [data-place="buttons.duplicate"]', last: true, whole: '[data-place="buttons.duplicate"]'},
  {id: 'buttons.delete', page: 'buttons', name: 'Delete', find: '[data-focus="button:{}"] [data-place="buttons.delete"]', last: true, whole: '[data-place="buttons.delete"]'},

  {id: 'rules.add', page: 'rules', name: 'New rule', guide: 'rules', last: true},
  // A rule or a part of it, by its place in the game file after "/rules": "/2", "/2/triggers/0", "/2/actions/1/rule"
  {id: 'rules.part', page: 'rules', name: 'this rule', find: '[data-focus="/rules{}"]', whole: ALWAYS},
  // (a folded rule: this line opens it)
  {id: 'rules.closed', page: 'rules', name: 'this rule', find: '[data-focus="/rules{}"] > .summary', whole: ALWAYS},
  // What a rule is made of. `{}`: the rule or the step it is in, as in rules.part ("/0", "/0/actions/1"), then which setting of it
  {id: 'rules.name', page: 'rules', card: 'rules.closed', name: 'Name this rule', find: '[data-focus="/rules{}"] .rule-description', whole: '.rules-page .rule-description'},
  {id: 'rules.fold', page: 'rules', card: 'rules.closed', name: 'Fold rule', find: '[data-focus="/rules{}"] .fold-btn', whole: '.rules-page .fold-btn'},
  {id: 'rules.finish-first', page: 'rules', card: 'rules.closed', name: 'Finish first', find: '[data-focus="/rules{}"] .finish-first-btn:not(.otherwise-btn)', whole: '.rules-page .finish-first-btn:not(.otherwise-btn)'},
  {id: 'rules.otherwise', page: 'rules', card: 'rules.closed', name: 'Otherwise', find: '[data-focus="/rules{}"] .otherwise-btn', whole: '.rules-page .otherwise-btn'},
  {id: 'rules.add-when', page: 'rules', card: 'rules.closed', name: 'When', find: '[data-focus="/rules{}"] > .steps > .add-steps > .cat-trigger', whole: '.rules-page .add-step-btn.cat-trigger'},
  {id: 'rules.add-do', page: 'rules', card: 'rules.closed', name: 'Do', find: '[data-focus="/rules{}"] > .steps > .add-steps > .cat-action', whole: '.rules-page .add-step-btn.cat-action'},
  {id: 'rules.add-if', page: 'rules', card: 'rules.closed', name: 'If (inner rule)', find: '[data-focus="/rules{}"] > .steps > .add-steps > .cat-condition', whole: '.rules-page .add-step-btn.cat-condition'},
  // (the same button in an inner rule)
  {id: 'rules.add-condition', page: 'rules', card: 'rules.closed', name: 'Condition', find: '[data-focus="/rules{}"] > .steps > .add-steps > .cat-trigger', whole: ALWAYS},
  {id: 'rules.trigger', page: 'rules', card: 'rules.closed', name: 'the list after When', find: '[data-focus="/rules{}"] .trigger-select', whole: '.rules-page .trigger-select'},
  {id: 'rules.step', page: 'rules', card: 'rules.closed', name: 'the list after Do', find: '[data-focus="/rules{}"] .action-select', whole: '.rules-page .action-select'},
  {id: 'rules.option', page: 'rules', card: 'rules.closed', name: '+ Option', find: '[data-focus="/rules{}"] .add-param-btn', whole: '.rules-page .add-param-btn'},
  {id: 'rules.setting', page: 'rules', card: 'rules.closed', name: 'the name of the option', find: '[data-focus="/rules{}"] .param-item:nth-child({}) .param-select', whole: '.rules-page .param-select'},
  {id: 'rules.value', page: 'rules', card: 'rules.closed', name: 'the box of the option', find: '[data-focus="/rules{}"] .param-item:nth-child({}) .value-field', whole: '.rules-page .value-field'},
  {id: 'rules.remove-option', page: 'rules', card: 'rules.closed', name: 'the × of the option', find: '[data-focus="/rules{}"] .param-item:nth-child({}) .remove-param-btn', whole: '.rules-page .remove-param-btn'},
  {id: 'rules.formula', page: 'rules', card: 'rules.closed', name: 'a formula', find: '[data-focus="/rules{}"] app-formula-switch', whole: '.rules-page app-formula-switch'},
  {id: 'rules.look', page: 'rules', card: 'rules.closed', name: '+ Effect', find: '[data-focus="/rules{}"] app-looks', whole: '.rules-page app-looks'},
  {id: 'rules.copy-step', page: 'rules', card: 'rules.closed', name: 'Duplicate', find: '[data-focus="/rules{}"] .mini-btn:not(.remove)', whole: '.rules-page .item-buttons:not(.wide, .narrow) > .mini-btn:not(.remove), .rules-page .step-buttons > .mini-btn:not(.remove)'},
  {id: 'rules.remove-step', page: 'rules', card: 'rules.closed', name: 'Remove', find: '[data-focus="/rules{}"] .mini-btn.remove', whole: '.rules-page .mini-btn.remove'},
  // An inner rule by its own place ("/2/actions/0/rule"): its buttons stand beside it
  {id: 'rules.copy-inner', page: 'rules', card: 'rules.closed', name: 'Duplicate', find: '.inner-rule:has(> app-rule > [data-focus="/rules{}"]) > .item-buttons.wide > .mini-btn:not(.remove)', whole: '.rules-page .item-buttons.wide > .mini-btn:not(.remove)'},
  {id: 'rules.remove-inner', page: 'rules', card: 'rules.closed', name: 'Remove', find: '.inner-rule:has(> app-rule > [data-focus="/rules{}"]) > .item-buttons.wide > .mini-btn.remove', whole: ALWAYS},
  {id: 'rules.add-here', page: 'rules', name: '+ add here', find: '.rules-page .add-here'},
  {id: 'rules.who-won', page: 'rules', card: 'rules.closed', name: 'Who won?', find: '[data-focus="/rules{}"] app-who-won > mat-form-field', whole: '.rules-page app-who-won'},
  {id: 'rules.winner', page: 'rules', card: 'rules.closed', name: 'the box of the winner', find: '[data-focus="/rules{}"] app-who-won .value-field', whole: ALWAYS},
  {id: 'rules.winner-formula', page: 'rules', card: 'rules.closed', name: 'fx', find: '[data-focus="/rules{}"] app-who-won app-formula-switch button', whole: ALWAYS},
  {id: 'rules.duplicate', page: 'rules', name: 'Duplicate rule'},
  {id: 'rules.delete', page: 'rules', name: 'Delete rule'},
  {id: 'rules.new-action', page: 'rules', name: 'New player action', guide: 'player-actions/add-an-action'},
  {id: 'rules.new-variable', page: 'rules', name: 'New variable', guide: 'variables'},
  {id: 'rules.new-timer', page: 'rules', name: 'New timer', guide: 'timers/four-to-start-from'},
  {id: 'rules.pick-cell', page: 'rules', name: 'the grid'},
  {id: 'rules.board-done', page: 'rules', name: 'Done', whole: ALWAYS},
  {id: 'rules.words', page: 'rules', name: 'the words of this rule'},
  {id: 'rules.panel', page: 'rules', name: 'Side panel', guide: 'reading-a-rule/the-side-panel-beside-the-rules', whole: 'app-rules-board[data-beside="rules"], [data-place="rules.panel"]'},

  // Before the game starts: the seats (by the player's number), and what the host can do
  {id: 'lobby.help', page: TABLE, name: 'what to do'},
  {id: 'lobby.sit', page: TABLE, name: 'Sit here', find: '[data-seat="{}"] [data-act="Sit here"]', whole: ALWAYS},
  {id: 'lobby.seat', page: TABLE, name: 'seat {}', find: 'app-lobby-seats [data-seat="{}"]', whole: ALWAYS},
  {id: 'lobby.add-bot', page: TABLE, name: 'Add a bot', find: '[data-seat="{}"] [data-act="Add a bot"]', whole: '[data-act="Add a bot"]'},
  {id: 'lobby.fill', page: TABLE, name: 'Bots in all free seats'},
  {id: 'lobby.start-anyway', page: TABLE, name: 'Start anyway', whole: ALWAYS},
  // Which way we play ("lobby.variant:boom", "lobby.variant:game": the game itself)
  {id: 'lobby.variant', page: TABLE, name: '', whole: '.lobby-variants'},
  // (what the host can choose before the game starts, also how long a clock runs)
  {id: 'lobby.options', page: TABLE, name: 'Options'},
  {id: 'lobby.invite', page: TABLE, name: 'Invite friends'},
  {id: 'lobby.how', page: TABLE, name: 'How to play'},
  {id: 'lobby.how-close', page: TABLE, name: 'the × of these rules', find: 'app-how-to-play app-dialog-header button', whole: ALWAYS},
  {id: 'lobby.seat-players', page: TABLE, name: 'Seat players'},
  {id: 'lobby.bots', page: TABLE, name: 'Bots'},
  {id: 'lobby.settings', page: TABLE, name: 'the settings of the seats', find: 'app-seat-settings'},
  {id: 'seats.bots', page: TABLE, name: 'the seats and their bots'},
  {id: 'seats.who', page: TABLE, name: 'Assign to Player', find: '[data-participant="{}"] mat-form-field', whole: ALWAYS},
  {id: 'seats.save', page: TABLE, name: 'Save & Apply', whole: ALWAYS},
  {id: 'table.start', page: TABLE, name: 'Start game', whole: ALWAYS},
  {id: 'table.bots', page: TABLE, name: 'Play against bots'},
  {id: 'table.button', page: TABLE, name: '{}', whole: ALWAYS},
  {id: 'table.cell', page: TABLE, name: 'cell {}', find: 'app-play-game [data-cell-id="{}"]', whole: ALWAYS},
  {id: 'table.card', page: TABLE, name: 'the last card in cell {}', find: 'app-play-game [data-cell-id="{}"] .placed:last-of-type', whole: ALWAYS},
  {id: 'table.clock', page: TABLE, name: 'the clock', find: 'app-play-game app-clock-face', whole: ALWAYS},
  {id: 'table.place-as', page: TABLE, name: 'Place as'},
  {id: 'table.notes', page: TABLE, name: 'the notes about this game'},
  {id: 'table.host', page: TABLE, name: 'the Host panel', find: '.panel-host'},
  {id: 'table.host-tools', page: TABLE, name: 'what the host can do'},
  {id: 'table.hint', page: TABLE, name: 'Hint'},
  {id: 'table.turn', page: TABLE, name: 'the turn bar', find: '.turn-banner'},
  {id: 'table.side', page: TABLE, name: 'the side of the table', find: '.dock-col'},
  {id: 'table.players', page: TABLE, name: 'Players', find: '.panel-players'},
  {id: 'table.variables', page: TABLE, name: 'Variables', find: '.panel-variables'},
  {id: 'table.log', page: TABLE, name: 'Table log', find: '.panel-log'},
  {id: 'table.panels', page: TABLE, name: 'the panels button'},
  {id: 'table.layout', page: TABLE, name: 'how the table is laid out'},
  {id: 'table.install', page: TABLE, name: 'the app of its own', find: 'app-install-offer'},
  {id: 'table.show', page: TABLE, name: '{}'},
  {id: 'table.widget', page: TABLE, name: '{}', find: '[data-widget="{}"]'},
  // While the panels on the table can be moved: the note with Done, and what one of them has then
  {id: 'table.arrange', page: TABLE, name: 'Move and resize…'},
  {id: 'table.arranging', page: TABLE, name: 'Done', find: '.arrange-note', whole: ALWAYS},
  {id: 'table.widget-size', page: TABLE, name: 'its corner', find: '.resize-handle', whole: ALWAYS},
  {id: 'table.widget-clear', page: TABLE, name: 'how see-through it is', find: '.widget-tools input', whole: ALWAYS},
  {id: 'table.widget-off', page: TABLE, name: 'Take it off the table', find: '.widget-tools .tool-btn:last-child', whole: ALWAYS},
  {id: 'table.play-as', page: TABLE, name: 'Play as'},
  {id: 'table.again', page: TABLE, name: 'Play again', whole: ALWAYS},
  {id: 'table.result', page: TABLE, name: 'Game over: show result', whole: ALWAYS},
  {id: 'table.see', page: TABLE, name: 'See the table', whole: ALWAYS},
];

const byId = new Map(PLACES.map(place => [place.id, place]));

/** "board.cell:7" → the place board.cell, and which one: "7". */
export function splitPlace(ref: string): { id: string, which: string } {
  const colon = ref.indexOf(':');
  return colon < 0 ? {id: ref, which: ''} : {id: ref.slice(0, colon), which: ref.slice(colon + 1)};
}

export function placeOf(ref: string): Place | null {
  return byId.get(splitPlace(ref).id) ?? null;
}

/** The place that opens the card it stands in, or null: it stands in none (or nobody says in which). */
export function cardAround(ref: string): string | null {
  const card = placeOf(ref)?.card, [which] = splitPlace(ref).which.split('|');
  return card && which ? `${card}:${which.replace(/^(\/\d+)\/.*/, '$1')}` : null;
}

/** What a person reads for it: "cell 7", "Round" (what its own mark on the page says). A control without words of its own in the list says them itself. */
export function placeName(ref: string, element: HTMLElement | null = findPlace(ref)): string {
  const name = placeOf(ref)?.name ?? '', {id, which} = splitPlace(ref), worn = splitPlace(element?.dataset['place'] ?? '');
  return name ? name.replace('{}', () => worn.id === id && worn.which || which.split('|').at(-1)!) : element?.getAttribute('aria-label') ?? element?.textContent?.trim() ?? '';
}

const quoted = (text: string) => text.replaceAll('\\', '\\\\').replaceAll('"', '\\"');

/**
 * How the page finds it. (A place in two steps has a bar between them: "rules.value:/0/actions/0|2", its second setting. Without a
 * word which one it is any of them: "rules.value".)
 */
export function placeSelector(ref: string): string {
  const which = splitPlace(ref).which.split('|'), place = placeOf(ref);
  if (!which[0] && place?.find?.includes('{}')) return wholeSelector(place);
  return place?.find?.replace(/{}/g, () => quoted(which.shift() ?? '')) ?? `[data-place="${quoted(ref)}"]`;
}

/** Everything of it that is on a page, for a style sheet; `but`: those of its kind that are left ("board.tool" but "Name"). */
export function wholeSelector(place: Place, but: readonly string[] = []): string {
  const whole = place.whole === ALWAYS ? undefined : place.whole;
  if (whole || place.find) return whole ?? place.find!.replace(/="([^"{]*){}"/g, (_, start) => start ? `^="${start}"` : '');
  return `[data-place="${place.id}"], [data-place^="${place.id}:"]` + but.map(which => `:not([data-place="${quoted(`${place.id}:${which}`)}"])`).join('');
}

/** Something a person could see: it has a size and is not hidden. (It may still have to be scrolled to.) */
export function isShown(element: HTMLElement): boolean {
  const box = element.getBoundingClientRect();
  return box.width > 0 && box.height > 0 && getComputedStyle(element).visibility !== 'hidden';
}

/** What it reads, without its icons. */
function wordsOf(element: HTMLElement): string {
  const copy = element.cloneNode(true) as HTMLElement;
  copy.querySelectorAll('mat-icon, mat-pseudo-checkbox').forEach(icon => icon.remove());
  return copy.textContent!.trim();
}

/** The place on the page as it is now, or null when it isn't there. */
export function findPlace(ref: string): HTMLElement | null {
  let shown = Array.from(document.querySelectorAll<HTMLElement>(placeSelector(ref))).filter(isShown);
  if (placeOf(ref)?.says) {
    // ("Play a card" is "Play a card (Manual)" in the list of triggers)
    const which = splitPlace(ref).which;
    shown = shown.filter(element => wordsOf(element).replace(/ \(.*\)$/, '') === which);
  }
  return (placeOf(ref)?.last ? shown.at(-1) : shown[0]) ?? null;
}
