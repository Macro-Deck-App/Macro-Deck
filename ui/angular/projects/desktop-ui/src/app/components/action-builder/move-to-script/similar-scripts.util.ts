export interface NamedScript {
  id: string;
  name: string;
}

export function normalizeScriptName(name: string): string {
  return name.toLocaleLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
}

export function similarScripts<T extends NamedScript>(scripts: readonly T[], query: string): T[] {
  const needle = normalizeScriptName(query);
  const byName = [...scripts].sort((a, b) => a.name.localeCompare(b.name));
  if (!needle) return byName;

  const needleWords = needle.split(' ').filter(word => word.length >= 3);
  const rank = (script: T): number => {
    const name = normalizeScriptName(script.name);
    if (!name) return -1;
    if (name === needle) return 0;
    if (name.startsWith(needle)) return 1;
    if (name.includes(needle) || needle.includes(name)) return 2;
    const words = name.split(' ');
    return needleWords.some(word => words.includes(word)) ? 3 : -1;
  };

  return byName
    .map(script => ({ script, rank: rank(script) }))
    .filter(entry => entry.rank >= 0)
    .sort((a, b) => a.rank - b.rank)
    .map(entry => entry.script);
}
