import { uiResourceUrl } from './ui-resource';
import { detectWebpSupport, webpSupported, type WebpProbeImage } from './webp-support';

interface FakeImage extends WebpProbeImage {
  fire(type: 'load' | 'error'): void;
}

function probeImage(): FakeImage {
  const listeners: Record<string, () => void> = {};
  return {
    width: 0,
    height: 0,
    src: '',
    addEventListener: (type, listener) => {
      listeners[type] = listener;
    },
    fire: type => listeners[type]?.(),
  };
}

function decode(image: FakeImage): void {
  image.width = 1;
  image.height = 1;
  image.fire('load');
}

describe('webp support', () => {
  const resource = { resourceId: 'r', contentHash: 'h' };

  afterEach(async () => {
    const image = probeImage();
    const restored = detectWebpSupport(() => image);
    decode(image);
    await restored;
  });

  it('asks for the stored picture in a browser that draws animated webp', async () => {
    const image = probeImage();
    const answer = detectWebpSupport(() => image);
    decode(image);

    expect(await answer).toBeTrue();
    expect(image.src).toMatch(/^data:image\/webp;base64,/);
    expect(uiResourceUrl('http://host', resource, 128)).toBe('http://host/api/ui/resources/r?v=h&size=128');
  });

  it('asks for the legacy format once the browser failed to decode webp', async () => {
    const image = probeImage();
    const answer = detectWebpSupport(() => image);
    image.fire('error');

    expect(await answer).toBeFalse();
    expect(uiResourceUrl('http://host', resource, 128)).toBe('http://host/api/ui/resources/r?v=h&size=128&format=legacy');
    expect(uiResourceUrl('http://host', { resourceId: 'r' })).toBe('http://host/api/ui/resources/r?format=legacy');
  });

  it('treats a picture that loads without a size as not drawn', async () => {
    const image = probeImage();
    const answer = detectWebpSupport(() => image);
    image.fire('load');

    expect(await answer).toBeFalse();
  });

  it('lets a slow browser start without deciding against webp, and takes its late answer', async () => {
    const failed = probeImage();
    const first = detectWebpSupport(() => failed);
    failed.fire('error');
    await first;

    const slow = probeImage();
    await detectWebpSupport(() => slow, 1);
    expect(webpSupported()).toBeFalse();

    decode(slow);
    expect(webpSupported()).toBeTrue();
  });

  it('keeps asking for the stored picture where no image can be created', async () => {
    const answer = await detectWebpSupport(() => {
      throw new Error('no Image here');
    });

    expect(answer).toBeTrue();
  });
});
