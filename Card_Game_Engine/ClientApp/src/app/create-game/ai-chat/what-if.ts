import type {AcceptedBoard, BoardChoice, MadeBoard} from "./ai-board";
import type {RequestParts} from "./ai-context";
import type {SettledQuestion} from "./ai-questions";

/*
    v0.46, the "what if" table (PO's idea, 2026-12-13; prototype in .planning/whatif): before anything is built, an
    AI writes the game's facts in a fixed form (assets/whatif/facts.md) and this program, with no AI, lists every
    case the rules must answer. Each case comes from the SHAPE of the form, never from a known game. A second AI
    step (assets/whatif/settle.md) settles the cases and asks the person the open ones.
*/

export interface WhatIfCase {
  id: number;
  /** The part of the facts it comes from ("place Hand", "action Pair"). */
  from: string;
  case: string;
}

const list = (v: any): any[] => Array.isArray(v) ? v : [];
const said = (v: any) => v !== null && v !== undefined && String(v).trim() !== '';
const first = (text: any): number | null => {
  const m = /\d+/.exec(String(text ?? ''));
  return m ? Number(m[0]) : null;
};
const yes = (v: any) => v === true || /^(yes|true)$/i.test(String(v ?? ''));

/** Every case the facts' rules must answer. */
export function whatIfCases(f: any): WhatIfCase[] {
  const out: WhatIfCase[] = [];
  const add = (from: string, text: string) => out.push({id: out.length + 1, from, case: text});
  f = f && typeof f === 'object' ? f : {};
  const places = list(f.places), phases = list(f.phases), actions = list(f.actions), numbers = list(f.numbers);
  const placeNames = places.map(p => p?.name), phaseNames = phases.map(p => p?.name), actionNames = actions.map(a => a?.name);
  const min: number | null = f.players?.min ?? null, max: number | null = f.players?.max ?? min;

  // Players
  if (!said(min)) add('players', 'How many players can play (fewest and most)?');
  if (said(min) && said(max) && max! > min!) add('players', `Does anything change between ${min} and ${max} players (cards each, places, who plays after whom, when it ends)?`);
  if (said(f.players?.teams)) add('players', `Teams (${f.players.teams}): what do partners share (score, cards, turns), and may they see each other's cards?`);

  // The deal: cards that do not divide
  const total: number | null = f.cards?.count ?? null;
  if (!said(total)) add('cards', 'How many cards are in the game in all?');
  for (const p of places.filter(p => p?.per === 'player' && /each|\d|all/i.test(String(p.start ?? '')))) {
    const each = /all/i.test(p.start) ? null : first(p.start);
    for (let n = min ?? 0; said(min) && n <= (max ?? min!); n++) {
      if (each !== null && said(total) && each * n > total!) add(`place ${p.name}`, `With ${n} players, ${each} cards each needs ${each * n} cards but the game has ${total}.`);
      if (each === null && said(total) && n > 0 && total! % n) add(`place ${p.name}`, `With ${n} players, ${total} cards do not divide evenly (${total! % n} left over): who gets the extra cards, and does it matter?`);
    }
  }

  // Dealer
  if (f.dealer && said(f.dealer.rules)) {
    if (!said(f.dealer.is)) add('dealer', 'Who is the dealer in the first round, and who in the next ones?');
    add('dealer', `The dealer ${f.dealer.rules}: does the same hold when the dealer is out, or in the last round?`);
  }

  // Places
  for (const p of places) {
    const taken = actions.filter(a => list(a.from).includes(p.name)), given = actions.filter(a => list(a.to).includes(p.name));
    if (!said(p.sees)) add(`place ${p.name}`, `Who sees the cards in ${p.name}?`);
    if (!said(p.start)) add(`place ${p.name}`, `What is in ${p.name} when the game starts?`);
    for (const a of taken) add(`place ${p.name}, action ${a.name}`, `${p.name} is empty${(first(a.cards) ?? 0) > 1 ? ` or has fewer than ${first(a.cards)} cards` : ''} when a player wants to ${a.name}: what happens?`);
    if (given.length && !taken.length && p.per === 'table') add(`place ${p.name}`, `Cards go to ${p.name} and nothing takes them back: do they ever return to the game (for example when another pile runs out)?`);
    if (!taken.length && !given.length && !/all|each|\d/.test(String(p.start ?? ''))) add(`place ${p.name}`, `No action moves a card to or from ${p.name}: what is it for?`);
    if (p.sees === 'owner' && p.per !== 'table') add(`place ${p.name}`, `${p.name} is hidden from the others: is it ever shown (at the end of a round, when a player is out)?`);
    // Cards that change hands: who sees them on the way and once they arrive
    for (const a of given.filter(a => list(a.from).some(from => from !== p.name)))
      if (p.sees !== 'everyone') add(`place ${p.name}, action ${a.name}`, `After ${a.name}, who sees the card now in ${p.name}, and did anyone see it on the way?`);
  }
  for (const seen of list(f.cardsSeen)) add('cards seen', `"${seen}": does it still hold once that card moves on (taken, given back, at the end of the round)?`);
  for (const a of actions) for (const name of [...list(a.from), ...list(a.to)])
    if (!placeNames.includes(name)) add(`action ${a.name}`, `${a.name} names "${name}", which is not among the places: where is that?`);

  // Phases: each needs an end, a next step, and somebody who can act
  phases.forEach((p, i) => {
    if (!said(p.endsWhen)) add(`phase ${p.name}`, `When does ${p.name} end?`);
    if (!said(p.then)) add(`phase ${p.name}`, `What comes after ${p.name}?`);
    else if (!phaseNames.includes(p.then) && !/round end|game end/i.test(p.then)) add(`phase ${p.name}`, `After ${p.name} comes "${p.then}", which is not among the phases.`);
    if (i > 0 && !phases.some(q => q.then === p.name)) add(`phase ${p.name}`, `No phase leads to ${p.name}: how does the game get there?`);
    for (const name of list(p.actions)) if (!actionNames.includes(name)) add(`phase ${p.name}`, `${p.name} allows "${name}", which is not among the actions: what does it do?`);
    if (p.who !== 'nobody' && !list(p.actions).length) add(`phase ${p.name}`, `${p.name} is for ${p.who}, but no action is listed: what do they do there?`);
    const mine = actions.filter(a => list(p.actions).includes(a.name));
    if (mine.length && mine.every(a => said(a.when))) add(`phase ${p.name}`, `In ${p.name} a player can do none of ${mine.map(a => a.name).join(', ')} (every one has a condition): what then? Do they pass, lose the turn, or is the game stuck?`);
    if (yes(p.waitsForAll)) {
      add(`phase ${p.name}`, `${p.name} waits for every player: what if one never does it? And what if a player is out, or has nothing to do?`);
      add(`phase ${p.name}`, `While ${p.name} waits for the others, may a player who is done still act (and undo being done)?`);
    }
  });
  for (const a of actions) if (phases.length && !phases.some(p => list(p.actions).includes(a.name)) && !yes(a.outOfTurn)) add(`action ${a.name}`, `In which phase may a player ${a.name}?`);

  // Actions
  for (const a of actions) {
    if (!said(a.who)) add(`action ${a.name}`, `Who may ${a.name}?`);
    if (a.must === true) add(`action ${a.name}`, `A player must ${a.name} but cannot (no fitting card, nothing to take): what happens?`);
    if (a.must === null || a.must === undefined) add(`action ${a.name}`, `Is ${a.name} a choice, or must the player do it when they can?`);
    if (f.acting === 'turns' && (a.endsTurn === null || a.endsTurn === undefined) && a.who === 'turn') add(`action ${a.name}`, `After ${a.name}, is it still the same player's turn?`);
    if (list(a.from).length && !said(a.cards)) add(`action ${a.name}`, `How many cards does ${a.name} move?`);
    if (said(a.when) && a.who === 'turn') add(`action ${a.name}`, `A player tries to ${a.name} when it is not allowed (${a.when} is not true): is it simply refused, or is there a penalty?`);
    if (yes(a.outOfTurn)) {
      add(`action ${a.name}`, `${a.name} may be done out of turn: what if it happens in the middle of another player's move (between two steps of it), or just as the round ends?`);
      add(`action ${a.name}`, `${a.name} out of turn leaves a player with no cards: are they out at once, even if they were about to act or be acted on?`);
    }
  }
  // Two actions done the same way on screen on the same cards: which one is meant?
  const byHow = new Map<string, any[]>();
  for (const a of actions.filter(a => said(a.how))) {
    const key = String(a.how).toLowerCase().replace(/\s+/g, ' ').trim();
    byHow.set(key, [...(byHow.get(key) ?? []), a]);
  }
  for (const [how, same] of byHow)
    if (same.length > 1 && same.some((a, i) => same.slice(i + 1).some(b => list(a.from).some(p => list(b.from).includes(p)))))
      add('on screen', `${same.map(a => a.name).join(' and ')} are both done by "${how}" on the same cards: how does the game know which one the player means (different moments, different cards, or a choice)?`);
  for (const a of actions.filter(a => /^click/i.test(String(a.how ?? '')) && list(a.from).length))
    if (places.some(p => list(a.from).includes(p.name) && /reorder|move/i.test(String(p.order ?? ''))))
      add('on screen', `${a.name} starts with a click on a card the player may also move or reorder: should a plain click start ${a.name}, or should it take two clicks or a double-click?`);

  // Acting without turns
  if (f.acting === 'anyone') add('acting', 'Two players act at the same moment: whose action counts first?');
  if (f.acting === 'together') add('acting', 'Everyone chooses together: what if a player does not choose? And when are the choices shown?');
  if (f.acting === 'turns' && !said(f.turnOrder)) add('acting', 'Who starts, and who plays after whom (which way round the table)?');
  // An order in words ("before me", "same order") is easy to read two ways: three turns with seat names are not
  if (f.acting === 'turns') add('acting', 'Write the first three turns with seat names: whose turn it is, and on whom they act (who gives, who takes). Does that match every rule about the order?');

  // A player's cards when the player owns several places: all of them or one depends on the game (PO, v0.46)
  const own = places.filter(p => p?.per === 'player').map(p => p.name);
  if (own.length > 1) add('places', `Each player owns ${own.join(', ')}. When a rule speaks of a player's cards (how many they have, having none, going out, the end), does it count all of these or only one? It depends on the game: ask, don't assume.`);

  // Players who are out
  if (f.out) {
    if (!said(f.out.for)) add('out', 'A player who is out: out for this round only, or for the whole game?');
    if (!said(f.out.then)) add('out', 'What happens to a player who is out when it would be their turn, or when someone would act on them?');
    add('out', `A player goes out (${f.out.when ?? 'as the rules say'}) at an odd moment: in the middle of their own turn, or while someone was about to act on them. Who acts next, and on whom?`);
    add('out', 'Only one player is left in: what happens then?');
  }

  // Numbers
  for (const n of numbers) {
    if (!said(n.startsAt)) add(`number ${n.name}`, `What does ${n.name} start at?`);
    if (!said(n.changes)) add(`number ${n.name}`, `When does ${n.name} change, and by how much?`);
    if (!said(n.seenBy)) add(`number ${n.name}`, `Who sees ${n.name}: everyone, or only its owner?`);
    if (!said(n.limit)) add(`number ${n.name}`, `Can ${n.name} grow without end, or go below zero? Does anything happen at some value?`);
    else if (n.per !== 'table' && n.per !== 'game') add(`number ${n.name}`, `Two ${n.per === 'team' ? 'teams' : 'players'} reach the limit of ${n.name} (${n.limit}) at the same time: what then?`);
  }

  // Comparisons: every one can tie
  for (const c of list(f.comparisons)) add('comparison', `A tie in "${c?.what ?? c}": who wins it, or what happens?`);

  // Round and end
  if (f.round) {
    if (!said(f.round.endsWhen)) add('round', 'When does a round end?');
    if (!said(f.round.then)) add('round', 'What happens between rounds (scoring, who deals, what is kept)?');
    if (!said(f.round.keeps)) add('round', 'What carries over from one round to the next (scores, cards, who is out)?');
    if (!said(f.round.nextStarter)) add('round', 'Who starts the next round: the same player, the winner, the loser, the next one round the table?');
    if (said(f.round.changes)) add('round', `"${f.round.changes}" from round to round: what after it has gone all the way round (or reached its last value)?`);
    add('round', `Can a round go on forever (nobody can ever make "${f.round.endsWhen ?? 'the end'}" true)?`);
    if (said(f.round.endsWhen)) add('round', `"${f.round.endsWhen}" comes true in the middle of a turn, or before the others have answered: does the round stop at once, or is that finished first?`);
  }
  if (said(f.end?.when)) add('end', `"${f.end.when}" comes true in the middle of a turn, or before the others have answered: does the game stop at once, or is that finished first?`);
  if (!said(f.end?.when)) add('end', 'When does the game end?');
  if (!said(f.end?.winner)) add('end', 'Who wins?');
  else add('end', `A tie for "${f.end.winner}" when the game ends: is there one winner, several, or more play?`);
  if (said(f.end?.when) && !f.round) add('end', `Can the game go on forever (nobody can ever make "${f.end.when}" true)?`);
  // A change to a game: what of the current game stops holding must go, or it keeps working against the change
  for (const gone of list(f.noLongerHolds)) add('no longer holds', `"${gone}" no longer holds: every rule, permission, button and test of the current game that does it must be removed or changed. Which of them, and is anything of it kept?`);
  // What the one who filled the form saw was not said: asked as it stands
  for (const gap of list(f.notSaid)) add('not said', String(gap));
  return out;
}

