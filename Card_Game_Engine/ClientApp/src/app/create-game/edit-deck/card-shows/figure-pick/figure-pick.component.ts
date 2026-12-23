import {Component, computed, input, output, signal} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {FIGURES, FIGURE_GROUPS} from "../../../../shared/card-values/figures";

const ALL = Object.entries(FIGURES).map(([id, figure]) => ({id, ...figure, found: `${figure.name} ${figure.group} ${figure.words}`.toLowerCase()}));

/**
 * Picks one of our own drawings: the group of the one in use, and all of them in their groups when asked, with a search
 * that also knows other words for them ("damage" finds the swords).
 */
@Component({
  selector: 'app-figure-pick',
  imports: [MatIcon, MatTooltip],
  templateUrl: './figure-pick.component.html',
  styleUrl: './figure-pick.component.scss'
})
export class FigurePickComponent {
  readonly name = input.required<string>();
  /** The one in use. */
  readonly current = input.required<string>();
  readonly pick = output<string>();

  readonly count = ALL.length;
  readonly all = signal(false);
  readonly search = signal('');
  readonly groups = computed(() => {
    const words = this.search().toLowerCase().split(/\s+/).filter(word => word);
    const some = this.all() ? ALL.filter(figure => words.every(word => figure.found.includes(word)))
      : ALL.filter(figure => figure.group === FIGURES[this.current()]?.group);
    return FIGURE_GROUPS.map(name => ({name, figures: some.filter(figure => figure.group === name)})).filter(group => group.figures.length);
  });

  toggle() {
    this.all.update(all => !all);
    this.search.set('');
  }
}
