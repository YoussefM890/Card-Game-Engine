import {ErrorHandler, inject, Injectable} from '@angular/core';
import {ConfigService} from './config.service';

/** What says nothing about the app. */
const NOTHING = /ResizeObserver loop|^Script error\.?$|NG0?100\b/;
/** So many from one page at most, each once. */
const MOST = 8;

/** v0.62: what broke in this page goes to the server, for the owner's list: the error and where in the code, nothing about who. */
@Injectable()
export class PageErrors extends ErrorHandler {
  private config = inject(ConfigService);
  private readonly told = new Set<string>();

  override handleError(error: any) {
    super.handleError(error);
    try {
      this.tell(error?.rejection ?? error);
    } catch {
      // (telling of an error must not make one)
    }
  }

  private tell(error: any) {
    const text = `${error?.name ?? 'Error'}: ${error?.message ?? error}`.slice(0, 500);
    if (NOTHING.test(error?.message ?? text) || this.told.has(text) || this.told.size >= MOST) return;
    this.told.add(text);
    void fetch(`${this.config.baseUrl}/api/errors`, {
      method: 'POST', headers: {'Content-Type': 'application/json'}, credentials: 'omit',
      body: JSON.stringify({text, stack: String(error?.stack ?? '').slice(0, 3000), where: location.pathname.split('/')[1] || 'home'}),
    }).catch(() => {});
  }
}
