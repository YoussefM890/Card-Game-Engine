import {Component, Inject, Input, Optional} from '@angular/core';
import {CommonModule} from '@angular/common';
import {MatToolbar} from '@angular/material/toolbar';
import {MatIcon} from '@angular/material/icon';
import {MatIconButton} from '@angular/material/button';
import {MatDialogClose} from '@angular/material/dialog';
import {EMBEDDED_SECTION} from '../../create-game/section-host/section-host.component';

@Component({
  selector: 'app-dialog-header',
  standalone: true,
  imports: [
    CommonModule,
    MatToolbar,
    MatIcon,
    MatIconButton,
    MatDialogClose,
  ],
  templateUrl: './dialog-header.component.html',
  styleUrl: './dialog-header.component.scss'
})
export class DialogHeaderComponent {
  @Input() title: string = '';
  @Input() icon?: string;

  /** Shown as a builder page: the page has its own title, so the dialog bar hides. */
  constructor(@Optional() @Inject(EMBEDDED_SECTION) public embedded: boolean | null) {
  }
}
