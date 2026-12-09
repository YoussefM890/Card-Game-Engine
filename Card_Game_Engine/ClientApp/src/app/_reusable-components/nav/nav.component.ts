import {Component, OnDestroy, OnInit, input, inject} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {copyToClipboard} from "../../shared/functions/global";
import {MatTooltip} from "@angular/material/tooltip";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {RouterLink} from "@angular/router";
import {FormsModule} from "@angular/forms";
import {SignalRService} from "../../shared/services/signalr.service";
import {UserInfo} from "../../shared/models/classes/user-info";
import {Subscription} from "rxjs";
import {MatDialog} from "@angular/material/dialog";
import {MatSnackBar} from "@angular/material/snack-bar";
import {GuideComponent} from "../../guide/guide.component";
import {THEMES, ThemeService} from "../../shared/services/theme.service";
import {SoundService} from "../../shared/services/sound.service";
import {TablePanelsService} from "../../shared/services/table-panels.service";
import {AppearanceSettingsComponent} from "../../shared/components/appearance-settings/appearance-settings.component";

@Component({
  selector: 'app-nav',
  imports: [
    MatIcon,
    MatTooltip,
    RouterLink,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
    FormsModule,
  ],
  templateUrl: './nav.component.html',
  styleUrl: './nav.component.scss'
})
export class NavComponent implements OnInit, OnDestroy {
  private service = inject(SignalRService);
  private dialog = inject(MatDialog);
  private snackbar = inject(MatSnackBar);
  themeService = inject(ThemeService);
  sound = inject(SoundService);
  /** v0.40: full screen, offered on the play screen. */
  tablePanels = inject(TablePanelsService);

  userInfoSubscription: Subscription
  readonly parentComponent = input<string>(undefined);
  showRoomId: boolean = false;
  userInfo: UserInfo;
  /** What the person is typing in the name menu. */
  newName = '';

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

  /** Copies the invite link (/join/<room id>): opening it joins this room. */
  copyRoomId() {
    copyToClipboard(`${location.origin}/join/${this.userInfo.roomId}`);
    this.snackbar.open('Invite link copied. Send it to your friends.', '', {duration: 2500});
  }

  /** The room ID stays private on screen (screenshots, streams): only its last four characters show. */
  shortHiddenRoomId(): string {
    const id = this.userInfo?.roomId ?? '';
    return '\u2022\u2022\u2022\u2022' + id.slice(-4).toUpperCase();
  }

  /** Changes the name the others see in this room (and remembers it for next time). */
  async rename() {
    const name = this.newName.trim();
    if (!name || name === this.userInfo?.name) return;
    try {
      await this.service.rename(name);
    } catch {
      this.snackbar.open("Couldn't change your name. Check your connection and try again.", '', {duration: 3000});
    }
  }

  leaveRoom() {
    this.service.leaveRoom();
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
