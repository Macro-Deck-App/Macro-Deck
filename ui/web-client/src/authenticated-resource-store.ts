export type AccessTokenReader = () => string | undefined;

interface ResourceEntry {
  state: 'loading' | 'ready' | 'failed';
  objectUrl?: string;
}

/**
 * WebKit does not reliably send Macro Deck's HttpOnly access cookie for image
 * resources. Fetch the resource with the in-memory bearer token instead, then
 * expose it as a local object URL so normal <img> and CSS mask loading works.
 */
export class AuthenticatedResourceStore {
  private readonly entries: { [url: string]: ResourceEntry } = {};
  private readonly listeners: Array<() => void> = [];

  constructor(private readonly readAccessToken: AccessTokenReader) {}

  onChange(listener: () => void): () => void {
    this.listeners.push(listener);
    return () => {
      const index = this.listeners.indexOf(listener);
      if (index >= 0) this.listeners.splice(index, 1);
    };
  }

  url(sourceUrl: string | null): string | null {
    if (sourceUrl === null) return null;

    const existing = this.entries[sourceUrl];
    if (existing?.state === 'ready' && existing.objectUrl) return existing.objectUrl;
    if (existing?.state === 'loading' || existing?.state === 'failed') return null;

    const accessToken = this.readAccessToken();
    if (!accessToken) return null;

    this.entries[sourceUrl] = { state: 'loading' };
    void this.load(sourceUrl, accessToken);
    return null;
  }

  private async load(sourceUrl: string, accessToken: string): Promise<void> {
    try {
      const response = await fetch(sourceUrl, {
        headers: { Authorization: `Bearer ${accessToken}` },
        cache: 'force-cache',
      });
      if (!response.ok) throw new Error(`resource request failed: ${response.status}`);

      const objectUrl = URL.createObjectURL(await response.blob());
      const previous = this.entries[sourceUrl];
      if (previous?.objectUrl) URL.revokeObjectURL(previous.objectUrl);
      this.entries[sourceUrl] = { state: 'ready', objectUrl };
      this.notify();
    } catch {
      this.entries[sourceUrl] = { state: 'failed' };
      // Allow a later repaint/refresh to retry after authentication recovers.
      this.notify();
    }
  }

  private notify(): void {
    for (let index = 0; index < this.listeners.length; index++) this.listeners[index]();
  }
}
