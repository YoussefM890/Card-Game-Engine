import {Component, computed, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {HandedOutService} from '../../shared/places/handed-out.service';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {BuilderFeaturesService} from './builder-features.service';
import {Feature, FEATURE_GROUPS, FeaturePlace, FEATURES} from './features';

/** How many places of one feature are named before "and 4 more". */
const SHOWN = 3;

/**
 * v0.63: everything the builder can do beyond the basics. One click switches a feature on and brings the maker to it; one the
 * game uses says where instead of a switch. It acts at once: the page has no Apply.
 */
@Component({
  selector: 'app-features-page',
  imports: [MatIcon],
  template: `
    @for (group of groups(); track group.title) {
      <section>
        <h2>{{ group.title }}</h2>
        <div class="features">
          @for (feature of group.features; track feature.key) {
            @let on = features.isOn(feature.key);
            @let places = features.used().get(feature.key);
            <article [attr.data-feature]="feature.key" [attr.data-place]="'features.feature:' + feature.key" [class.on]="on">
              <mat-icon aria-hidden="true">{{ feature.icon }}</mat-icon>
              <div class="words">
                <h3>{{ feature.name }}</h3>
                <p>{{ feature.about }}</p>
                @if (places) {
                  <p class="used">In use:
                    @for (place of places.slice(0, SHOWN); track $index; let last = $last) {
                      @if (place.pointer) {
                        <button (click)="goTo(place)" class="place" type="button">{{ place.words }}</button>
                      } @else {
                        {{ place.words }}
                      }{{ last ? '' : ', ' }}
                    }
                    @if (places.length > SHOWN) { and {{ places.length - SHOWN }} more }
                  </p>
                }
              </div>
              <div class="buttons">
                @if (!on) {
                  <button (click)="features.show(feature.key)" [attr.aria-label]="'Switch on ' + feature.name" class="switch" type="button">Switch on</button>
                } @else {
                  <button (click)="features.show(feature.key)" [attr.aria-label]="'Open ' + feature.name" type="button">Open</button>
                  @if (!places) {
                    <button (click)="features.turnOff(feature.key)" [attr.aria-label]="'Switch off ' + feature.name" class="off" type="button">Switch off</button>
                  }
                }
              </div>
            </article>
          }
        </div>
      </section>
    }
  `,
  styles: `
    :host { display: block; max-width: 1240px; padding-bottom: 24px; }
    h2 { margin: 20px 0 10px; font-size: 14px; font-weight: 700; color: var(--text-muted); }
    section:first-child h2 { margin-top: 0; }
    .features { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 430px), 1fr)); gap: 10px; }
    article {
      display: flex; align-items: flex-start; gap: 12px; padding: 14px; border: 1px solid var(--border); border-radius: var(--radius-md);
      background: var(--surface-1);
    }
    article > mat-icon { flex: none; color: var(--text-muted); }
    .on { border-color: var(--accent); }
    .on > mat-icon { color: var(--accent); }
    .words { flex: 1; min-width: 0; }
    h3 { margin: 0 0 2px; font-size: 16px; font-weight: 700; }
    p { margin: 0; font-size: 14px; line-height: 1.45; color: var(--text-muted); }
    .used { margin-top: 6px; font-size: 13px; color: var(--text); }
    .place { padding: 0; border: 0; background: transparent; color: var(--accent); font: inherit; text-decoration: underline; cursor: pointer; }
    .buttons { display: flex; flex-direction: column; align-items: stretch; gap: 6px; flex: none; }
    .buttons button {
      min-height: 34px; padding: 0 14px; border: 1px solid var(--border-strong); border-radius: var(--radius-control);
      background: var(--surface-2); color: var(--text); font: 600 13px var(--font-body); cursor: pointer; white-space: nowrap;
    }
    .buttons button:hover { border-color: var(--accent); }
    .buttons .switch { border-color: var(--accent); }
    .buttons .off { border-color: transparent; background: transparent; color: var(--text-muted); }
    button:focus-visible { outline: 2px solid var(--accent); outline-offset: 1px; }
    @media (pointer: coarse) { .buttons button { min-height: 42px; } .place { padding: 6px 0; } }
  `,
})
export class FeaturesPageComponent {
  readonly features = inject(BuilderFeaturesService);
  private uses = inject(NameUsesService);
  private handedOut = inject(HandedOutService);
  readonly SHOWN = SHOWN;
  /** (In the tutorial those that were handed out so far.) */
  readonly groups = computed<{ title: string, features: Feature[] }[]>(() => FEATURE_GROUPS.map(title => ({
    title, features: FEATURES.filter(feature => feature.group === title && this.handedOut.has('features.feature:' + feature.key)),
  })).filter(group => group.features.length));

  goTo(place: FeaturePlace) {
    this.uses.goTo$.next({pointer: place.pointer!});
  }
}
