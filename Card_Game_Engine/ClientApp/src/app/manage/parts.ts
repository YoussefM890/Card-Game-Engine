import {Type} from '@angular/core';

/** One part of the owner's page. Another one is one more entry here, and its addresses on the server stand under api/owner. */
export interface ManagePart {
  /** Its address: /manage/<path>. */
  path: string;
  name: string;
  icon: string;
  load: () => Promise<Type<unknown>>;
}

/** The first one opens at /manage itself. */
export const PARTS: ManagePart[] = [
  {path: 'now', name: 'Now', icon: 'sensors', load: () => import('./now-part/now-part.component').then(m => m.NowPartComponent)},
  {path: 'sam', name: 'Sam', icon: 'school', load: () => import('./sam-part/sam-part.component').then(m => m.SamPartComponent)},
  {path: 'over-time', name: 'Over time', icon: 'show_chart', load: () => import('./over-time-part/over-time-part.component').then(m => m.OverTimePartComponent)},
  {path: 'chats', name: 'AI chats', icon: 'forum', load: () => import('./chats-part/chats-part.component').then(m => m.ChatsPartComponent)},
  {path: 'games', name: 'Made games', icon: 'extension', load: () => import('./made-part/made-part.component').then(m => m.MadePartComponent)},
  {path: 'errors', name: 'Errors', icon: 'bug_report', load: () => import('./errors-part/errors-part.component').then(m => m.ErrorsPartComponent)},
  {path: 'notes', name: 'Notes', icon: 'rate_review', load: () => import('./notes-part/notes-part.component').then(m => m.NotesPartComponent)},
  {path: 'library', name: 'Library', icon: 'collections_bookmark', load: () => import('./library-part/library-part.component').then(m => m.LibraryPartComponent)},
];
