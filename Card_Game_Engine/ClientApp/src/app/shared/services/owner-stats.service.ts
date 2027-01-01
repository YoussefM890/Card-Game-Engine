import {inject, Injectable} from '@angular/core';
import {AppState} from './app-state.service';
import {OwnerService} from './owner.service';

/** How much goes on at one moment, or the most at once in a stretch of the curve. */
export interface Moment {
  /** Seconds since 1970, as every time from the numbers. */
  at: number;
  people: number;
  rooms: number;
  playing: number;
  building: number;
  chats: number;
}

export interface OpenRoom {
  number: number;
  since: string;
  title: string | null;
  way: string | null;
  people: number;
  seated: number;
  bots: number;
  playing: boolean;
  ended: boolean;
  /** Games started in it so far. */
  games: number;
}

export interface PeopleCount {
  visits: number;
  people: number;
  new: number;
  phones: number;
  /** Visits that opened the builder. */
  built: number;
  /** Visits that came at least so far: the page, a room, a game started, a game ended. */
  steps: number[];
}

export interface PlayedGame {
  title: string;
  library: boolean;
  started: number;
  finished: number;
  left: number;
  /** How long one that was finished took, on average. */
  seconds: number | null;
  friends: number;
  bots: number;
}

/** What the file of the numbers says of itself. */
export interface StatsFile {
  problem: string | null;
  lost: number;
  bytes: number;
  since: number | null;
}

export interface NowStats {
  now: Moment;
  /** How many learn with Sam: as many as LearnerStats.here. Their rooms aren't among the others, but for the last chapter's. */
  learning: number;
  rooms: OpenRoom[];
  state: AppState;
  file: StatsFile;
  today: { people: PeopleCount | null, rooms: number, games: number };
  /** Errors nobody has marked as done. */
  problems: number;
  /** Notes nobody has looked at. */
  notes: number;
}

/** How a chat with the AI ended: with a game, with an answer that failed, or neither. Or: somebody said that an answer in it didn't help. */
export type ChatEnd = 'game' | 'failed' | 'nothing' | 'unhelpful';

/** How many answers of one AI were said to be helpful, and how many not. */
export interface HelpfulCount {
  provider: string;
  model: string | null;
  up: number;
  down: number;
}

/** What an answer took; null: its provider doesn't tell. */
export interface TokenCount {
  in: number | null;
  out: number | null;
  cacheWritten: number | null;
  cacheRead: number | null;
}

/** A saved chat with the AI, for the list. */
export interface SavedChat extends TokenCount {
  id: number;
  at: number;
  /** When its last answer ended. */
  until: number;
  /** Messages of the person. */
  said: number;
  /** Requests to the AI, also those the app made by itself. */
  answers: number;
  failures: number;
  provider: string;
  model: string | null;
  /** Whose key paid; null: there is none. */
  payer: 'own' | 'ours' | null;
  game: boolean;
  /** Its last answer failed. */
  failed: boolean;
  /** The game that came out of it and was put at a table. */
  hash: string | null;
  title: string | null;
  played: number;
  /** How the person began. */
  first: string | null;
  /** Answers with a thumb up, and down. */
  up: number;
  down: number;
}

/** One answer of the AI in a chat. */
export interface ChatAnswer {
  id: number;
  at: number;
  seconds: number;
  phase: string;
  provider: string;
  payer: 'own' | 'ours' | null;
  usage: TokenCount & { model: string | null };
  end: 'Whole' | 'TooLong' | 'Stopped' | 'Failed';
  /** It holds a game. */
  game: boolean;
  error: string | null;
  /** What the person wrote (null: the app asked by itself). */
  said: string | null;
  reply: string;
  /** Whether it helped (null: nobody said so). */
  thumb: { at: number, up: boolean, reasons: string[], note: string | null } | null;
}

/** How a game came to be. */
export type MadeSource = 'ai' | 'built' | 'import' | 'copy';

/** A game somebody made and put at a table. */
export interface MadeGame {
  hash: string;
  first: number;
  /** When it was last put at a table. */
  at: number;
  title: string;
  source: MadeSource;
  /** The Library game it was made from. */
  library: string | null;
  chat: number | null;
  /** False: it was too big, only what is known of it is here. */
  kept: boolean;
  players: number;
  cards: number;
  rules: number;
  ways: number;
  /** Its own ones, that are not kept. */
  pictures: number;
  sounds: number;
  /** What the checker says; null: it couldn't look. */
  errors: number | null;
  warnings: number | null;
  findings: string[];
  rooms: number;
  played: number;
  finished: number;
}

export type ProblemKind = 'rule' | 'server' | 'page' | 'ai';

/** Something that went wrong, once, with how often. */
export interface AppProblem {
  id: number;
  kind: ProblemKind;
  text: string;
  detail: string | null;
  game: string | null;
  library: string | null;
  first: number;
  last: number;
  times: number;
  done: boolean;
}

