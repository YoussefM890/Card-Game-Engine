/**
 * v0.57: a step's setting that is one of a list (a sound, an icon, a color). It holds the name picked, or a formula
 * giving one: if(game.Turn = me, coin, bell). The engine reads it the same way (Engine/Appearance/PickedValue.cs).
 */
import {FIGURES} from '../card-values/figures';
import {GameFiles} from '../files/file-rules';
import {EXTRA_SOUNDS, findSound, isAppSound, NO_SOUND, SOUND_NAMES} from '../services/sound.service';
import {isColor} from '../table-look/table-look';
import {listParts} from './pick-or-formula';

/** The settings that are one of a list, by their id (ActionParameterEnum; a test compares them with the engine's). */
export const PICKED_SETTINGS = {color: 40, icon: 41, sound: 42, effect: 50, ends: 52, animation: 55} as const;
const PICKED_IDS = new Set<unknown>(Object.values(PICKED_SETTINGS));

/** A picked setting of a step with nothing picked: it means its default, so it is not saved. */
export const isNothingPicked = (setting: any): boolean =>
  PICKED_IDS.has(setting?.id) && (setting.value == null || String(setting.value).trim() === '');

/** Whether the text is a name as it stands, not a formula giving one. */
export function isPickedName(value: unknown): boolean {
  const text = String(value ?? '').trim();
  return text === '' || isColor(text) || isAppSound(text) || /^[\p{L}\p{N}_-]+$/u.test(text)
    || !/[{}()"=<>+*/]|\.\p{L}/u.test(text);
}

/** A picked name as people know it: "Skull", "Drum roll", the name a sound of the maker's own has. */
export function nameOfPicked(kind: string, name: string, files?: GameFiles | null): string {
  if (name === NO_SOUND) return kind === 'sound' ? 'No sound' : '';
  if (kind === 'icon') return FIGURES[name]?.name ?? name;
  if (kind !== 'sound') return name;
  return findSound(files, name)?.file.name || {...SOUND_NAMES, ...EXTRA_SOUNDS}[name] || name;
}

/** A name as a formula writes it: in quotes when it is more than one plain word ("card.place", "#c0392b"). */
export const pickedInFormula = (name: string): string => /^[\p{L}_][\p{L}\p{N}_]*$/u.test(name) ? name : `"${name}"`;

/** The names a setting may give, as far as they are written in it: the name, or both sides of its if( ). */
export function namesPicked(value: unknown): string[] {
  const text = String(value ?? '').trim().replace(/^\{([^{}]*)\}$/, '$1').trim();
  if (!text) return [];
  const choice = /^if\s*\((.*)\)$/s.exec(text);
  const parts = choice ? listParts(choice[1]) : [];
  if (parts.length === 3) return [...namesPicked(parts[1]), ...namesPicked(parts[2])];
  const quoted = /^"([^"]*)"$/.exec(text);
  return quoted ? [quoted[1]] : isPickedName(text) ? [text] : [];
}
