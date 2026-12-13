import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

import { releaseAnnouncement } from './discord-release-announcement.mjs';
import { parseReleaseNotes } from './release-highlights.mjs';
import {
  generateReleaseNotes,
  parseReleaseConfig,
  pullRequestNumbers,
  renderReleaseNotes,
  selectPullRequests
} from './release-notes.mjs';

const repository = 'Macro-Deck-App/Macro-Deck';
const pullUrl = (number) => `https://github.com/${repository}/pull/${number}`;
const config = parseReleaseConfig(readFileSync(new URL('../../.github/release.yml', import.meta.url), 'utf8'));

function pull(number, base, labels, title = `Change ${number}`) {
  return {
    number,
    title,
    author: 'someone',
    credited: false,
    url: pullUrl(number),
    labels,
    base,
    mergedAt: `2026-12-${String(number % 28 + 1).padStart(2, '0')}T12:00:00Z`
  };
}

function releaseBody(numbers) {
  return `## What's Changed\n${numbers.map((number) => `* Change ${number} by @someone in ${pullUrl(number)}`).join('\n')}\n`;
}

test('the repository release config is read with its exclusions and categories in order', () => {
  assert.ok(config.excludeLabels.includes('internal'));
  assert.ok(config.excludeLabels.includes('area:ci'));
  assert.equal(config.categories[0].title, '🔐 Security');
  assert.deepEqual(config.categories.find(({ title }) => title.includes('Bug Fixes')).labels, ['bug', 'regression']);
});

test('a release config with keys the generator does not understand is refused', () => {
  assert.throws(() => parseReleaseConfig('changelog:\n  exclude:\n    authors:\n      - bot\n'), /Unsupported line/);
});

test('pull request numbers come from squash and merge commit subjects', () => {
  assert.deepEqual(pullRequestNumbers([
    'Update .NET to 11.0.1 for a denial of service advisory (#2037)',
    'Merge pull request #12 from someone/branch',
    'Merge main into the trigger filter branch',
    'Keep the visual editor usable with many fonts'
  ]), [12, 2037]);
});

// 27.1.0-beta.2: the production merge brought the 3.1.1 and 3.1.2 hotfixes onto main, the .NET 10 port among them.
test('a beta lists only what main gained and points to the stable releases whose hotfixes it carries', () => {
  const releases = [
    { version: '3.1.2', body: releaseBody([2038, 2015]) },
    { version: '3.1.1', body: releaseBody([1966]) },
    { version: '27.1.0-beta.1', body: releaseBody([1980]) }
  ];
  const { included, carriedReleases } = selectPullRequests({
    version: '27.1.0-beta.2',
    repository,
    releases,
    pullRequests: [
      pull(2037, 'main', ['security'], 'Update .NET to 11.0.1'),
      pull(2038, 'hotfix/3.1.2', ['security'], 'Update .NET to 10.0.16'),
      pull(2015, 'hotfix/3.1.2', ['bug']),
      pull(1966, 'hotfix/3.1.1', ['bug']),
      pull(2002, 'main', ['feature'])
    ]
  });

  assert.deepEqual(included.map(({ number }) => number), [2037, 2002]);
  assert.deepEqual(carriedReleases, ['3.1.1', '3.1.2']);
});

test('a hotfix that no stable release has shipped yet stays out of a beta without a pointer', () => {
  const { included, carriedReleases } = selectPullRequests({
    version: '27.1.0-beta.3',
    repository,
    releases: [],
    pullRequests: [pull(2050, 'hotfix/3.1.3', ['bug'])]
  });

  assert.deepEqual(included, []);
  assert.deepEqual(carriedReleases, []);
});

// 3.1.0 repeated twelve 3.0.3 hotfixes that 3.0.4 had already listed, because 3.0.4 rebuilt their commits.
test('a stable release leaves out what an earlier stable release listed but keeps what only betas listed', () => {
  const { included, carriedReleases } = selectPullRequests({
    version: '3.1.0',
    repository,
    releases: [
      { version: '3.0.4', body: releaseBody([1784]) },
      { version: '3.1.0-beta.5', body: releaseBody([1990]) },
      { version: '3.1.0', body: releaseBody([1999]) }
    ],
    pullRequests: [
      pull(1784, 'hotfix/3.0.3', ['bug']),
      pull(1990, 'main', ['feature']),
      pull(1999, 'main', ['bug']),
      pull(1500, 'feature/some-branch', ['feature'])
    ]
  });

  assert.deepEqual(included.map(({ number }) => number), [1990, 1999]);
  assert.deepEqual(carriedReleases, []);
});

test('notes group pull requests by their first category and keep the format the Discord announcement reads', () => {
  const notes = renderReleaseNotes({
    repository,
    version: '27.1.0-beta.2',
    previousTag: 'v27.1.0-beta.1',
    config,
    pullRequests: [
      pull(2005, 'main', ['feature', 'bug']),
      { ...pull(2004, 'main', ['bug', 'platform:windows']), author: 'newcomer', credited: true },
      pull(2033, 'main', ['flaky-test', 'bug']),
      pull(2041, 'main', []),
      pull(1972, 'main', ['dependencies']),
      pull(1971, 'main', ['dependencies'])
    ],
    carriedReleases: ['3.1.1', '3.1.2']
  });

  assert.equal(notes, [
    "## What's Changed",
    '### 🎉 Exciting New Features',
    `* Change 2005 ([#2005](${pullUrl(2005)}))`,
    '### 🐞 Bug Fixes',
    `* Change 2004 ([#2004](${pullUrl(2004)})) by @newcomer`,
    '### ⬆️ Dependencies',
    '<details>',
    '<summary>2 pull requests</summary>',
    '',
    `* Change 1971 ([#1971](${pullUrl(1971)}))`,
    `* Change 1972 ([#1972](${pullUrl(1972)}))`,
    '',
    '</details>',
    '',
    `Also includes every change from [3.1.1](https://github.com/${repository}/releases/tag/v3.1.1) and `
      + `[3.1.2](https://github.com/${repository}/releases/tag/v3.1.2).`,
    '',
    `**Full Changelog**: https://github.com/${repository}/compare/v27.1.0-beta.1...v27.1.0-beta.2`,
    ''
  ].join('\n'));
  assert.deepEqual(parseReleaseNotes(notes).map(({ category, number }) => [category, number]), [
    ['🎉 Exciting New Features', 2005],
    ['🐞 Bug Fixes', 2004],
    ['⬆️ Dependencies', 1971],
    ['⬆️ Dependencies', 1972]
  ]);
});

