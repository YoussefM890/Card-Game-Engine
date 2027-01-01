import {Component, OnDestroy, OnInit, input, inject} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {copyToClipboard} from "../../shared/functions/global";
import {MatTooltip} from "@angular/material/tooltip";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {Router, RouterLink} from "@angular/router";
import {FormsModule} from "@angular/forms";
import {SignalRService} from "../../shared/services/signalr.service";
import {UserInfo} from "../../shared/models/classes/user-info";
import {Subscription} from "rxjs";
import {MatDialog} from "@angular/material/dialog";
import {MatSnackBar} from "@angular/material/snack-bar";
import {GuideService} from "../../guide/guide.service";
import {FormulaWordsService} from "../../shared/services/formula-words.service";
import {THEMES, ThemeService} from "../../shared/services/theme.service";
import {SoundService} from "../../shared/services/sound.service";
import {InstallService} from "../../shared/services/install.service";
import {TablePanelsService} from "../../shared/services/table-panels.service";
import {SendNoteService} from "../../shared/components/send-note/send-note.service";
import {LeaveDialogComponent} from "./leave-dialog.component";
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
  protected guide = inject(GuideService);
  private dialog = inject(MatDialog);
  private snackbar = inject(MatSnackBar);
  private router = inject(Router);
  themeService = inject(ThemeService);
  /** v0.43: Install app also sits in the phone's menu. */
  installer = inject(InstallService);
  sound = inject(SoundService);
  /** v0.40: full screen, offered on the play screen. */
  tablePanels = inject(TablePanelsService);
  /** v0.51: the Formula words page, from the builder's bar */
  formulaWords = inject(FormulaWordsService);
  /** v0.62: a note to the one who makes the app */
  notes = inject(SendNoteService);

  userInfoSubscription: Subscription
  readonly parentComponent = input<string>(undefined);
  /**
   * A page can guard leaving it (the builder asks about edits that were not applied): the bar's Play switch and
   * Leave call it with what the person is about to do and the step to run once it is fine to go on.
   */
  readonly guard = input<((action: string, next: () => void) => void) | null>(null);
  showRoomId: boolean = false;
  userInfo: UserInfo;
  /** What the person is typing in the name menu. */
  newName = '';
  /** The name form is open inside the phone menu. */
  renaming = false;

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

  /** Copies the room ID itself (for a friend who types it in). */
  copyRoomCode() {
    copyToClipboard(this.userInfo.roomId);
    this.snackbar.open('Room ID copied.', '', {duration: 2500});
  }

  /** The Play switch while the page guards leaving: asks first, then goes on. */
  guardedGo(event: Event, url: string) {
    const guard = this.guard();
    if (!guard) return;
    event.preventDefault();
    guard('leave the builder', () => this.router.navigateByUrl(url));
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

  /** Asks first: the host leaving closes the room for everyone. */
  leaveRoom() {
    const guard = this.guard();
    if (guard) {
      guard('leave the room', () => this.confirmLeave());
      return;
    }
    this.confirmLeave();
  }

  private confirmLeave() {
    this.dialog.open(LeaveDialogComponent, {
      data: {isHost: !!this.userInfo?.isRoomOwner, seatKept: this.service.playsNow},
      width: 'min(92vw, 360px)',
      maxWidth: 'none',
    }).afterClosed().subscribe(leave => {
      if (leave) this.service.leaveRoom();
    });
  }

  readonly themes = THEMES;

  setTheme(id: string) {
    this.themeService.setPlayerChoice({theme: id});
  }

  openAppearanceSettings() {
    this.dialog.open(AppearanceSettingsComponent, {
      width: 'min(720px, calc(100vw - 16px))',
      maxWidth: 'none',
      maxHeight: 'calc(var(--vh100, 100vh) - 16px)',
      autoFocus: false
    });
  }

  /** Opens the guide where it was, or at its contents the first time; pressed again it closes it. */
  openGuide() {
    if (this.guide.opened()) this.guide.close();
    else void this.guide.show();
  }
}
