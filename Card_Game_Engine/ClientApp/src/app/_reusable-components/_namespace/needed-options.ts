import {AbstractControl, FormArray, FormBuilder, Validators} from "@angular/forms";
import {NeededWith, Needs} from "../../shared/models/classes/engine-catalog";
import {kindOf} from "../../shared/effects/own-effects";
import {ParameterValueTypeEnum} from "../parameter/namespace/enums/parameter-value-type.enum";
import {Parameter} from "../parameter/namespace/classes/parameter";
import {appliesTo, PickedVariable, pickedVariable} from "./not-used";
import {settingsIn} from "./one-field";

/**
 * v0.63: whoever picks a step or a trigger gets the options it can't do without right away, empty, so none is missed. Another
 * one picked: what fits stays with its value, what doesn't goes, what is missing comes. The same for what only a choice made in
 * it needs (Change List: Items to Remove or Add): it comes with the choice, and goes with it while it is still empty. Only where
 * one is picked in the builder: a game that is opened, imported or made by the AI stays as it is.
 */

/** An option of a step or trigger with its value, as the game file has it. */
export interface Setting {
  id: any;
  value: any;
}

/** What a step or trigger takes: the options the builder offers (in the tutorial those handed out), and what it needs. */
export interface Takes {
  parameters: Parameter[];
  needs?: Needs;
}

/** What the game being made says about a value: the variable it is, and which choice it is (an animation of the game's own is one of the app's). */
export interface Meanings {
  variable: (value: unknown) => PickedVariable | null;
  choice: (option: Parameter | undefined, value: unknown) => string;
}

export const meaningsIn = (game: any): Meanings => ({
  variable: value => pickedVariable(value, game?.variables ?? [], game?.tables ?? []),
  choice: (option, value) => {
    const text = String(value ?? '').trim();
    return option?.picker === 'animation' ? kindOf(game?.effects, text)?.id ?? text : text;
  },
});

const isEmpty = (value: unknown) => value == null || String(value).trim() === '';
const optionOf = (element: Takes | undefined, id: unknown) => isEmpty(id) || !element ? undefined : settingsIn(element.parameters).find(p => p.id === Number(id));
/** Its name without what happens when it is left out: "Visibility (default is Cell)" is Visibility. */
const nameOf = (option: Parameter) => option.display.replace(/\s*\(default[^)]*\)/i, '').trim();

/** The same option in both, for whoever reads it: the same name on the same kind of box. (An id alone means other things in other steps.) */
function isSame(a: Parameter, b: Parameter): boolean {
  return a.key === b.key && nameOf(a) === nameOf(b) && a.type === b.type && a.optionSource === b.optionSource
    && a.picker === b.picker && !!a.look === !!b.look;
}

/** Whether a list still has the value (a variable list may take a formula instead). */
function takes(option: Parameter, value: unknown): boolean {
  if (option.type !== ParameterValueTypeEnum.Select || !Array.isArray(option.args)) return true;
  return option.args.some(o => String(o.value) === String(value)) || !!option.takesFormula && !/^\s*-?\d+\s*$/.test(String(value));
}

const choiceIn = (settings: readonly Setting[], need: NeededWith) => settings.find(s => !isEmpty(s.id) && Number(s.id) === need.choice)?.value;

/** Whether the choice made in `settings` needs one of these options. */
function isNeeded(need: NeededWith, element: Takes, settings: readonly Setting[], game: Meanings): boolean {
  const value = choiceIn(settings, need);
  if (need.with || need.unless) {
    const choice = game.choice(optionOf(element, need.choice), value);
    return need.with ? need.with.includes(choice) : !need.unless!.includes(choice);
  }
  const picked = game.variable(value);
  return !!picked && need.oneOf.some(id => {
    const option = optionOf(element, id);
    return !!option && (picked.scope != null || !option.appliesToScopes?.length) && (picked.type != null || !option.appliesToTypes?.length)
      && appliesTo(option, picked);
  });
}

const isOneOf = (group: number[], setting: Setting) => !isEmpty(setting.id) && group.includes(Number(setting.id));

/** With one of these options, empty, if none is there: before the first that comes later in the step's own order. */
function withOne(group: number[], element: Takes, settings: readonly Setting[]): readonly Setting[] {
  const first = group.find(id => optionOf(element, id));
  if (first == null || settings.some(s => isOneOf(group, s))) return settings;
  const order = (id: unknown) => settingsIn(element.parameters).indexOf(optionOf(element, id)!);
  const later = settings.findIndex(s => order(s.id) > order(first)), at = later < 0 ? settings.length : later;
  return [...settings.slice(0, at), {id: first, value: ''}, ...settings.slice(at)];
}

