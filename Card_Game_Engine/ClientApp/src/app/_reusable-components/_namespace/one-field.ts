import {FormArray, FormBuilder, FormGroup, Validators} from '@angular/forms';
import {OneField} from '../../shared/models/classes/engine-catalog';
import {listParts, needsFormula, nameAsWritten, Pickable, writtenAsPicked} from '../../shared/functions/pick-or-formula';
import {Parameter} from '../parameter/namespace/classes/parameter';
import {ParameterValueTypeEnum} from '../parameter/namespace/enums/parameter-value-type.enum';

/**
 * v0.63: one field for what the game file keeps in several settings that exclude each other ("Visible to": one choice such as All
 * Players, or some players and teams). The lists of a step have it as one entry; its box reads the settings that are there and
 * writes them anew when something is picked. Until then the file stays as it is.
 */

/** A setting of the step, as the game file has it. */
interface Setting {
  id: any;
  value: any;
}

/** What is picked: the setting it goes into and its value ("4:2", "11:-1"; a formula as it is written, "11:game.Dealer"). */
export type Pick = string;
export const pickOf = (setting: number, value: unknown): Pick => `${setting}:${value}`;
const settingOf = (one: Pick) => Number(one.slice(0, one.indexOf(':')));
/** Its value as the file has it. */
export const writtenIn = (one: Pick) => one.slice(one.indexOf(':') + 1);
/** Whether it is one of the choices, which stand alone. */
export const isChoice = (entry: Parameter, one: Pick) => settingOf(one) === entry.field!.choice;

/** What a list of options offers, with each field's settings as one entry where the first of them stands. */
export function withFields(settings: Parameter[], fields: readonly OneField[] | undefined): Parameter[] {
  return (fields ?? []).reduce((list, field) => {
    const parts = list.filter(p => field.settings.includes(p.id));
    if (!parts.length) return list;
    const choice = parts.find(p => p.id === field.choice);
    const entry = Object.assign(new Parameter(parts[0].id, choice?.display ?? field.display), {
      key: field.key, description: (choice ?? parts[0]).description, type: ParameterValueTypeEnum.OneField, field, parts,
    });
    return list.flatMap(p => p === parts[0] ? [entry] : parts.includes(p) ? [] : [p]);
  }, settings);
}

/** The entry of a list a setting belongs to. */
export const entryOf = (list: Parameter[] | undefined, id: unknown): Parameter | undefined =>
  id == null || id === '' ? undefined : list?.find(p => p.id === Number(id) || p.field?.settings.includes(Number(id)));

/** The single settings of a list of entries. */
export const settingsIn = (list: Parameter[]): Parameter[] => list.flatMap(p => p.parts ?? [p]);

const partOf = (entry: Parameter, id: number) => entry.parts!.find(p => p.id === id);
const optionsOf = (entry: Parameter, id: number): Pickable[] => {
  const args = partOf(entry, id)?.args;
  return Array.isArray(args) ? args.map(o => ({value: o.value, display: String(o.display ?? o.value)})) : [];
};
const textOf = (settings: readonly Setting[], id: number) => String(settings.find(s => Number(s.id) === id)?.value ?? '').trim();

/** What is picked now: things of the lists, which win as they do in play, else the choice (none: nothing is picked). */
export function picksIn(entry: Parameter, settings: readonly Setting[]): Pick[] {
  const {choice, lists} = entry.field!;
  const picks = lists.flatMap(id => listParts(textOf(settings, id)).map(part => {
    // (a name instead of an id, and a team among the players: the option it means)
    for (const list of [id, ...lists.filter(l => l !== id)]) {
      const [found] = writtenAsPicked(part, optionsOf(entry, list));
      if (typeof found === 'number' || optionsOf(entry, list).some(o => String(o.value) === String(found))) return pickOf(list, found);
    }
    return pickOf(id, part);
  }));
  const chosen = textOf(settings, choice);
  return picks.length ? [...new Set(picks)] : chosen ? [pickOf(choice, chosen)] : [];
}

/** What is picked that no list of the field offers, as it is written (a formula). */
export const textsIn = (entry: Parameter, settings: readonly Setting[]): Pick[] => picksIn(entry, settings)
  .filter(one => !isChoice(entry, one) && needsFormula([writtenIn(one)], optionsOf(entry, settingOf(one))));

