import {Ends} from './timing';

/*
 * v0.59: the effects there are, as the builder's library shows them. The engine has the same list (Engine/Effects/
 * EffectCatalog; EffectLibraryTests compares them), effects.ts draws them.
 */
export interface EffectKind {
  id: EffectName;
  name: string;
  text: string;
  /** It comes from a card, a cell or a player, so it has to know which. */
  from?: boolean;
  /** It can be blocked or stopped on its way. */
  ends?: boolean;
  /** Only Show Animation shows it: nothing changes by it. */
  only?: boolean;
  /** Made for a loss (-1) or a gain (1). */
  fits?: -1 | 1;
  /** The app's sound at its contact (left out: silent). */
  sound?: string;
}

export type EffectName = 'attack' | 'hit' | 'projectile' | 'area' | 'heal' | 'arrow' | 'pulse' | 'screen_shake' | 'in_front';

export const EFFECTS: EffectKind[] = [
  {id: 'attack', name: 'Attack', text: 'The card runs into its target and goes back', from: true, ends: true, fits: -1, sound: 'hit'},
  {id: 'hit', name: 'Hit', text: 'The target is struck where it lies', fits: -1, sound: 'hit'},
  {id: 'projectile', name: 'Projectile', text: 'Something bright flies from a card to its target', from: true, ends: true, fits: -1, sound: 'hit'},
  {id: 'area', name: 'Area', text: 'A wave runs over all of them at once', fits: -1, sound: 'hit'},
  {id: 'heal', name: 'Heal', text: 'A soft light with small crosses going up', fits: 1, sound: 'magic'},
  {id: 'arrow', name: 'Arrow', text: 'An arrow from one card to another, or one to each', from: true, only: true, sound: 'whoosh'},
  {id: 'pulse', name: 'Pulse', text: 'It swells twice and shines: look here', only: true},
  {id: 'screen_shake', name: 'Screen shake', text: 'The whole table shakes for a moment', only: true},
  {id: 'in_front', name: 'In front', text: 'The card comes up big over the dark table and stays until a step moves it', only: true},
];

export const ENDINGS: { id: Ends, name: string, text: string }[] = [
  {id: 'hits', name: 'It hits', text: 'It reaches its target'},
  {id: 'blocked', name: 'Blocked', text: 'It is held up by a shield'},
  {id: 'stopped', name: 'Stopped', text: 'It is stopped halfway'},
];

export const effectKind = (id: string | null | undefined): EffectKind | undefined => EFFECTS.find(kind => kind.id === id);

/** The color an effect has when nobody chose one. */
export const EFFECT_COLORS: Record<EffectName, string> = {
  attack: '#ffb02e', hit: '#ff5140', projectile: '#ff7a1f', area: '#ff4a3d', heal: '#4fe39a', arrow: '#ffd166', pulse: '#ffd166', screen_shake: '#ffffff', in_front: '#ffffff',
};