/** A request being gone through before it is built: its facts, what could happen, then its board. */
export interface WhatIfRun {
  request: string, parts: RequestParts, game?: string, about?: string, way: boolean, step: 'facts' | 'settle' | 'board',
  qa: string[], facts: any, cases: WhatIfCase[], verdicts: any, asked: string,
  /** v0.54: the steps that already stopped for the person's answers (each stops once at most). */
  stopped?: ('facts' | 'settle')[],
  /** v0.54: what a step asked a second time, not shown: the build asks it only if it still matters. */
  dropped?: string[],
  /** v0.54 (round 2): what the review found settled by the request (the later steps and the build never ask it). */
  reviewed?: SettledQuestion[],
  /** v0.54 (round 2): the settled answers already shown to the person with a question box (each once). */
  shownSettled?: SettledQuestion[],
  /** v0.54, the board step: the boards shown (the card waits while this is not accepted), and what the AI wrote for them. */
  choice?: BoardChoice,
  /** Every board they were shown, or made by hand (never made again by the AI), and every change they asked for. */
  shown?: MadeBoard[],
  wishes?: string[],
  /** The board the game is built on. */
  board?: AcceptedBoard,
}

/** The last ```json block of a reply, read as an AI writes it (// comments and trailing commas forgiven). */
export function lastJsonBlock(text: string): any | null {
  const block = [...(text ?? '').matchAll(/```json\s*\n([\s\S]*?)```/g)].at(-1)?.[1];
  if (!block) return null;
  try {
    return JSON.parse(block.replace(/^\s*\/\/.*$/gm, '').replace(/,(\s*[}\]])/g, '$1'));
  } catch {
    return null;
  }
}

