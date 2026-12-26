/*
 * v0.59: how long every effect takes, in milliseconds at normal speed: when it touches its target (the value changes in
 * that moment) and when all of it is over. The server counts on the same numbers (Engine/Effects/EffectCatalog):
 * EffectLibraryTests reads this file and compares.
 */
export const EFFECT_MS: Record<string, { contact: number, over: number }> = {
  /** The card draws back, strikes and returns; at a shield it is held up just before it is there, stopped halfway. */
  'attack': {contact: 340, over: 760},
  'attack blocked': {contact: 320, over: 820},
  'attack stopped': {contact: 280, over: 860},
  'hit': {contact: 110, over: 560},
  'projectile': {contact: 480, over: 920},
  'projectile blocked': {contact: 450, over: 920},
  'projectile stopped': {contact: 330, over: 820},
  'area': {contact: 420, over: 940},
  'heal': {contact: 300, over: 1050},
  'arrow': {contact: 300, over: 1250},
  'pulse': {contact: 220, over: 900},
  'screen_shake': {contact: 60, over: 460},
  /** The card is up there; it stays until a step moves it. */
  'in_front': {contact: 560, over: 1450},
};

/** Words over a target come up at the contact and stay at least so long, to be read. */
export const WORDS_MS = 900;

/** Cards in front of the table step aside before something else happens on it, and go home after the last step. */
export const ASIDE_MS = 260, HOME_MS = 220;

export type Ends = 'hits' | 'blocked' | 'stopped';

export function timesOf(kind: string, ends: Ends = 'hits'): { contact: number, over: number } {
  return EFFECT_MS[ends === 'hits' ? kind : `${kind} ${ends}`] ?? EFFECT_MS[kind] ?? {contact: 0, over: 0};
}

/** How much longer (or shorter) a speed makes it. */
export const SLOWER: Record<string, number> = {slow: 1.6, normal: 1, fast: .6};
