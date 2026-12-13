import { similarScripts } from './similar-scripts.util';

const script = (id: string, name: string) => ({ id, name });

describe('similarScripts', () => {
  const scripts = [
    script('1', 'Stream start'),
    script('2', 'Start stream'),
    script('3', 'Go live'),
    script('4', 'Streaming setup'),
    script('5', 'Mute mic'),
  ];

  it('lists every script by name when nothing is typed', () => {
    expect(similarScripts(scripts, '  ').map(s => s.name))
      .toEqual(['Go live', 'Mute mic', 'Start stream', 'Stream start', 'Streaming setup']);
  });

  it('puts the same name first, then names starting with it, then names containing it', () => {
    expect(similarScripts(scripts, 'stream').map(s => s.name))
      .toEqual(['Stream start', 'Streaming setup', 'Start stream']);
    expect(similarScripts(scripts, 'Stream Start!').map(s => s.name)[0]).toBe('Stream start');
  });

  it('finds names that share a word in another order', () => {
    expect(similarScripts(scripts, 'live show').map(s => s.name)).toEqual(['Go live']);
  });

  it('does not list unrelated names', () => {
    expect(similarScripts(scripts, 'lights')).toEqual([]);
  });

  it('matches names written in Cyrillic and CJK scripts', () => {
    const localized = [script('a', 'Начать стрим'), script('b', '直播开始'), script('c', 'Mute')];

    expect(similarScripts(localized, 'стрим').map(s => s.id)).toEqual(['a']);
    expect(similarScripts(localized, '直播').map(s => s.id)).toEqual(['b']);
  });
});
