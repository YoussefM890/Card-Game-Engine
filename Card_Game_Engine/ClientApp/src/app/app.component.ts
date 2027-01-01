import {Component, effect, OnInit, inject} from '@angular/core';
import {Title} from '@angular/platform-browser';
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from 'rxjs';
import {RouterOutlet} from '@angular/router';

import {FormBuilder, FormGroup, ReactiveFormsModule} from "@angular/forms";







import {CardZoomComponent} from "./shared/components/card-zoom/card-zoom.component";
import {OwnerMessageComponent} from "./shared/components/owner-message.component";
import {SignalRService} from "./shared/services/signalr.service";
import {ThemeService} from "./shared/services/theme.service";
import {OwnerService} from "./shared/services/owner.service";
import {InstallService} from "./shared/services/install.service";
import {VisitService} from "./shared/services/visit.service";
import {SamsRoomService} from "./tutorial/sams-room.service";
import {TutorialComponent} from "./tutorial/tutorial.component";
import {GuideMenuComponent} from "./guide/guide-menu.component";
import {GuidePanelComponent} from "./guide/guide-panel.component";
import {GuideService} from "./guide/guide.service";

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ReactiveFormsModule, CardZoomComponent, OwnerMessageComponent, TutorialComponent, GuideMenuComponent, GuidePanelComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent implements OnInit{
  private fb = inject(FormBuilder);
  protected signalRService = inject(SignalRService);
  protected guide = inject(GuideService);
  protected samsRoom = inject(SamsRoomService);
  // Created with the app, so every page (the invite page too) starts in the player's own look
  private theme = inject(ThemeService);
  // Created with the app, not with the home page: the browser offers to install once, early, on whatever page
  // the visit starts (an invite link too), and the home page's button needs that offer kept
  private installer = inject(InstallService);

  // Created with the app: it tells the server which page is open (numbers for the owner, never who)
  private visit = inject(VisitService);

  private owner = inject(OwnerService);
  private tab = inject(Title);
  private readonly appName = this.tab.getTitle();

  title = 'ClientApp';
  connectionState = toSignal(this.signalRService.connectionState$);
  /** In a room the seat is kept; outside one there is no seat to talk about. */
  inRoom = toSignal(this.signalRService.userInfo$.pipe(map(u => !!u?.roomId)), {initialValue: false});

  constructor() {
    // The server's mark comes first in the browser's tab, where only the first letters are seen
    effect(() => {
      const mark = this.owner.me()?.mark;
      this.tab.setTitle(mark ? `${mark} · ${this.appName}` : this.appName);
    });
  }

  ngOnInit() {
    void this.owner.load();
    this.signalRService.startConnection();
  }
}