/** What the owner switches, by its address. */
export type OwnerSwitch = 'ai' | 'new-rooms' | 'save-chats' | 'take-notes';

/** What somebody wrote with "Send a note". */
export interface WrittenNote {
  id: number;
  at: number;
  text: string;
  page: string;
  game: string | null;
  phone: boolean;
  /** The version of the app it was written in. */
  app: string;
  done: boolean;
}

/** Somebody who is in a chapter of the tutorial at this moment. */
export interface LearnsNow {
  /** As in Learner (null: not kept, they weren't told yet). */
  id: string | null;
  name: string | null;
  /** Its key; null: their page said nothing yet. */
  chapter: string | null;
  step: number;
  steps: number;
  since: number;
}

/** Somebody who learned with Sam, and how far they came. */
export interface Learner {
  id: string;
  name: string | null;
  first: number;
  last: number;
  /** The chapter they were in last (its key), at which step. */
  chapter: string;
  step: number;
  steps: number;
  /** Keys of the chapters they finished. */
  finished: string[];
  /** Other names that were used in the same browser, the newest first. */
  earlier: string[];
}

export interface LearnerStats {
  here: LearnsNow[];
  /** Who was there last comes first. */
  learners: Learner[];
  file: StatsFile;
}

export interface TimeStats {
  from: number;
  to: number;
  /** How many seconds one point of the curve stands for. */
  step: number;
  curve: Moment[];
  people: PeopleCount | null;
  before: PeopleCount | null;
  rooms: number;
  games: PlayedGame[];
  file: StatsFile;
}

/** v0.62: how the app is used, for its owner. */
@Injectable({providedIn: 'root'})
export class OwnerStatsService {
  private owner = inject(OwnerService);

  now(): Promise<NowStats> {
    const midnight = new Date();
    midnight.setHours(0, 0, 0, 0);
    return this.owner.call('GET', `stats/now?from=${Math.floor(midnight.getTime() / 1000)}`);
  }

  /** A message on everybody's screen ('' takes it away). */
  say(text: string): Promise<AppState> {
    return this.owner.call('PUT', 'stats/message', {text});
  }

  turn(what: OwnerSwitch, on: boolean): Promise<AppState> {
    return this.owner.call('PUT', `stats/${what}`, {on});
  }

  closeRoom(number: number): Promise<void> {
    return this.owner.call('DELETE', `stats/rooms/${number}`);
  }

  /** `from`: the titles of the Library games they were made from, by id. */
  made(most: number, source: MadeSource | null): Promise<{ games: MadeGame[], from: Record<string, string>, all: number, file: StatsFile }> {
    return this.owner.call('GET', `stats/made?most=${most}${source ? `&source=${source}` : ''}`);
  }

  /** The game itself, without its own pictures and sounds. */
  madeGame(hash: string): Promise<any> {
    return this.owner.call('GET', `stats/made/${hash}`);
  }

  deleteMade(hash: string): Promise<void> {
    return this.owner.call('DELETE', `stats/made/${hash}`);
  }

  chats(most: number, ended: ChatEnd | null): Promise<{ chats: SavedChat[], all: number, saves: boolean, days: number, helpful: HelpfulCount[], file: StatsFile }> {
    return this.owner.call('GET', `stats/chats?most=${most}${ended ? `&ended=${ended}` : ''}`);
  }

  chat(id: number): Promise<{ id: number, answers: ChatAnswer[] }> {
    return this.owner.call('GET', `stats/chats/${id}`);
  }

  /** The whole message the AI was sent for one answer (null: just what the person wrote). */
  sentToAi(chat: number, answer: number): Promise<{ text: string | null }> {
    return this.owner.call('GET', `stats/chats/${chat}/${answer}`);
  }

  deleteChat(id: number): Promise<void> {
    return this.owner.call('DELETE', `stats/chats/${id}`);
  }

  problems(): Promise<{ problems: AppProblem[], file: StatsFile }> {
    return this.owner.call('GET', 'stats/problems');
  }

  problemDone(id: number, is: boolean): Promise<void> {
    return this.owner.call('PUT', `stats/problems/${id}`, {is});
  }

  notes(): Promise<{ notes: WrittenNote[], takes: boolean, file: StatsFile }> {
    return this.owner.call('GET', 'stats/notes');
  }

  noteDone(id: number, is: boolean): Promise<void> {
    return this.owner.call('PUT', `stats/notes/${id}`, {is});
  }

  deleteNote(id: number): Promise<void> {
    return this.owner.call('DELETE', `stats/notes/${id}`);
  }

  learners(): Promise<LearnerStats> {
    return this.owner.call('GET', 'stats/learners');
  }

  deleteLearner(id: string): Promise<void> {
    return this.owner.call('DELETE', `stats/learners/${id}`);
  }

  overTime(days: number): Promise<TimeStats> {
    return this.owner.call('GET', `stats/over-time?days=${days}`);
  }
}
