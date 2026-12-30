import {ApplicationConfig, ErrorHandler, provideBrowserGlobalErrorListeners, provideZoneChangeDetection} from "@angular/core";
import {provideRouter, withInMemoryScrolling} from '@angular/router';

import {routes} from './app.routes';
import {PageErrors} from './shared/services/page-errors';
import {provideAnimationsAsync} from '@angular/platform-browser/animations/async';
import {provideMarkdown} from "ngx-markdown";
import {provideHttpClient} from "@angular/common/http";
import {MAT_TOOLTIP_DEFAULT_OPTIONS, MatTooltipDefaultOptions} from "@angular/material/tooltip";
/**
 * Tooltips never get in the way: the pointer passes through them (so the option or button under a tooltip can
 * still be hovered and clicked), and they wait a moment before showing. Tooltips on list options sit to the
 * right of the list (matTooltipPosition="right" on each mat-option), never over the next option.
 */
const tooltipDefaults: MatTooltipDefaultOptions = {
  showDelay: 400,
  hideDelay: 0,
  touchendHideDelay: 1500,
  disableTooltipInteractivity: true,
};

export const appConfig: ApplicationConfig = {
  providers: [
    // Still on zone.js (Angular 21 apps are zoneless by default); going zoneless is a later step.
    provideZoneChangeDetection(),
    // v0.62: what breaks in a page is told to the server (also what breaks outside of Angular)
    provideBrowserGlobalErrorListeners(),
    {provide: ErrorHandler, useClass: PageErrors},
    {provide: MAT_TOOLTIP_DEFAULT_OPTIONS, useValue: tooltipDefaults},    provideRouter(routes, withInMemoryScrolling({scrollPositionRestoration: 'top'})),
    provideAnimationsAsync(),
    provideHttpClient(),
    provideMarkdown(),
  ]
};