/** After a click in the list: a choice stands alone, things of the lists add up, and a choice clicked again stays. */
export function afterClick(entry: Parameter, before: readonly Pick[], now: readonly Pick[]): readonly Pick[] {
  const added = now.filter(one => !before.includes(one)), choice = added.find(one => isChoice(entry, one));
  if (choice) return [choice];
  if (added.length) return now.filter(one => !isChoice(entry, one));
  return now.length || !before.some(one => isChoice(entry, one)) ? now : before;
}

/** The settings of the file that say this (nothing picked: the first one, empty). */
export function settingsFrom(entry: Parameter, picks: readonly Pick[]): Setting[] {
  const settings = entry.field!.settings.map(id => ({id, value: picks.filter(one => settingOf(one) === id).map(writtenIn).join(',')})).filter(s => s.value);
  return settings.length ? settings : [{id: entry.id, value: ''}];
}

/** The setting with the choices. */
export const choiceOf = (entry: Parameter): Parameter | undefined => partOf(entry, entry.field!.choice);

/** The list that takes a formula: the first one (Engine: TakesTeams, so a team stands there too). Undefined: it isn't offered. */
export const formulaListOf = (entry: Parameter): Parameter | undefined => partOf(entry, entry.field!.lists[0]);

/** Whether the field shows as a formula by itself: one stands where formulas do, and nothing in another list. */
export function isWritten(entry: Parameter, settings: readonly Setting[]): boolean {
  const [first, ...others] = entry.field!.lists;
  return textsIn(entry, settings).some(one => settingOf(one) === first) && others.every(id => !textOf(settings, id));
}

/**
 * What a formula field shows: the formula as the file has it, letter by letter, as somebody may be typing it; things picked by
 * their names (Player_1, North_South). A choice has no formula.
 */
export function asFormula(entry: Parameter, settings: readonly Setting[]): string {
  const [first, ...others] = entry.field!.lists;
  const text = String(settings.find(s => Number(s.id) === first)?.value ?? '');
  const isIds = listParts(text).some(part => optionsOf(entry, first).some(o => String(o.value) === part));
  if (text.trim() && !isIds && others.every(id => !textOf(settings, id))) return text;
  return picksIn(entry, settings).filter(one => !isChoice(entry, one)).map(one => {
    const option = optionsOf(entry, settingOf(one)).find(o => String(o.value) === writtenIn(one));
    return option ? nameAsWritten(option.display) : writtenIn(one);
  }).join(', ');
}

/** How a sentence says it: "visible to Seat 1, East", "visible as the cell says". Empty: nothing is picked. */
export function fieldSaid(field: OneField, parameters: readonly Parameter[], settings: readonly Setting[], describe: (p: Parameter, value: unknown) => string): string {
  const of = (id: number) => parameters.find(p => p.id === id);
  const picked = field.lists.map(id => of(id) && textOf(settings, id) ? describe(of(id)!, textOf(settings, id)) : '').filter(Boolean);
  if (picked.length) return `${field.said} ${picked.join(', ')}`;
  return choiceSaid(of(field.choice), textOf(settings, field.choice));
}

/** How a sentence says one choice of a field. */
export function choiceSaid(choice: Parameter | undefined, value: string | undefined): string {
  const option = Array.isArray(choice?.args) ? choice.args.find(o => String(o.value) === value) : undefined;
  return option?.said ?? value ?? '';
}

/** Takes all settings of the field out of the step, but the row's own. */
export function removeField(form: FormArray, field: OneField, kept?: FormGroup) {
  for (let i = form.length - 1; i >= 0; i--)
    if (form.at(i) !== kept && field.settings.includes(Number(form.at(i).value.id ?? NaN))) form.removeAt(i, {emitEvent: false});
  if (!kept) form.updateValueAndValidity();
}

/**
 * Puts these settings in the step as one change. The first one keeps the row's box, and with it the list that is open there; a box
 * that isn't in the step yet (the row of a field that is left out) joins it.
 */
export function putField(form: FormArray, box: FormGroup, entry: Parameter, settings: readonly Setting[], fb: FormBuilder) {
  removeField(form, entry.field!, box);
  box.patchValue(settings[0], {emitEvent: false});
  if (!form.controls.includes(box)) form.push(box, {emitEvent: false});
  const at = form.controls.indexOf(box);
  settings.slice(1).forEach((s, i) => form.insert(at + 1 + i, fb.group({id: [s.id, Validators.required], value: [s.value, Validators.required]}), {emitEvent: false}));
  form.updateValueAndValidity();
}
