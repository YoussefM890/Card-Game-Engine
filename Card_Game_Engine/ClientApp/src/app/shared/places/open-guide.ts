import {InjectionToken} from '@angular/core';

/** v0.63: opens the guide at the part about a place of the app (places.ts). Null while the guide can't do that: then nothing offers it. */
export const OPEN_GUIDE = new InjectionToken<((place: string) => void) | null>('OPEN_GUIDE', {providedIn: 'root', factory: () => null});
