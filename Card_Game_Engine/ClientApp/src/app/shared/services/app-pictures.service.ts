import {Injectable, signal} from '@angular/core';
import {PictureFit} from "../../_reusable-components/card/card-visuals";
import {isPictureSource, pictureSlug} from "../../create-game/namespace/classes/card-pictures";

/** One of the app's own card pictures: a file under assets/cards, usable by any game. */
export interface AppPicture {
  /** What the picture is called once it is in a game ("crimson-7"). */
  id: string;
  /** Its address: a path of the app (assets/cards/mau/crimson-7.svg). A game keeps the path, not the image. */
  source: string;
}

/** A set of the app's pictures (one folder of assets/cards), in named groups. */
export interface AppPictureSet {
  id: string;
  name: string;
  /** How its pictures sit best on a card: taken by a game that has no pictures yet. */
  fit: PictureFit;
  groups: { name: string, pictures: AppPicture[] }[];
  count: number;
}

const INDEX = 'assets/cards/index.json';

/**
 * The card pictures that ship with the app (assets/cards/index.json lists them, a folder per set), offered on the
 * Deck page next to the creator's uploads. A new set is a folder and an entry in that list: nothing here changes.
 * A file that has shipped must stay where it is: games keep its path.
 */
@Injectable({providedIn: 'root'})
export class AppPicturesService {
  readonly sets = signal<AppPictureSet[]>([]);
  readonly loadError = signal<string | null>(null);
  private loaded?: Promise<void>;

  /** Reads the list (once). */
  load(): Promise<void> {
    this.loaded ??= fetch(INDEX, {cache: 'no-cache'})
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`${r.status} ${r.statusText}`)))
      .then((list: any[]) => {
        this.sets.set((Array.isArray(list) ? list : []).map(readSet).filter(set => set.count > 0));
        this.loadError.set(null);
      })
      .catch(e => {
        this.loaded = undefined;
        this.loadError.set(`The app's pictures could not be read (${e?.message ?? e}).`);
      });
    return this.loaded;
  }
}

function readSet(entry: any): AppPictureSet {
  const folder = String(entry?.folder ?? '').replace(/\/+$/, '');
  const groups = (Array.isArray(entry?.groups) ? entry.groups : []).map((group: any) => ({
    name: String(group?.name ?? ''),
    pictures: (Array.isArray(group?.files) ? group.files : [])
      .map((file: any): AppPicture => ({id: pictureSlug(String(file)), source: `${folder}/${file}`}))
      .filter((picture: AppPicture) => picture.id && isPictureSource(picture.source)),
  })).filter((group: { pictures: AppPicture[] }) => group.pictures.length > 0);
  return {
    id: String(entry?.id ?? ''),
    name: String(entry?.name ?? entry?.id ?? 'Pictures'),
    fit: entry?.fit === 'fill' || entry?.fit === 'stretch' ? entry.fit : 'fit',
    groups,
    count: groups.reduce((sum: number, group: { pictures: AppPicture[] }) => sum + group.pictures.length, 0),
  };
}
