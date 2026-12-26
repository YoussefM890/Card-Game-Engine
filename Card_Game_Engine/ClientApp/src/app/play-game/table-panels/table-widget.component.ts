import {Component, computed, inject, input, output, TemplateRef} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {TablePanelsService, WidgetId} from '../../shared/services/table-panels.service';

/**
 * v0.40: a copy of Players or Variables on the table itself (the side panel keeps its own). While arranging it is
 * dragged by any part of it, sized from its corner, and gets its background, Minimal and a close button.
 */
@Component({
  selector: 'app-table-widget',
  imports: [NgTemplateOutlet, MatIcon, MatTooltip],
  templateUrl: './table-widget.component.html',
  styleUrl: './table-widget.component.scss',
})
export class TableWidgetComponent {
  readonly panels = inject(TablePanelsService);

  readonly id = input.required<WidgetId>();
  readonly title = input.required<string>();
  readonly template = input.required<TemplateRef<unknown>>();
  /** It brings its own look (the turn bar): no card, title or background here. */
  readonly bare = input(false);
  readonly grab = output<PointerEvent>();
  readonly resize = output<PointerEvent>();

  readonly look = computed(() => this.panels.current().widgets[this.id()] ?? {});
  readonly background = computed(() => {
    this.panels.current();
    return this.panels.widgetBackground(this.id());
  });

  setBackground(percent: string) {
    this.panels.setWidget(this.id(), {background: Number(percent) / 100});
  }

  toggleMinimal() {
    this.panels.setWidget(this.id(), {minimal: !this.look().minimal});
  }

  close() {
    this.panels.setWidget(this.id(), {shown: false});
  }

  onDown(event: PointerEvent) {
    if (!this.panels.arranging() || event.button !== 0) return;
    if ((event.target as HTMLElement).closest('.widget-tools, .resize-handle')) return;
    this.grab.emit(event);
  }

  onResize(event: PointerEvent) {
    if (event.button !== 0) return;
    event.stopPropagation();
    this.resize.emit(event);
  }
}
