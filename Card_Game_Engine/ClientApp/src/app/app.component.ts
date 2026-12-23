import {Component, OnInit, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from 'rxjs';
import {RouterOutlet} from '@angular/router';

import {FormBuilder, FormGroup, ReactiveFormsModule} from "@angular/forms";







import {CardZoomComponent} from "./shared/components/card-zoom/card-zoom.component";
import {SignalRService} from "./shared/services/signalr.service";
import {ThemeService} from "./shared/services/theme.service";
import {InstallService} from "./shared/services/install.service";

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ReactiveFormsModule, CardZoomComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent implements OnInit{
  private fb = inject(FormBuilder);
  private signalRService = inject(SignalRService);
  // Created with the app, so every page (the invite page too) starts in the player's own look
  private theme = inject(ThemeService);
  // Created with the app, not with the home page: the browser offers to install once, early, on whatever page
  // the visit starts (an invite link too), and the home page's button needs that offer kept
  private installer = inject(InstallService);

  title = 'ClientApp';
  connectionState = toSignal(this.signalRService.connectionState$);
  /** In a room the seat is kept; outside one there is no seat to talk about. */
  inRoom = toSignal(this.signalRService.userInfo$.pipe(map(u => !!u?.roomId)), {initialValue: false});
  ngOnInit() {
    this.signalRService.startConnection();
  }
}
