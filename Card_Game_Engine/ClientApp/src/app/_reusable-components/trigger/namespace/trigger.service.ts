import {Injectable, inject} from '@angular/core';
import {combineLatest, map, Observable, shareReplay} from "rxjs";
import {Trigger} from "./classes/trigger";
import {needsOf, TriggerDefinition} from "../../../shared/models/classes/engine-catalog";
import {SignalRService} from "../../../shared/services/signalr.service";
import {CatalogService} from "../../../shared/services/catalog.service";
import {BuilderFeaturesService} from "../../../create-game/features/builder-features.service";
import {ActionStartEnum, ManualTrigger} from "../../../create-game/namespace/classes/manual-trigger";

function isPlainButton(t: ManualTrigger): boolean {
  return !t.picks?.length && (t.startsWith ?? ActionStartEnum.Button) === ActionStartEnum.Button;
}

/** The engine catalog's triggers (those of a feature that is off are not `offered`, v0.63) plus this game's manual triggers (buttons). */
@Injectable({
  providedIn: 'root'
})
export class TriggerService {
  readonly triggers$: Observable<Trigger[]>;

  constructor() {
    const signalRService = inject(SignalRService);
    const catalogService = inject(CatalogService);

    const engineTriggers$ = catalogService.elements$(
      c => c.triggers, inject(BuilderFeaturesService).on$,
      (d, parameters) => new Trigger(d.id, d.display, parameters, d.sentence, (d as TriggerDefinition).gives ?? [], needsOf(d)),
    );

    this.triggers$ = combineLatest([engineTriggers$, signalRService.ManualTrigger$]).pipe(
      map(([engineTriggers, manualTriggers]) => [
        ...engineTriggers,
        // A plain button is pressed; an action that asks for cards or starts from a card is done once its picks are
        ...manualTriggers.map(t => isPlainButton(t)
          ? new Trigger(t.id, t.name + ' (Manual)', [], `“${t.name}” is pressed`)
          : new Trigger(t.id, t.name + ' (Player action)', [], `“${t.name}” is done`)),
      ]),
      shareReplay(1),
    );
  }
}
