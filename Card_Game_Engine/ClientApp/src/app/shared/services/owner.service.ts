import {computed, inject, Injectable, signal} from '@angular/core';
import {ConfigService} from './config.service';

/** What this browser may do on this server (api/owner/me). */
interface Me {
  signedIn: boolean;
  /** False on the computer the app is built on: whoever sits there is the owner. */
  needsPassword: boolean;
  /** The app runs from its source on this very computer: a few choices show that players never see. */
  local: boolean;
  /** Whether a password is set on the server at all. */
  canSignIn: boolean;
  tooShort: boolean;
  /** This version of the app ("0.62"). */
  app: string;
  /** What tells this server from another one ("Beta"); null on most. */
  mark: string | null;
}

/** An answer of the server that is no success: its status and what it says. */
export class OwnerError extends Error {
  constructor(readonly status: number, message: string, readonly body: any = null) {
    super(message);
  }
}

const NOBODY: Me = {signedIn: false, needsPassword: true, local: false, canSignIn: false, tooShort: false, app: '', mark: null};

/**
 * v0.62: the owner of the app, who may change its Library while it runs. The sign-in is a cookie this page can't read; every
 * call that changes something carries a header of ours, so no other website can make one.
 */
@Injectable({providedIn: 'root'})
export class OwnerService {
  private config = inject(ConfigService);
  /** Null until the server has answered. */
  readonly me = signal<Me | null>(null);
  readonly signedIn = computed(() => !!this.me()?.signedIn);
  readonly local = computed(() => !!this.me()?.local);
  private asked?: Promise<void>;

  load(): Promise<void> {
    return this.asked ??= this.ask();
  }

  private async ask() {
    const answer = await fetch(`${this.config.baseUrl}/api/owner/me`, {cache: 'no-store'}).catch(() => null);
    this.me.set(answer?.ok ? await answer.json() : NOBODY);
    if (!answer?.ok) this.asked = undefined;
  }

  /** Resolves to null when the password was right, else to what to say. */
  async signIn(password: string, stay: boolean): Promise<string | null> {
    try {
      await this.call('POST', 'sign-in', {password, stay});
    } catch (problem) {
      return problem instanceof Error ? problem.message : 'Signing in didn\'t work.';
    }
    await this.ask();
    return this.signedIn() ? null : 'The browser didn\'t keep the sign-in. Does it block cookies?';
  }

  async signOut(everywhere = false) {
    await this.call('POST', `sign-out?everywhere=${everywhere}`).catch(() => {});
    await this.ask();
  }

  /** A call to the owner's part of the server. Fails with what the server says. */
  async call<T = any>(method: 'GET' | 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown): Promise<T> {
    const answer = await this.answer(method, path, body);
    return (answer.status === 204 ? null : await answer.json().catch(() => null)) as T;
  }

  /** A file from the owner's part of the server. */
  async file(path: string): Promise<Blob> {
    const answer = await this.answer('GET', path);
    return answer.blob().catch(() => {
      throw new OwnerError(0, 'The file didn\'t arrive whole. Try again.');
    });
  }

  private async answer(method: string, path: string, body?: unknown): Promise<Response> {
    const bytes = body instanceof Blob;
    let answer: Response;
    try {
      answer = await fetch(`${this.config.baseUrl}/api/owner/${path}`, {
        method, cache: 'no-store', body: body === undefined ? undefined : bytes ? body : JSON.stringify(body),
        headers: {'X-Owner': '1', ...(body !== undefined && {'Content-Type': bytes ? 'application/octet-stream' : 'application/json'})},
      });
    } catch {
      throw new OwnerError(0, 'The server doesn\'t answer. Nothing was changed.');
    }
    if (answer.ok) return answer;
    const said = await answer.json().catch(() => null);
    if (answer.status === 401 && path !== 'sign-in') void this.ask();
    throw new OwnerError(answer.status, said?.error ?? (answer.status === 401 ? 'You are signed out. Sign in again.'
      : answer.status === 413 ? 'This is too big for the Library.' : `The server said ${answer.status}.`), said);
  }
}
