import {Component, Input, OnDestroy, OnInit} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {copyToClipboard} from "../../shared/functions/global";
import {MatTooltip} from "@angular/material/tooltip";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {RouterLink} from "@angular/router";
import {SignalRService} from "../../shared/services/signalr.service";
import {UserInfo} from "../../shared/models/classes/user-info";
import {Subscription} from "rxjs";
import {MatDialog} from "@angular/material/dialog";
import {GuideComponent} from "../../guide/guide.component";
import {THEMES, ThemeService} from "../../shared/services/theme.service";
import {AppearanceSettingsComponent} from "../../shared/components/appearance-settings/appearance-settings.component";

@Component({
  selector: 'app-nav',
  standalone: true,
  imports: [
    MatIcon,
    MatTooltip,
    RouterLink,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
  ],
  templateUrl: './nav.component.html',
  styleUrl: './nav.component.scss'
})
export class NavComponent implements OnInit, OnDestroy {
  userInfoSubscription: Subscription
  @Input() parentComponent: string;
  showRoomId: boolean = false;
  userInfo: UserInfo;

  protected readonly MatTooltip = MatTooltip;

  ngOnInit(): void {
    this.listenToUserInfo();
  }

  ngOnDestroy(): void {
    if (this.userInfoSubscription) {
      this.userInfoSubscription.unsubscribe();
    }
  }

  listenToUserInfo() {
    this.userInfoSubscription = this.service.userInfo$.subscribe(userInfo => {
      this.userInfo = userInfo;
    });
  }

  copyRoomId() {
    copyToClipboard(this.userInfo.roomId)
  }

  /** The room ID stays private on screen (screenshots, streams): only its last four characters show. */
  shortHiddenRoomId(): string {
    const id = this.userInfo?.roomId ?? '';
    return '\u2022\u2022\u2022\u2022' + id.slice(-4).toUpperCase();
  }

  leaveRoom() {
    this.service.leaveRoom();
  }

  constructor(
    private service: SignalRService,
    private dialog: MatDialog,
    public themeService: ThemeService
  ) {
  }

  readonly themes = THEMES;

  setTheme(id: string) {
    this.themeService.setPlayerChoice({theme: id});
  }

  openAppearanceSettings() {
    this.dialog.open(AppearanceSettingsComponent, {width: '720px', maxWidth: '95vw', autoFocus: false});
  }

  openGuide() {
    this.dialog.open(GuideComponent, {
      maxWidth: '100vw',
      maxHeight: '100vh',
      height: '100%',
      width: '100%',
      panelClass: 'full-screen-dialog'
    });
  }
}
