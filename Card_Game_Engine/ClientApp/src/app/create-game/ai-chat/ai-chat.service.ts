import {Injectable, NgZone, inject} from '@angular/core';
import {ConfigService} from "../../shared/services/config.service";

export type AiRole = 'user' | 'assistant';

/** An AI backend offered by the server (GET /api/ai/providers), default first. */
export interface AiProvider {
  id: string;
  label: string;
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
}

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

  private get selected(): AiChoice | undefined {
    return this.providers.flatMap(p => this.choicesOf(p)).find(c => c.key === this.choice);
  }

  /** Loads the server's provider list once and selects the default (first provider, its default model). */
  loadProviders(): Promise<void> {
    this.providersLoaded ??= fetch(`${this.apiBase}/providers`)
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: AiProvider[]) => this.zone.run(() => {
        this.providers = list;
        if (!this.selected && list.length) {
          const first = list[0];
          const model = first.models?.find(m => m.isDefault) ?? first.models?.[0];
          this.choice = model ? `${first.id}::${model.id}` : first.id;
        }
      }))
      .catch(() => {
        this.providersLoaded = undefined; // try again next time the chat opens
      });
    return this.providersLoaded;
  }

  reset() {
    this.stop();
    this.messages = [];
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
      const response = await fetch(`${this.apiBase}/chat`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({messages: history, provider: choice.provider, model: choice.model, phase, askMode: this.askMode}),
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
        if (!reply.content && !reply.error) reply.error = 'The AI returned an empty reply.';
        reply.streaming = false;
        this.busy = false;
        this.abort = undefined;
        onUpdate();
      });
    }
  }
}
