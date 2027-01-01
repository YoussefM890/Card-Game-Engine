import {Injectable, inject} from '@angular/core';
import {HttpClient} from "@angular/common/http";
import {combineLatest, map, Observable, shareReplay} from "rxjs";
import {ConfigService} from "./config.service";
import {SignalRService} from "./signalr.service";
import {EngineCatalog, ElementDefinition, OptionSources, ParameterDefinition} from "../models/classes/engine-catalog";
import {Parameter} from "../../_reusable-components/parameter/namespace/classes/parameter";
import {SelectOption} from "../models/classes/select-option";
import {ParameterValueTypeEnum} from "../../_reusable-components/parameter/namespace/enums/parameter-value-type.enum";
import {everyRule, stepsOf} from '../../_reusable-components/rule/namespace/rule-items';
import {featureOfElement, featureOfParameter} from '../../create-game/features/features';
import {isHandedOut} from '../places/handed-out';
import {HandedOutService} from '../places/handed-out.service';
import {withFields} from '../../_reusable-components/_namespace/one-field';

/**
 * Loads the engine catalog (modules, triggers and actions with their parameters) from the backend once.
 * The backend registry is the single source of truth: the builder never hard-codes definitions.
 */
@Injectable({
  providedIn: 'root'
})
export class CatalogService {
  private http = inject(HttpClient);
  private config = inject(ConfigService);
  private signalRService = inject(SignalRService);
  private handedOut = inject(HandedOutService);

  readonly catalog$: Observable<EngineCatalog>;

  /** The catalog once loaded (null before), for synchronous uses such as cleaning imported games. */
  latest: EngineCatalog | null = null;

  /** Runtime option lists by OptionSources name, rebuilt when the game's players change. */
  readonly optionSources$: Observable<Record<string, SelectOption[]>>;

  constructor() {
    this.catalog$ = this.http.get<EngineCatalog>(`${this.apiBase}/catalog`).pipe(shareReplay(1));
    this.catalog$.subscribe(catalog => this.latest = catalog);

    this.optionSources$ = this.signalRService.Draft$.pipe(
      map(draft => optionSources(draft))
    );

    // A new game form (modules still null) starts with the modules that are on by default.
    combineLatest([this.catalog$, this.signalRService.Modules$]).subscribe(([catalog, chosen]) => {
      if (chosen === null) this.signalRService.createGameForm.get('modules').setValue(defaultModules(catalog));
    });
  }

  /**
   * Emits builder-ready elements of one catalog list, with runtime options filled in: all of them, so that whatever stands in a
   * rule can be read with its defaults (`known`). A list offers only those, and only their settings (`parameters`), whose feature
   * is on (`on$`, BuilderFeaturesService), and in the tutorial those that were handed out ("piece:moveCard"). Settings that are one field
   * are one entry there ("piece:moveCard.visibleTo" hands out all of it).
   */
  elements$<T extends { known: Parameter[], offered: boolean }>(pick: (catalog: EngineCatalog) => ElementDefinition[], on$: Observable<ReadonlySet<string>>,
               create: (definition: ElementDefinition, parameters: Parameter[]) => T): Observable<T[]> {
    return combineLatest([this.catalog$, this.optionSources$, on$, this.handedOut.given$]).pipe(
      map(([catalog, sources, on, given]) => {
        const offered = (feature: string | undefined, piece: string) => (!feature || on.has(feature)) && isHandedOut(`piece:${piece}`, given);
        return pick(catalog).map(d => {
          const known = d.parameters.map(p => this.toParameter(p, sources));
          const field = (p: ParameterDefinition) => d.oneFields?.find(f => f.settings.includes(p.id));
          const parameters = known.filter((_, i) => [d.parameters[i].key, field(d.parameters[i])?.key]
            .some(key => key && offered(featureOfParameter(d.parameters[i]), `${d.key}.${key}`)));
          return Object.assign(create(d, withFields(parameters, d.oneFields)),
            {known, offered: offered(featureOfElement(d), d.key)});
        });
      })
    );
  }

