import {Injectable, inject} from '@angular/core';
import {AiChatService, AiMessage} from "./ai-chat.service";
import {extractPlan} from "./ai-context";
import {AiGameService} from "./ai-game.service";
import {WayWork, afterAnswer, newWork} from "./ai-way";

/**
 * The ways to play the AI is writing in this chat (v0.44): one per reply. What happens to a reply is in
 * ai-way.ts; this keeps the work of each reply and sends the hidden rounds through the chat.
 */
@Injectable({providedIn: 'root'})
export class AiWayService {
  private chat = inject(AiChatService);
  private aiGame = inject(AiGameService);

  private works = new Map<AiMessage, WayWork>();

  work(reply: AiMessage): WayWork | null {
    return this.works.get(reply) ?? null;
  }

  clear() {
    this.works.clear();
  }

  /** A request about a game was sent: should the answer be a way to play, this is what it is made from. */
  begin(reply: AiMessage, from: Parameters<typeof newWork>[0]) {
    this.works.set(reply, newWork(from));
  }

  /** The newest plan while the reply is still being written, then the one kept. */
  plan(reply: AiMessage): string | null {
    return extractPlan(reply.content) ?? this.works.get(reply)?.plan ?? null;
  }

  /**
   * The AI's answer is in (streamed to its end, or pasted from the user's own AI). Commands are run and the AI
   * is asked to go on; a finished way to play is laid over the game. Does nothing for an ordinary reply.
   */
  async afterReply(reply: AiMessage, onUpdate: () => void) {
    const work = this.works.get(reply);
    if (!work) return;
    // v0.63: what the server has saved each round under: a thumb hangs on the answer that is shown in the end
    const kept = new Map<string, AiMessage['kept']>();
    for (;;) {
      if (reply.streaming || reply.handoff !== undefined) return;
      kept.set(reply.content, reply.kept);
      if (reply.error || reply.cut || !reply.content) { // (a reply cut short is not whole: nothing is made of it)
        // A correction that never arrived (the AI failed, the connection broke): what it wrote before stays
        if (work.fixes > 0 && work.result && work.answer) {
          reply.content = work.answer;
          reply.kept = kept.get(work.answer);
          reply.error = undefined;
          reply.cut = undefined;
          work.steps.push('The corrected version did not arrive: this is the one before.');
          work.stage = 'done';
          onUpdate();
        }
        return;
      }
      const next = await afterAnswer(work, reply.content, this.aiGame.engine, onUpdate);
      if (next === 'done' && work.answer && work.result && reply.content !== work.answer) {
        reply.content = work.answer; // the reply shows the answer its result was made from
        reply.kept = kept.get(work.answer);
        onUpdate();
      }
      if (next === null || next === 'done') return;
      // A fix round is the app's own doing: what the AI says while correcting is not shown
      await this.chat.continueReply(reply, onUpdate, next, work.fixes > 0);
    }
  }
}
