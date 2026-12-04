import {Injectable, NgZone, inject} from '@angular/core';
import {ConfigService} from "../../shared/services/config.service";

export type AiRole = 'user' | 'assistant';

/** An AI backend offered by the server (GET /api/ai/providers), default first. */
export interface AiProvider {
  id: string;
  label: string;
  /** Calls a paid API with a key: the user can bring their own (AI settings). */
  takesUserKey?: boolean;
  /** The server has its own key for it. */
  hasServerKey?: boolean;
  /** Models the user can pick (one marked isDefault); empty when the provider has one fixed model. */
  models: AiModel[];
}

export interface AiModel {
  id: string;
  label: string;
  isDefault: boolean;
}

/** One entry of the chat's AI list: a provider, or one model of a provider. */
export interface AiChoice {
  key: string;
  provider: string;
  model?: string;
  label: string;
}

export interface AiMessage {
  role: AiRole;
  content: string;
  error?: string;
  streaming?: boolean;
  /** When the model started thinking (no text yet); used to show a live timer. */
  thinkingSince?: number;
  /**
   * "Use your own AI": the text to copy into the user's own chat. The message waits for the reply to be
   * pasted back (then it becomes a normal reply: questions, game card, checker).
   */
  handoff?: string;
}

/** The choice that has no server AI: the user copies the prompt into their own chat and pastes the reply. */
export const OWN_AI = 'own';
const KEYS_STORAGE = 'cge.aiKeys';

/**
 * Holds the AI game-design conversation (kept while the app is open, so closing the
 * dialog doesn't lose it) and streams replies from the backend's /api/ai/chat endpoint.
 */
@Injectable({providedIn: 'root'})
export class AiChatService {
  private config = inject(ConfigService);
  private zone = inject(NgZone);

  messages: AiMessage[] = [];
  providers: AiProvider[] = [];
  /** Key of the selected AiChoice (provider, or provider + model). */
  choice = '';
  /**
   * How much the AI asks before building: "build" (just do it), "light" (only big gaps) or "thorough"
   * (ask about every design choice). Can be changed mid-chat; it applies from the next message.
   */
  askMode: 'build' | 'light' | 'thorough' = 'light';
  busy = false;
  /** "Use your own AI" has sent its instructions in this conversation (later steps only carry new text). */
  private ownStarted = false;
  private abort?: AbortController;
  private providersLoaded?: Promise<void>;

  private get apiBase(): string {
    // Same origin: the backend serves the app, and the dev server (ng serve, any port) forwards /api to it.
    const baseUrl = this.config.baseUrl;
    return `${baseUrl}/api/ai`;
  }

  /** The choices of one provider: one per model, or the provider itself when it has no model list. */
  choicesOf(p: AiProvider): AiChoice[] {
    return p.models?.length
      ? p.models.map(m => ({key: `${p.id}::${m.id}`, provider: p.id, model: m.id, label: m.label}))
      : [{key: p.id, provider: p.id, label: p.label}];
  }

  /** The user's own API keys by provider id, kept in this browser only. */
  private get keys(): Record<string, string> {
    try {
      return JSON.parse(localStorage.getItem(KEYS_STORAGE) ?? '{}');
    } catch {
      return {};
    }
  }

  keyFor(providerId: string): string {
    return this.keys[providerId] ?? '';
  }

  setKey(providerId: string, key: string) {
    const keys = this.keys;
    if (key.trim()) keys[providerId] = key.trim(); else delete keys[providerId];
    localStorage.setItem(KEYS_STORAGE, JSON.stringify(keys));
  }

  /** Whether a provider can answer right now: a local tool, or a paid API with the server's or the user's key. */
  usable(p: AiProvider): boolean {
    return p.id === OWN_AI || !p.takesUserKey || !!p.hasServerKey || !!this.keyFor(p.id);
  }

  get usingOwnAi(): boolean {
    return this.selected?.provider === OWN_AI;
  }

  /** Providers that take the user's key, for AI settings. */
  get keyProviders(): AiProvider[] {
    return this.providers.filter(p => p.takesUserKey);
  }

  private get selected(): AiChoice | undefined {
    return this.providers.flatMap(p => this.choicesOf(p)).find(c => c.key === this.choice);
  }

