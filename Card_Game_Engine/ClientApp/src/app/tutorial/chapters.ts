/** v0.63: the chapters by name, for the first page. Their steps are loaded only when one is played (chapters/index.ts). */
export interface ChapterCard {
  /** Its number, only to be read: the first is 1. Others can come between them, so whatever is kept goes by the key. */
  id: number;
  key: string;
  title: string;
  /** The card the player gets for it: hearts from the ace to the king, then spades, and the joker for the player's own game. */
  card: { rank: string, suit: string };
  /** It can be played. */
  ready?: boolean;
}

const RANKS = ['A', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K'], SUITS = ['♥', '♠', '♦', '♣'];
/** The card of the chapter that comes after `at` others. */
export const cardOf = (key: string, at: number): ChapterCard['card'] => key === 'own' ? {rank: 'Joker', suit: ''} : {rank: RANKS[at % RANKS.length], suit: SUITS[Math.floor(at / RANKS.length)]};

export const CHAPTERS: readonly ChapterCard[] = [
  {key: 'two', title: 'A table for two', ready: true},
  {key: 'joins', title: 'Sam joins', ready: true},
  {key: 'cheating', title: 'No cheating!', ready: true},
  {key: 'won', title: 'Who won?', ready: true},
  {key: 'three', title: 'First to three', ready: true},
  {key: 'yours', title: 'Make it yours', ready: true},
  {key: 'luck', title: 'Only luck is boring', ready: true},
  {key: 'twice', title: 'Sam plays twice', ready: true},
  {key: 'break', title: 'Break it on purpose', ready: true},
  {key: 'forever', title: 'Sam takes forever', ready: true},
  {key: 'beats', title: 'The ace lost!', ready: true},
  {key: 'sister', title: 'Sam brings his sister', ready: true},
  {key: 'deals', title: 'Sam’s finger hurts', ready: true},
  {key: 'power', title: 'Power cards', ready: true},
  {key: 'own', title: 'Your own game', ready: true},
].map((chapter, i) => ({...chapter, id: i + 1, card: cardOf(chapter.key, i)}));

const ifReady = (chapter?: ChapterCard) => chapter?.ready ? chapter : null;

/** The first one that isn't finished, when it can be played. */
export const nextChapter = (finished: ReadonlySet<string>, chapters = CHAPTERS) => ifReady(chapters.find(c => !finished.has(c.key)));

/** The one that stands behind this one, when it can be played. */
export const chapterAfter = (key?: string, chapters = CHAPTERS) => ifReady(chapters.find((_, i) => i > 0 && chapters[i - 1].key === key));

/** The whole collection: won, the next one, and which of them can be opened. */
export function collection(finished: ReadonlySet<string>, chapters = CHAPTERS) {
  const next = nextChapter(finished, chapters);
  return chapters.map(c => ({...c, done: finished.has(c.key), next: c === next, open: !!c.ready && (finished.has(c.key) || c === next)}));
}
