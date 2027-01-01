import {Component, inject} from '@angular/core';
import {RouterLink} from '@angular/router';
import {MatIcon} from '@angular/material/icon';
import {AppStateService} from '../shared/services/app-state.service';

/**
 * v0.62: what the server keeps of the people who use the app, in plain words, for everybody. Every sentence must stay true: whoever
 * changes what is kept (Services/Stats on the server; the times are in StatsStore) changes this page with it.
 */
@Component({
  selector: 'app-what-we-keep',
  imports: [MatIcon, RouterLink],
  template: `
    <main>
      <a class="back" routerLink="/home"><mat-icon aria-hidden="true">arrow_back</mat-icon>To the games</a>
      <h1>What we keep</h1>
      <p>This app is still being tested. To see what works and to fix what doesn't, its server keeps a few things. Your AI key and your internet address are
        never among them. Your name is kept in one place only, when you learn with Sam. Nothing else has a name on it or says which player it came from, unless you
        write your name into a chat or a game yourself.</p>

      <section>
        <h2>Chats with the AI</h2>
        @if (app.state().savesChats || !app.known()) {
          <p>What you write under “Create with AI” to Claude or Gemini, and what they answer, is saved to test and fix the app and to make the AI better. It is
            deleted after 90 days. Please don't write anything private in it.</p>
          <p>Under an answer you can say whether it was helpful, and why not. Your thumb, the reasons you pick and your note are saved with that answer, and deleted with
            it. When you take a thumb back, it is deleted at once, with its note.</p>
        } @else {
          <p>At the moment chats with the AI are not saved, and there are no thumbs under the answers. When that changes, the chat says so before your first message.</p>
        }
        <p>What you write also goes to the company of the AI you picked (Anthropic or Google), with your own key and under their rules. With “Use your own AI” the
          talk is in your own chat somewhere else, and we never see it.</p>
      </section>

      <section>
        <h2>Games you make</h2>
        <p>When you play a game you made or changed, a copy of its rules and its look is saved, and what doesn't work in it. Your own pictures and sounds are not
          copied, only counted. It is deleted 400 days after it was last played.</p>
      </section>

      <section>
        <h2>Learning with Sam</h2>
        <p>When you learn with Sam, we keep the names you gave him, which chapters you finished, the chapter and the step you were at last, and when you were there first and last.
          While you are in a chapter, we see that too. So the maker of this app knows who is learning and where somebody gets stuck. Nobody else sees it, and it is deleted
          400 days after your last time.</p>
        <p>A random number in your browser tells two people with the same name apart, and shows which names were used in the same browser. It is used for nothing else.</p>
      </section>

      <section>
        <h2>Numbers</h2>
        <p>How many people are here, which games are played, for how long and how they end, how many come back, and whether it is a phone or a computer. These are
          only counts, without names, kept for 400 days. Your browser remembers when it was here last and tells us only how long ago that was.</p>
      </section>

      <section>
        <h2>Mistakes of the app</h2>
        <p>When something breaks, its message is saved so it can be fixed. Names, keys and addresses are taken out first.</p>
      </section>

      <section>
        <h2>Notes you send</h2>
        <p>Sometimes there is a button “Send a note”. What you write there is saved as you write it, with the page and the game you were on, whether it is a phone or a
          computer, and the version of the app. It is deleted after 400 days at the latest. Nobody knows who wrote it unless you say so in it.</p>
      </section>

      <section>
        <h2>What stays with you</h2>
        <p>Your name, your AI keys, your saved games and your settings are kept in your own browser. Your name is shown to the people in your room and is gone from
          the server when you leave it, unless you learn with Sam (see above). Your AI key is only passed on to its AI with each message.</p>
      </section>

      <section>
        <h2>Who sees it</h2>
        <p>Only the person who makes this app, behind a password. It is used for nothing else and given to nobody. If you want a chat or a game deleted sooner, tell
          the person who sent you here what it was about and when: we can't tell by ourselves which one is yours. For what is kept of you and Sam, your name is enough.</p>
        <p>Letters, icons and a part of the look are loaded from Google and jsDelivr. As with every website you open, they see your internet address, and so does the
          company our server runs at.</p>
      </section>
    </main>
  `,
  styles: `
    :host { display: block; min-height: 100vh; min-height: 100dvh; background: var(--surface-0); color: var(--text); }
    main { max-width: 720px; margin: 0 auto; padding: var(--space-5) var(--space-4) var(--space-12); line-height: 1.6; }
    h1 { margin: var(--space-3) 0; font-family: var(--font-display, inherit); font-size: 2rem; }
    h2 { margin: var(--space-6) 0 var(--space-1); font-family: var(--font-display, inherit); font-size: 1.2rem; }
    p { margin: 0 0 var(--space-2); }
    .back { display: inline-flex; align-items: center; gap: 6px; min-height: 44px; color: var(--accent); font-weight: 600; text-decoration: none; }
  `,
})
export class WhatWeKeepComponent {
  readonly app = inject(AppStateService);
}
