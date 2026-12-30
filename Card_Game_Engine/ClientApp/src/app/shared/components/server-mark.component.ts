import {Component, inject} from '@angular/core';
import {OwnerService} from '../services/owner.service';

/** v0.62: the small word beside the app's name that tells one server of the app from another ("Beta"). Most servers have none. */
@Component({
  selector: 'app-server-mark',
  template: `@if (owner.me()?.mark; as mark) { <span>{{ mark }}</span> }`,
  styles: `
    span {
      display: inline-block;
      margin-left: 0.4em;
      padding: 0.3em 0.7em;
      border-radius: 999px;
      background: #ffd23f;
      color: #1b1530;
      font: 700 12px/1 var(--font-body, inherit);
      letter-spacing: 0;
      vertical-align: middle;
      white-space: nowrap;
    }
  `,
})
export class ServerMarkComponent {
  readonly owner = inject(OwnerService);
}