test('a collapsed category ends before the next heading so GitHub renders that heading', () => {
  const notes = renderReleaseNotes({
    repository,
    version: '27.1.0-beta.3',
    previousTag: 'v27.1.0-beta.2',
    config,
    pullRequests: [pull(2061, 'main', ['area:sdk']), pull(2063, 'main', ['dependencies'])]
  });

  assert.match(notes, /<\/details>\n\n### ⬆️ Dependencies\n/);
  assert.match(notes, /<\/details>\n\n\*\*Full Changelog\*\*/);
});

test('the highlights open the notes and the Discord announcement uses them without asking Claude again', async () => {
  const notes = renderReleaseNotes({
    repository,
    version: '27.1.0-beta.2',
    previousTag: 'v27.1.0-beta.1',
    config,
    pullRequests: [pull(2005, 'main', ['feature']), pull(2004, 'main', ['bug'])],
    highlights: ['✏️ Edit several widgets of the same type at once']
  });

  assert.ok(notes.startsWith("## ✨ Highlights\n- ✏️ Edit several widgets of the same type at once\n\n## What's Changed\n"));
  assert.deepEqual(parseReleaseNotes(notes).map(({ number }) => number), [2005, 2004]);

  const neverCalled = async () => assert.fail('the highlights are already in the notes');
  const releaseUrl = `https://github.com/${repository}/releases/tag/v27.1.0-beta.2`;
  const payload = await releaseAnnouncement('27.1.0-beta.2', releaseUrl, notes, 'key', { repository }, neverCalled);
  assert.match(payload.embeds[0].description, /^\*\*Highlights\*\*\n✏️ Edit several widgets of the same type at once\n🐞 Plus 1 bug fix\n/);
});

test('the generator reads the commit range, skips issue numbers and fails on a GitHub error', async () => {
  const pulls = {
    2037: { title: 'Update .NET to 11.0.1', labels: ['security'], base: 'main' },
    2038: { title: 'Update .NET to 10.0.16', labels: ['security'], base: 'hotfix/3.1.2' }
  };
  const requested = [];
  const fetchImpl = async (url) => {
    requested.push(url);
    const number = /\/pulls\/(\d+)$/.exec(url)?.[1];
    if (number && pulls[number]) {
      const { title, labels, base } = pulls[number];
      return Response.json({
        title,
        user: { login: 'someone' },
        html_url: pullUrl(number),
        labels: labels.map((name) => ({ name })),
        base: { ref: base },
        merged_at: '2026-12-10T21:53:00Z'
      });
    }
    if (number) {
      return new Response('Not Found', { status: 404 });
    }
    return Response.json([
      { tag_name: 'v3.1.2', draft: false, body: releaseBody([2038]) },
      { tag_name: 'v27.1.0-beta.2', draft: true, body: releaseBody([2037]) }
    ]);
  };
  const gitCalls = [];
  const git = (args) => {
    gitCalls.push(args);
    return 'Update .NET to 11.0.1 (#2037)\nMerge production into main\nUpdate .NET to 10.0.16 (#2038)\nFixes the thing (#9)\n';
  };

  const summarized = [];
  const notes = await generateReleaseNotes({
    version: '27.1.0-beta.2',
    target: 'abc123',
    previousTag: 'v27.1.0-beta.1',
    repository,
    token: 'token',
    apiKey: 'key',
    git,
    fetchImpl,
    summarize: async (version, plain) => {
      summarized.push(plain);
      return ['🛡️ Macro Deck runs on the patched .NET 11.0.1'];
    }
  });

  assert.deepEqual(gitCalls, [['log', '--format=%s', 'v27.1.0-beta.1..abc123']]);
  assert.match(notes, /Update \.NET to 11\.0\.1/);
  assert.doesNotMatch(notes, /10\.0\.16/);
  assert.match(notes, /Also includes every change from \[3\.1\.2\]/);
  assert.ok(requested.some((url) => url.endsWith('/pulls/9')));
  assert.doesNotMatch(summarized[0], /Highlights/);
  assert.match(notes, /^## ✨ Highlights\n- 🛡️ Macro Deck runs on the patched \.NET 11\.0\.1\n/);

  const withoutSummary = await generateReleaseNotes({
    version: '27.1.0-beta.2',
    target: 'abc123',
    previousTag: 'v27.1.0-beta.1',
    repository,
    token: 'token',
    apiKey: 'key',
    git,
    fetchImpl,
    summarize: async () => {
      throw new Error('Claude API answered 529');
    }
  });
  assert.equal(withoutSummary, notes.slice(notes.indexOf("## What's Changed")));

  await assert.rejects(generateReleaseNotes({
    version: '27.1.0-beta.2',
    target: 'abc123',
    previousTag: 'v27.1.0-beta.1',
    repository,
    token: 'token',
    git,
    fetchImpl: async () => new Response('rate limited', { status: 403 })
  }), /answered 403/);
});
