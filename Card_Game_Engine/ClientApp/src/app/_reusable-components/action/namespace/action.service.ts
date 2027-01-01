import {Injectable, inject} from "@angular/core";
import {Observable, shareReplay} from "rxjs";
import {Action} from "./classes/action";
import {CatalogService} from "../../../shared/services/catalog.service";
import {needsOf} from "../../../shared/models/classes/engine-catalog";
import {BuilderFeaturesService} from "../../../create-game/features/builder-features.service";

/** The engine catalog's actions; those of a feature that is off are not `offered` (v0.63). */
@Injectable({
  providedIn: 'root'
})
export class ActionService {
  readonly actions$: Observable<Action[]>;

  constructor() {
    const catalogService = inject(CatalogService);

    this.actions$ = catalogService.elements$(
      c => c.actions, inject(BuilderFeaturesService).on$,
      (d, parameters) => new Action(d.id, d.display, parameters, d.sentence, needsOf(d), d.oneFields),
    ).pipe(shareReplay(1));
  }
}
