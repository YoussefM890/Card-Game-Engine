import {CardLook} from "./look";
import {CARD_LOOKS} from "./looks-card";
import {COUNTED_LOOKS} from "./looks-counted";
import {GAUGE_LOOKS} from "./looks-gauges";
import {NUMBER_LOOKS} from "./looks-numbers";
import {STATE_LOOKS} from "./looks-states";

/** Every way a value can be drawn, by its name in the game file. Each is an entry of its own: one more is one more entry in its group's file. */
export const LOOKS: Record<string, CardLook> = {...NUMBER_LOOKS, ...GAUGE_LOOKS, ...COUNTED_LOOKS, ...CARD_LOOKS, ...STATE_LOOKS};

/** What a look says about itself, with what it does above the most it can count. */
export const aboutLook = (look: CardLook) => look.text + (!look.limit ? ''
  : look.writes ? ` Draws ${look.limit} at most, the number says the rest.` : ` Counts to ${look.limit}, then adds a “+”.`);
