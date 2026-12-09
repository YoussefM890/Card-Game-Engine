import {Component, computed, inject, input} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {PanelId, TablePanelsService} from '../../shared/services/table-panels.service';

/** v0.40: one panel of the side panel (Players, Variables, Host, Bots, Debugger, Table log), folded from its title. */
@Component({
  selector: 'app-table-panel',
  imports: [MatIcon],
  templateUrl: './table-panel.component.html',
  styleUrl: './table-panel.component.scss',
})
export class TablePanelComponent {
  readonly panels = inject(TablePanelsService);

  readonly id = input.required<PanelId>();
  readonly title = input.required<string>();

  readonly folded = computed(() => !!this.panels.current().panels[this.id()]?.collapsed);

  toggleFolded() {
    this.panels.setLook(this.id(), {collapsed: !this.folded()});
  }
}
