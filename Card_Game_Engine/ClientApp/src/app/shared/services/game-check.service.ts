import {Injectable} from '@angular/core';
import {ConfigService} from "./config.service";

/** Mirrors the backend's CheckSeverityEnum. */
export enum CheckSeverityEnum {
  Error = 0,
  Warning = 1,
  Tip = 2,
}

/** One finding about a game setup (from POST api/check). */
export interface GameCheck {
  severity: CheckSeverityEnum;
  message: string;
}

const CLEANUP_KEY = 'cge.import.removeDefaults';

/**
 * Checks game setups against the engine's fixed rules on the server (no AI involved), and remembers the
 * user's import preference.
 */
@Injectable({providedIn: 'root'})
export class GameCheckService {
  constructor(private config: ConfigService) {
  }

  /**
   * Whether importing removes parameters that only repeat their default. Off by default so an import
   * is loaded exactly as written; the user can switch it on in the Import dialog.
   */
  get removeDefaultsOnImport(): boolean {
    return localStorage.getItem(CLEANUP_KEY) === 'true';
  }

  set removeDefaultsOnImport(value: boolean) {
    localStorage.setItem(CLEANUP_KEY, String(value));
  }

  /** The checker's findings for a game (worst first). Network problems come back as one error. */
  async check(game: any): Promise<GameCheck[]> {
    try {
      const response = await fetch(`${this.apiBase}/check`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(game),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      return await response.json();
    } catch (e: any) {
      return [{severity: CheckSeverityEnum.Error, message: `The game could not be checked: ${e?.message ?? e}`}];
    }
  }

  /** The findings as a message asking the AI to fix them. */
  static fixRequest(checks: GameCheck[]): string {
    const lines = checks
      .filter(c => c.severity !== CheckSeverityEnum.Tip)
      .concat(checks.filter(c => c.severity === CheckSeverityEnum.Tip))
      .map(c => `- ${CheckSeverityEnum[c.severity]}: ${c.message}`);
    return `The app's game checker found these problems:\n${lines.join('\n')}\n` +
      'Please fix them (ignore any that are intended for this game) and send the complete corrected game.';
  }

  private get apiBase(): string {
    let baseUrl = this.config.baseUrl;
    if (baseUrl.includes('localhost')) baseUrl = baseUrl.replace('4200', '5000');
    return `${baseUrl}/api`;
  }
}
