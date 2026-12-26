import {fileHashesOf} from './file-rules';

/*
 * The bytes of the maker's own files, kept in this browser by hash (IndexedDB). A database of its own: raising the
 * version of My games' would wait for every other tab of the app to close.
 */
const DB_NAME = 'cge-files';
const STORE = 'files';
/** A file no saved game names is kept this long after it was last used: the builder may still hold its game. */
const KEPT_UNUSED = 30 * 24 * 60 * 60 * 1000;

interface StoredFile {
  hash: string;
  blob: Blob;
  at: number;
}

let opened: Promise<IDBDatabase> | null = null;

function open(): Promise<IDBDatabase> {
  return opened ??= new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => request.result.createObjectStore(STORE, {keyPath: 'hash'});
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => {
      opened = null;
      reject(request.error);
    };
  });
}

const done = <T>(request: IDBRequest<T>): Promise<T> => new Promise((resolve, reject) => {
  request.onsuccess = () => resolve(request.result);
  request.onerror = () => reject(request.error);
});

const store = async (mode: IDBTransactionMode) => (await open()).transaction(STORE, mode).objectStore(STORE);

/** Keeps a file's bytes. Fails when the browser has no room or no storage (some private windows): the caller says so. */
export async function keepFile(hash: string, blob: Blob): Promise<void> {
  await done((await store('readwrite')).put({hash, blob, at: Date.now()} as StoredFile));
}

/** A file's bytes, or null when this browser hasn't got them. */
export async function storedFile(hash: string): Promise<Blob | null> {
  try {
    return ((await done((await store('readonly')).get(hash))) as StoredFile | undefined)?.blob ?? null;
  } catch {
    return null;
  }
}

/** Throws away what none of these games name and nobody added lately. */
export async function clearUnusedFiles(games: any[]): Promise<void> {
  try {
    const named = new Set(games.flatMap(fileHashesOf));
    const oldest = Date.now() - KEPT_UNUSED;
    const files = await store('readwrite');
    const cursor = files.openCursor();
    cursor.onsuccess = () => {
      const at = cursor.result;
      if (!at) return;
      const file = at.value as StoredFile;
      if (!named.has(file.hash) && file.at < oldest) at.delete();
      at.continue();
    };
  } catch {
    // No storage: nothing to clear
  }
}
