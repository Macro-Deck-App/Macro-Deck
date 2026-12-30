interface Rgb {
  r: number;
  g: number;
  b: number;
}

function parseHex(hex: string): Rgb | null {
  const value = hex.replace(/^\s+|\s+$/g, '').replace('#', '');
  if (value.length === 3) {
    return {
      r: parseInt(value.charAt(0) + value.charAt(0), 16),
      g: parseInt(value.charAt(1) + value.charAt(1), 16),
      b: parseInt(value.charAt(2) + value.charAt(2), 16),
    };
  }
  if (value.length === 6) {
    return {
      r: parseInt(value.slice(0, 2), 16),
      g: parseInt(value.slice(2, 4), 16),
      b: parseInt(value.slice(4, 6), 16),
    };
  }
  return null;
}

function toHex(channel: number): string {
  const clamped = Math.max(0, Math.min(255, Math.round(channel))).toString(16);
  return clamped.length === 1 ? `0${clamped}` : clamped;
}

export function darken(hex: string, amount: number): string {
  const rgb = parseHex(hex);
  if (rgb === null) return hex;
  const factor = 1 - amount;
  return `#${toHex(rgb.r * factor)}${toHex(rgb.g * factor)}${toHex(rgb.b * factor)}`;
}

export function withAlpha(hex: string, alpha: number): string {
  const rgb = parseHex(hex);
  return rgb === null ? hex : `rgba(${rgb.r}, ${rgb.g}, ${rgb.b}, ${alpha})`;
}
