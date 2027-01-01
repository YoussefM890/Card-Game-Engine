import {findPlace} from '../shared/places/places';
import {Filling} from './chapter';

const wait = (ms: number) => new Promise<void>(done => setTimeout(done, ms));

/** Waits for something on the page, a second at most. */
async function until<T>(find: () => T | null | undefined | false): Promise<T | null> {
  for (let i = 0; i < 20; i++) {
    const it = find();
    if (it) return it;
    await wait(50);
  }
  return null;
}

/** A list to pick from hangs open on the page. */
export const openList = () => document.querySelector<HTMLElement>('.cdk-overlay-pane mat-option');

/** (As a click beside it does.) */
export const closeList = () => openList() && [...document.querySelectorAll<HTMLElement>('.cdk-overlay-backdrop')].at(-1)?.click();

/**
 * It is open: the card or the part of a page that this button opens, or the list or the board that hangs open now is the one of this box.
 * `opener`: what was pressed last, before something lay over the page.
 */
export function isOpen(place: HTMLElement, opener: Element | null): boolean {
  const own = place.getAttribute('aria-expanded') ?? place.getAttribute('aria-selected');
  if (own) return own === 'true';
  if (openList()) return !!place.querySelector('[aria-expanded="true"]');
  return !!document.querySelector('mat-dialog-container') && (!opener?.isConnected || place.contains(opener));
}

/** v0.63: fills the fields of the open page in as a hand would, so the page takes it exactly as if the player did it. */
export async function fillIn(fields: readonly Filling[], still: boolean): Promise<void> {
  closeList();
  await until(() => !openList());
  for (const field of fields) {
    if ('type' in field) await type(field.type, field.text, still);
    else await pick(field.pick, field.options, still);
    if (!still) await wait(150);
  }
}

async function type(ref: string, text: string, still: boolean) {
  const place = await until(() => findPlace(ref));
  const input = place?.matches('input, textarea') ? place as HTMLInputElement : place?.querySelector<HTMLInputElement>('input, textarea');
  if (!input) return;
  input.scrollIntoView({block: 'nearest'});
  input.focus();
  const write = (value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input', {bubbles: true}));
  };
  // (a long text goes faster: no field takes more than a second, and the page draws all of it again each time)
  const step = input.type === 'number' || still ? text.length : Math.max(1, Math.ceil(text.length / (text.length > 200 ? 10 : 25)));
  for (let i = step; i < text.length + step; i += step) {
    write(text.slice(0, i));
    if (!still) await wait(30);
  }
  input.dispatchEvent(new Event('change', {bubbles: true}));
  input.blur();
}

async function pick(ref: string, names: readonly string[], still: boolean) {
  const place = await until(() => findPlace(ref));
  const list = place?.querySelector<HTMLElement>('.mat-mdc-select-trigger');
  if (!place || !list) return;
  place.scrollIntoView({block: 'nearest'});
  list.click();
  const options = await until(() => {
    const shown = Array.from(document.querySelectorAll<HTMLElement>('.cdk-overlay-pane mat-option'));
    return shown.length && shown;
  });
  if (!options) return;
  if (!still) await wait(300);
  const several = !!options[0].closest('[aria-multiselectable="true"]');
  for (const option of options) {
    const wanted = names.includes(option.textContent!.trim()), is = option.getAttribute('aria-selected') === 'true';
    if (several ? wanted !== is : wanted) option.click();
    if (several && wanted !== is && !still) await wait(250);
  }
  if (several) closeList();
  await until(() => !openList());
}
