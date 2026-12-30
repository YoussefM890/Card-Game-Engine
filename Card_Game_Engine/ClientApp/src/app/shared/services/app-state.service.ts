import {computed, Injectable, signal} from '@angular/core';

/** What the server tells every page of the app itself (AppSwitches on the server). */
export interface AppState {
  /** What the owner says to everybody. */
  message: string | null;
  messageId: number;
  /** Whether the AIs answer. */
  ai: boolean;
  /** Whether new rooms can be made. */
  rooms: boolean;
  /** Whether chats with the AI are saved: where one is written, the page says so. */
  savesChats: boolean;
  /** Whether this page can send the owner a note. */
  notes: boolean;
}

const AT_FIRST: AppState = {message: null, messageId: 0, ai: true, rooms: true, savesChats: false, notes: false};

/** v0.62: what the owner switched in the app. The server holds to it by itself: here it is only shown. */
@Injectable({providedIn: 'root'})
export class AppStateService {
  readonly state = signal<AppState>(AT_FIRST);
  /** The server has said how things stand. */
  readonly known = computed(() => this.state() !== AT_FIRST);
}
