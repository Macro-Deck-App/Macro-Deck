const ANIMATED_WEBP =
  'data:image/webp;base64,UklGRoQAAABXRUJQVlA4WAoAAAACAAAAAAAAAAAAQU5JTQYAAAAAAAAAAABBTk1GKAAAAAAAAAAAAAAAAAAAAGQAAAJWUDhMDwAAAC8AAAAABxD9j/4HIqL/AQBBTk1GKAAAAAAAAAAAAAAAAAAAAGQAAABWUDhMDwAAAC8AAAAABxDR//4HIqL/AQA=';
const RELEASE_AFTER_MS = 3000;

export interface WebpProbeImage {
  addEventListener(type: 'load' | 'error', listener: () => void): void;
  width: number;
  height: number;
  src: string;
}

let supported = true;

export function webpSupported(): boolean {
  return supported;
}

// The probe is animated: an engine that draws only still WebP must fall back as well.
// Running out of time releases the caller without an answer, which a late event still records.
export function detectWebpSupport(
  createImage: () => WebpProbeImage = () => new Image(),
  releaseAfterMs: number = RELEASE_AFTER_MS,
): Promise<boolean> {
  return new Promise(resolve => {
    let image: WebpProbeImage;
    try {
      image = createImage();
    } catch {
      resolve(supported);
      return;
    }

    const record = (answer: boolean): void => {
      supported = answer;
      resolve(answer);
    };
    image.addEventListener('load', () => record(image.width > 0 && image.height > 0));
    image.addEventListener('error', () => record(false));
    setTimeout(() => resolve(supported), releaseAfterMs);
    image.src = ANIMATED_WEBP;
  });
}