  private toParameter(definition: ParameterDefinition, sources: Record<string, SelectOption[]>): Parameter {
    const args = definition.type === ParameterValueTypeEnum.Filter
      ? definition.filterType
      : definition.optionSource
        ? (sources[definition.optionSource] ?? []).filter(o => fitsVariablePicker(o, definition))
        : definition.options.map(o => Object.assign(new SelectOption(o.value, o.display, o.description), o.said ? {said: o.said, module: o.module} : {}));

    const parameter = new Parameter(
      definition.id,
      definition.display,
      definition.description ?? null,
      definition.type,
      args,
      definition.cannotBeUsedWith,
      definition.canBeDuplicated,
    );
    parameter.dependsOn = definition.dependsOn;
    parameter.key = definition.key;
    parameter.optionSource = definition.optionSource;
    parameter.defaultValue = definition.default;
    parameter.note = definition.note;
    parameter.variableTypes = definition.variableTypes ?? null;
    parameter.variableScopes = definition.variableScopes ?? null;
    parameter.takesFormula = definition.takesFormula ?? false;
    parameter.appliesToScopes = definition.appliesToScopes ?? null; // v0.53
    parameter.appliesToTypes = definition.appliesToTypes ?? null; // v0.59
    parameter.oneCell = definition.oneCell ?? false; // v0.53
    parameter.look = definition.look ?? false; // v0.56
    parameter.picker = definition.picker; // v0.57
    parameter.whenLeftOut = definition.whenLeftOut;
    parameter.ofEffect = definition.ofEffect ?? false; // v0.59
    parameter.takesPlayers = definition.takesPlayers ?? false;
    return parameter;
  }

  private get apiBase(): string {
    // Same origin: the backend serves the app, and the dev server (ng serve, any port) forwards /api to it.
    const baseUrl = this.config.baseUrl;
    return `${baseUrl}/api`;
  }
}

/**
 * Runtime option lists for the game being built: its players, its creator-made teams and its
 * variables. A player on their own is targeted by picking the player (the engine maps a player to
 * their team for team variables).
 */
export function optionSources(draft: any): Record<string, SelectOption[]> {
  const players: any[] = draft?.players ?? [];
  const teams: any[] = draft?.teams ?? [];
  return {
    [OptionSources.Players]: players.map(p => new SelectOption(p.id, p.role)),
    [OptionSources.PlayersOrMe]: [
      new SelectOption('me', 'Me (who pressed / moved)', 'The player who pressed the button or moved the card'),
      ...players.map(p => new SelectOption(p.id, p.role)),
    ],
    [OptionSources.Teams]: teams.map(t => new SelectOption(t.id, t.name)),
    // Each variable option remembers its type and scope, so pickers can list only the ones they work with
    [OptionSources.Variables]: (draft?.variables ?? []).map((v: any) =>
      Object.assign(new SelectOption(v.id, v.name), {variableType: v.type, variableScope: v.scope})),
    [OptionSources.Timers]: (draft?.timers ?? []).map((t: any) => new SelectOption(t.id, t.name)),
  };
}

/** A variable option fits a picker that limits the variable types or scopes it accepts (other options always fit). */
function fitsVariablePicker(option: any, definition: ParameterDefinition): boolean {
  if (definition.optionSource !== OptionSources.Variables) return true;
  const typeOk = !definition.variableTypes?.length || definition.variableTypes.includes(Number(option.variableType));
  const scopeOk = !definition.variableScopes?.length || definition.variableScopes.includes(Number(option.variableScope));
  return typeOk && scopeOk;
}

/**
 * Removes parameters that only repeat what the engine does anyway, so imported and AI-made games stay
 * readable: a value equal to the parameter's default, and a Move Cards visibility equal to the visibility
 * of every target cell (the default "Cell" already gives the card that visibility).
 */
export function dropDefaultParameters(game: any, catalog: EngineCatalog | null): any {
  if (!catalog) return game;
  const triggers = new Map(catalog.triggers.map(t => [t.id, t]));
  const actions = new Map(catalog.actions.map(a => [a.id, a]));
  const cellVisibility = (cell: number) => String(game.grid?.[cell]?.visibility ?? 2);

  const clean = (element: any, definition?: ElementDefinition) => {
    if (!definition || !Array.isArray(element.parameters)) return;
    element.parameters = element.parameters.filter((p: any) => {
      const def = definition.parameters.find(d => d.id === p.id);
      return !(def?.default != null && String(p.value).trim() === def.default);
    });
    if (definition.key === 'moveCard') {
      const value = (id: number) => element.parameters.find((p: any) => p.id === id)?.value;
      const visibility = value(4);
      const targets = String(value(2) ?? value(8) ?? '').split(',').map(t => t.trim()).filter(t => t !== '');
      if ((visibility === '2' || visibility === '3') && targets.length > 0 &&
        targets.every(t => cellVisibility(Number(t)) === visibility)) {
        element.parameters = element.parameters.filter((p: any) => p.id !== 4);
      }
    }
  };
  // v0.52: inner rules and the steps of blocks too
  for (const rule of everyRule(game.rules)) {
    (rule.triggers ?? []).forEach((t: any) => clean(t, triggers.get(t.id)));
    stepsOf(rule.actions).forEach((a: any) => clean(a, actions.get(a.id)));
  }
  return game;
}

/** Keys of the choosable modules that are on in a new game. */
export function defaultModules(catalog: EngineCatalog): string[] {
  return catalog.modules.filter(m => !m.alwaysOn && m.defaultEnabled).map(m => m.key);
}
