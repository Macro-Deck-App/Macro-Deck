import type { ThemeDocument } from '@macro-deck/runtime';
import {
  colorToHex,
  createThemeId,
  hexToColor,
  ownValue,
  sameDocument,
  withoutValue,
  withValue,
} from './theme-document';

const EMPTY: ThemeDocument = { schemaVersion: 1, id: '', name: 'Mine', extends: 'macro-deck-3' };
const TILE = ['variants', 'dark', 'colors', 'background.tile'];

describe('theme document', () => {
  it('gives back an equal document once a set value is reset, with no empty section left', () => {
    const changed = withValue(withValue(EMPTY, TILE, '#112233'), ['metrics', 'radius.small'], 4);

    expect(ownValue(changed, TILE)).toBe('#112233');
    expect(withoutValue(withoutValue(changed, TILE), ['metrics', 'radius.small'])).toEqual(EMPTY);
    expect(EMPTY.variants).toBeUndefined();
  });

  it('keeps the other values of a section when one is reset', () => {
    const changed = withValue(withValue(EMPTY, TILE, '#112233'), ['variants', 'dark', 'colors', 'scrim'], '#000000');

    expect(withoutValue(changed, TILE).variants).toEqual({ dark: { colors: { scrim: '#000000' } } });
  });

  it('compares documents by content, not by the order the values were set in', () => {
    const left = withValue(withValue(EMPTY, ['metrics', 'space.1'], 1), ['metrics', 'space.2'], 2);
    const right = withValue(withValue(EMPTY, ['metrics', 'space.2'], 2), ['metrics', 'space.1'], 1);

    expect(sameDocument(left, right)).toBeTrue();
    expect(sameDocument(left, EMPTY)).toBeFalse();
  });

  it('writes an opacity only for a color that has one, and reads it back as the same hex', () => {
    expect(hexToColor('#AABBCC')).toBe('#aabbcc');
    expect(hexToColor('#AABBCCff')).toBe('#aabbcc');
    expect(hexToColor('transparent')).toBeNull();
    for (const hex of ['#aabbcc', '#aabbcc00', '#aabbcc26', '#aabbcc80', '#aabbccfe']) {
      expect(colorToHex(hexToColor(hex)!)).toBe(hex);
    }
  });

  it('makes an id the host accepts from any name', () => {
    for (const name of ['Sunset', '日本語テーマ', '  --  ', 'Über Größe', 'x'.repeat(100), `${'a'.repeat(49)} b`]) {
      expect(createThemeId(name)).toMatch(/^[a-z0-9]+(-[a-z0-9]+)*$/);
      expect(createThemeId(name).length).toBeLessThanOrEqual(64);
    }
    expect(createThemeId('Über Größe')).toMatch(/^uber-gro/);
    expect(createThemeId('Sunset')).not.toBe(createThemeId('Sunset'));
  });
});