/**
 * The options after `next` was picked in place of `before`: what `next` needs first (one of each group: the one that is there,
 * else the first it is offered, empty), then the others that stay, and what their choices need. A setting that stays is the
 * same object as before.
 */
export function settingsFor(next: Takes | undefined, before: Takes | undefined, settings: readonly Setting[],
                            game: Meanings): Setting[] {
  if (!next) return [];
  let kept = settings.filter(setting => {
    const now = optionOf(next, setting.id), was = optionOf(before, setting.id);
    return !!now && !!was && !isEmpty(setting.value) && isSame(was, now) && takes(now, setting.value);
  });
  // What belongs to another option stays only with that one: the value to its variable, For players to a player variable
  const stays = (id: number | undefined) => id == null || kept.some(k => Number(k.id) === id);
  const variable = next.parameters.find(p => p.key === 'variable')?.id;
  const picked = game.variable(kept.find(k => Number(k.id) === variable)?.value);
  kept = kept.filter(setting => {
    const now = optionOf(next, setting.id)!, was = optionOf(before, setting.id)!;
    const ofVariable = [now, was].some(option => option.appliesToScopes?.length || option.appliesToTypes?.length);
    return stays(now.dependsOn) && stays(was.dependsOn) && (!ofVariable || variable != null && stays(variable)) && appliesTo(now, picked);
  });

  const needed = (next.needs?.always ?? []).flatMap(group => {
    const there = kept.filter(k => group.includes(Number(k.id)));
    const first = group.find(id => optionOf(next, id));
    return there.length ? there : first == null ? [] : [{id: first, value: ''}];
  });
  let all: readonly Setting[] = [...needed, ...kept.filter(k => !needed.includes(k))];
  for (const need of next.needs?.byChoice ?? [])
    if (isNeeded(need, next, all, game)) all = withOne(need.oneOf, next, all);
  return [...all];
}

/**
 * The options after one was changed (`before`, `now`). Was it a choice: what the new one needs comes, empty; what only the old
 * one needed goes if it came by itself and is still empty. The same list when nothing comes or goes. (So an option the maker
 * took out stays away until the choice is made anew.)
 */
export function settingsAfterChoice(element: Takes | undefined, before: readonly Setting[], now: readonly Setting[], game: Meanings,
                                    cameByItself: (setting: Setting) => boolean): readonly Setting[] {
  let settings = now;
  for (const need of element?.needs?.byChoice ?? []) {
    if (String(choiceIn(now, need) ?? '') === String(choiceIn(before, need) ?? '')) continue;
    if (isNeeded(need, element!, now, game)) settings = withOne(need.oneOf, element!, settings);
    else if (settings.some(s => goes(s, need))) settings = settings.filter(s => !goes(s, need));
  }
  return settings;

  function goes(setting: Setting, need: NeededWith) {
    return isOneOf(need.oneOf, setting) && isEmpty(setting.value) && cameByItself(setting);
  }
}

/** The options (their forms) that came by themselves. */
const cameByThemselves = new WeakSet<AbstractControl>();

/** A setting was changed in the form (`before`: as it was): brings and takes what hangs on that choice. */
export function followChoice(form: FormArray, element: Takes | undefined, before: readonly Setting[], game: any, fb: FormBuilder) {
  const now: Setting[] = form.value;
  const settings = settingsAfterChoice(element, before, now, meaningsIn(game), setting => cameByThemselves.has(form.at(now.indexOf(setting))));
  if (settings !== now) putSettings(form, settings, fb);
}

/** Puts these options in the form as one change; one that stays keeps its form (and with it the box on the screen). */
export function putSettings(form: FormArray, settings: readonly Setting[], fb: FormBuilder) {
  const before = form.controls.map(control => ({control, value: control.value}));
  form.clear({emitEvent: false});
  for (const setting of settings) {
    let control = before.find(b => b.value === setting)?.control;
    if (!control) cameByThemselves.add(control = fb.group({id: [setting.id, Validators.required], value: [setting.value, Validators.required]}));
    form.push(control, {emitEvent: false});
  }
  form.updateValueAndValidity();
}
