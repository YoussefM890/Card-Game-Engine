import {Component, Input, input, inject} from '@angular/core';

import {MatToolbar} from '@angular/material/toolbar';
import {MatIcon} from '@angular/material/icon';
import {MatIconButton} from '@angular/material/button';
import {MatDialogClose} from '@angular/material/dialog';
import {EMBEDDED_SECTION} from '../../create-game/section-host/section-host.component';

@Component({
  selector: 'app-dialog-header',
  imports: [
    MatToolbar,
    MatIcon,
    MatIconButton,
    MatDialogClose,
  ],
  templateUrl: './dialog-header.component.html',
  styleUrl: './dialog-header.component.scss'
})
export class DialogHeaderComponent {
  embedded = inject(EMBEDDED_SECTION, { optional: true });

  readonly title = input<string>('');
  @Input() icon?: string;
}