  /** Loads the server's provider list once and selects the default (first provider, its default model). */
  loadProviders(): Promise<void> {
    this.providersLoaded ??= fetch(`${this.apiBase}/providers`)
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: AiProvider[]) => this.zone.run(() => {
        this.providers = [...list, {id: OWN_AI, label: 'Use your own AI (copy & paste)', models: []}];
        this.pickUsableChoice();
      }))
      .catch(() => {
        this.providersLoaded = undefined; // try again next time the chat opens
      });
    return this.providersLoaded;
  }

  /** Keeps the choice if it can answer; otherwise the first provider that can (at worst, Use your own AI). */
  pickUsableChoice() {
    const current = this.providers.find(p => p.id === this.selected?.provider);
    if (current && this.usable(current)) return;
    const first = this.providers.find(p => this.usable(p))!;
    const model = first.models?.find(m => m.isDefault) ?? first.models?.[0];
    this.choice = model ? `${first.id}::${model.id}` : first.id;
  }

  reset() {
    this.stop();
    this.messages = [];
    this.ownStarted = false;
  }

  /** "Use your own AI": the user pasted their AI's reply into a waiting step. */
  pasteReply(message: AiMessage, text: string) {
    if (!text.trim()) return;
    message.content = text.trim();
    message.handoff = undefined;
  }

  /**
   * "Use your own AI": the text to copy for a new user message. The first one carries everything the built-in
   * chat would send (instructions, guide, catalog, the conversation so far); later ones only the new text, since
   * the user's chat already has the rest.
   */
  private async handoffText(text: string, history: { role: string, content: string }[]): Promise<string> {
    if (this.ownStarted) return text.trim();
    const prompt = await this.fetchPrompt();
    const earlier = history.slice(0, -1)
      .map(m => `${m.role === 'user' ? 'Me' : 'You (earlier)'}: ${m.content}`).join('\n\n');
    this.ownStarted = true;
    return `${prompt}\n\n---\n\n# THE CONVERSATION\n\nYou are now talking with me, the user, in a plain chat (not inside the app). ` +
      `Follow the instructions above exactly as if you were the built-in assistant. When you build the game, put the ` +
      `complete configuration in one \`\`\`json block: I will paste your reply back into the app.` +
      (earlier ? `\n\nWhat we said so far:\n\n${earlier}` : '') +
      `\n\nMy message:\n\n${text.trim()}`;
  }

  /** The built-in chat's full instructions for the current question mode (GET /api/ai/prompt). */
  fetchPrompt(): Promise<string> {
    return fetch(`${this.apiBase}/prompt?askMode=${this.askMode}`)
      .then(r => r.ok ? r.text() : Promise.reject(new Error(`${r.status} ${r.statusText}`)));
  }

  stop() {
    this.abort?.abort();
  }

  /**
   * Sends a user message and streams the assistant's reply into a new message.
   * `onUpdate` is called after every chunk so the view can scroll/refresh.
   */
  async send(text: string, onUpdate: () => void, phase: 'gathering' | 'generating' = 'gathering') {
    if (this.busy || !text.trim()) return;
    this.busy = true;

    this.messages.push({role: 'user', content: text.trim()});
    const history = this.messages
      .filter(m => !m.error && m.content)
      .map(m => ({role: m.role, content: m.content}));
    const reply: AiMessage = {role: 'assistant', content: '', streaming: true};
    this.messages.push(reply);
    onUpdate();

    this.abort = new AbortController();
    try {
      if (!this.selected) await this.loadProviders();
      const choice = this.selected;
      if (!choice) throw new Error('No AI provider is available.');
      if (choice.provider === OWN_AI) {
        const handoff = await this.handoffText(text, history);
        this.zone.run(() => reply.handoff = handoff);
        return;
      }
      const response = await fetch(`${this.apiBase}/chat`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({
          messages: history, provider: choice.provider, model: choice.model, phase, askMode: this.askMode,
          apiKey: this.keyFor(choice.provider) || undefined,
        }),
        signal: this.abort.signal,
      });
      if (!response.ok || !response.body) {
        throw new Error(`Server returned ${response.status} ${response.statusText}`);
      }

      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      let done = false;
      while (!done) {
        const chunk = await reader.read();
        if (chunk.done) break;
        buffer += decoder.decode(chunk.value, {stream: true});

        // SSE events are separated by a blank line; each holds one "data: <json>" line.
        let sep: number;
        while ((sep = buffer.indexOf('\n\n')) >= 0) {
          const event = buffer.slice(0, sep);
          buffer = buffer.slice(sep + 2);
          for (const line of event.split('\n')) {
            if (!line.startsWith('data: ')) continue;
            const data = line.slice(6);
            if (data === '[DONE]') {
              done = true;
              continue;
            }
            const payload = JSON.parse(data);
            this.zone.run(() => {
              if (payload.status === 'thinking') reply.thinkingSince ??= Date.now();
              if (payload.text) reply.content += payload.text;
              if (payload.error) reply.error = payload.error;
              onUpdate();
            });
          }
        }
      }
    } catch (e: any) {
      if (e?.name !== 'AbortError') {
        reply.error = `Could not reach the AI: ${e?.message ?? e}`;
      } else if (!reply.content) {
        reply.error = 'Stopped.';
      }
    } finally {
      this.zone.run(() => {
        if (!reply.content && !reply.error && !reply.handoff) reply.error = 'The AI returned an empty reply.';
        reply.streaming = false;
        this.busy = false;
        this.abort = undefined;
        onUpdate();
      });
    }
  }
}
