import {Injectable, inject} from '@angular/core';
import {combineLatest, map, Observable, shareReplay} from "rxjs";
import {Trigger} from "./classes/trigger";
import {SignalRService} from "../../../shared/services/signalr.service";
import {CatalogService} from "../../../shared/services/catalog.service";

/** Triggers the builder offers: the engine catalog's triggers plus this game's manual triggers (buttons). */
@Injectable({
  providedIn: 'root'
})
export class TriggerService {
  readonly triggers$: Observable<Trigger[]>;

  constructor() {
    const signalRService = inject(SignalRService);
    const catalogService = inject(CatalogService);

    const engineTriggers$ = catalogService.elements$(
      c => c.triggers,
      (d, parameters) => new Trigger(d.id, d.display, parameters, d.sentence),
    );

    this.triggers$ = combineLatest([engineTriggers$, signalRService.ManualTrigger$]).pipe(
      map(([engineTriggers, manualTriggers]) => [
        ...engineTriggers,
        ...manualTriggers.map(t => new Trigger(t.id, t.name + ' (Manual)', [], `“${t.name}” is pressed`)),
      ]),
      shareReplay(1),
    );
  }
}