/**
 * The questions a facts or settle reply asks in words, when it has no ```questions block (a model that forgot it): the
 * numbered questions before its JSON block, or the last paragraph of a reply that stopped there to ask. Everything
 * else it wrote is its own thinking, also when a "?" is in it: '' then.
 */
export function questionsOf(text: string): string {
  const said = /```say[ \t]*\r?\n([\s\S]*?)(?:```|$)/.exec(text ?? '')?.[1];
  if (said !== undefined) return said.includes('?') ? said.trim() : '';
  const at = (text ?? '').search(/```json/);
  const words = (at < 0 ? text ?? '' : text.slice(0, at)).trim();
  const numbered = /^[ \t]*(?:\*\*)?Q?1[.)][^\n]*(?:\n(?![ \t]*(?:\*\*)?Q?\d+[.)])[^\n]*)*/m.exec(words);
  if (numbered && numbered[0].includes('?')) return words.slice(numbered.index).trim();
  const last = words.split(/\n\s*\n/).at(-1)!.trim();
  return at < 0 && last.endsWith('?') ? last : '';
}

/** v0.54 (round 2): answers that follow from the person's rules, which the build lists for them in its ```settled block. */
export const TOLD_HEADING = 'Follows from a rule the person gave (use it, and list each one in the ```settled block with its rule, so ' +
  'the person sees it):';

/** The settled rules handed to the build: the agreed facts and every case with its answer. */
export function settledRules(facts: any, cases: WhatIfCase[], verdicts: any): string {
  const byId = new Map<number, any>(list(verdicts?.cases).map((c: any) => [Number(c.id), c]));
  const lines = cases.map(c => {
    const v = byId.get(c.id);
    if (!v || v.verdict === 'skip') return null;
    return `- ${c.case} -> ${v.answer ?? ''}`.trim();
  }).filter(Boolean);
  // v0.54 (round 2): answers that follow from a rule the person may not have thought of are used and told to them
  const told = cases.map(c => byId.get(c.id)).filter(v => v && v.verdict === 'settled' && String(v.told ?? '').trim())
    .map(v => `- ${v.answer ?? ''} (the rule: ${String(v.told).trim()})`);
  return 'The game\'s facts, as agreed with the user:\n```json\n' + JSON.stringify(facts) + '\n```\n\n' +
    'What happens in each case (settled with the user; follow these exactly):\n' + lines.join('\n') +
    (told.length ? '\n\n' + TOLD_HEADING + '\n' + told.join('\n') : '');
}
