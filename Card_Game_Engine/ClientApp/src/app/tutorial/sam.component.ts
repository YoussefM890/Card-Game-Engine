import {ChangeDetectionStrategy, Component, input} from '@angular/core';
import {Mood} from './chapter';

/** v0.63: Sam, a playing card with a face. */
@Component({
  selector: 'app-sam',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [class]="mood()" aria-hidden="true" viewBox="0 0 46 60">
      <rect class="body" height="57" rx="7" width="43" x="1.5" y="1.5"/>
      <text class="corner" x="6" y="14">S</text>
      <text class="corner" transform="rotate(180 23 30)" x="6" y="14">S</text>
      <g class="eyes">
        @switch (mood()) {
          @case ('laugh') {
            <path d="M12.5 27q3-4 6 0M27.5 27q3-4 6 0"/>
          }
          @case ('wow') {
            <circle cx="15.5" cy="25.5" r="3.4"/><circle cx="30.5" cy="25.5" r="3.4"/>
          }
          @default {
            <circle cx="15.5" cy="26" r="2.7"/><circle cx="30.5" cy="26" r="2.7"/>
          }
        }
      </g>
      @switch (mood()) {
        @case ('laugh') { <path class="mouth open" d="M14 34h18q-1 10-9 10t-9-10z"/> }
        @case ('wow') { <ellipse class="mouth open" cx="23" cy="39" rx="4" ry="5"/> }
        @case ('think') {
          <path class="mouth" d="M17 39h9"/><path class="brow" d="M27 19q4-3 7 0"/>
        }
        @case ('sad') { <path class="mouth" d="M15 41q8-7 16 0"/> }
        @default { <path class="mouth" d="M14 35q9 9 18 0"/> }
      }
    </svg>`,
  styles: `
    :host { display: block; }
    svg { display: block; width: 100%; height: auto; overflow: visible; filter: drop-shadow(0 3px 6px rgba(0, 0, 0, .35)); }
    .body { fill: #fffdf8; stroke: #534ab7; stroke-width: 3; }
    .corner { fill: #534ab7; font: 700 11px/1 'Inter', 'Segoe UI', sans-serif; }
    .eyes { fill: #26215c; }
    .eyes path { fill: none; stroke: #26215c; stroke-width: 2.4; stroke-linecap: round; }
    .mouth, .brow { fill: none; stroke: #26215c; stroke-width: 2.4; stroke-linecap: round; stroke-linejoin: round; }
    .mouth.open { fill: #d8587a; }
    .eyes { transform-origin: 23px 26px; }
    @media (prefers-reduced-motion: no-preference) {
      .eyes { animation: blink 5s infinite; }
      .laugh { animation: bob .5s ease-in-out 2; }
      .wow { animation: jump .45s ease-out; }
      @keyframes blink { 0%, 95%, 100% { transform: scaleY(1); } 97.5% { transform: scaleY(.1); } }
      @keyframes bob { 50% { transform: rotate(-4deg) translateY(-3px); } }
      @keyframes jump { 40% { transform: translateY(-9px); } }
    }`,
})
export class SamComponent {
  readonly mood = input<Mood>('smile');
}
