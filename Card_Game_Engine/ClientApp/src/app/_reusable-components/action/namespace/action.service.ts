import {Injectable, inject} from "@angular/core";
import {Observable, shareReplay} from "rxjs";
import {Action} from "./classes/action";
import {CatalogService} from "../../../shared/services/catalog.service";

/** Actions the builder offers, straight from the engine catalog. */
@Injectable({
  providedIn: 'root'
})
export class ActionService {
  readonly actions$: Observable<Action[]>;

  constructor() {
    const catalogService = inject(CatalogService);

    this.actions$ = catalogService.elements$(
      c => c.actions,
      (d, parameters) => new Action(d.id, d.display, parameters, d.sentence),
    ).pipe(shareReplay(1));
  }
}
