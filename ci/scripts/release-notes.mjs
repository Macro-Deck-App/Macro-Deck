#!/usr/bin/env node
// Usage: release-notes.mjs <version> <targetCommit> [previousTag]
// Prints the release notes. Reads GITHUB_REPOSITORY, GH_TOKEN and optionally ANTHROPIC_API_KEY, runs git here.

import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

import { HighlightsHeading, summarizeReleaseNotes } from './release-highlights.mjs';
import { compareReleaseVersions, parseReleaseVersion } from './release-version.mjs';

const ReleaseConfigUrl = new URL('../../.github/release.yml', import.meta.url);
const MainBranch = 'main';
const StableBranches = /^(main|production|hotfix\/.+)$/;
const FetchConcurrency = 8;
const CollapsedCategories = /dependencies|plugin sdk/i;
const TeamAssociations = new Set(['OWNER', 'MEMBER', 'COLLABORATOR']);

function tryParse(version) {
  try {
    return parseReleaseVersion(version);
  } catch {
    return null;
  }
}

function unquote(value) {
  const trimmed = value.trim();
  return /^(['"]).*\1$/.test(trimmed) ? trimmed.slice(1, -1) : trimmed;
}

// Only the subset of GitHub's release.yml this repository uses; anything else fails loudly.
export function parseReleaseConfig(text) {
  const excludeLabels = [];
  const categories = [];
  let section = null;
  let list = null;
  for (const raw of String(text).split(/\r?\n/)) {
    const line = raw.trim();
    if (line === '' || line.startsWith('#') || line === 'changelog:') {
      continue;
    }

    const title = /^- title:\s*(.+)$/.exec(line);
    const item = /^- (.+)$/.exec(line);
    if (line === 'exclude:' || line === 'categories:') {
      section = line.slice(0, -1);
      list = null;
    } else if (title && section === 'categories') {
      categories.push({ title: unquote(title[1]), labels: [] });
      list = null;
    } else if (line === 'labels:' && (section === 'exclude' || categories.length > 0)) {
      list = section === 'exclude' ? excludeLabels : categories.at(-1).labels;
    } else if (item && list) {
      list.push(unquote(item[1]));
    } else {
      throw new Error(`Unsupported line in .github/release.yml: ${line}`);
    }
  }

  return { excludeLabels, categories };
}

// Squash and merge commits both end in (#n); a commit that names an issue is dropped when it is no pull request.
export function pullRequestNumbers(subjects) {
  const numbers = new Set();
  for (const subject of subjects) {
    const match = /\(#(\d+)\)\s*$/.exec(subject) ?? /^Merge pull request #(\d+) /.exec(subject);
    if (match) {
      numbers.add(Number(match[1]));
    }
  }
  return [...numbers].sort((left, right) => left - right);
}

export function listedPullRequests(body, repository) {
  const escaped = repository.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const pattern = new RegExp(`https://github\\.com/${escaped}/pull/(\\d+)`, 'g');
  return new Set([...String(body ?? '').matchAll(pattern)].map((match) => Number(match[1])));
}

// A pull request reaches a release by commit ancestry, which is not the same as being new to its readers:
// hotfixes arrive on main through the production merge, and a rebuilt hotfix branch repeats its commits.
export function selectPullRequests({ version, repository, pullRequests, releases }) {
  const current = parseReleaseVersion(version);
  const earlier = releases
    .map((release) => ({ ...release, parsed: tryParse(release.version) }))
    .filter(({ parsed }) => parsed !== null && compareReleaseVersions(parsed.version, current.version) < 0)
    .filter(({ parsed }) => current.isBeta || !parsed.isBeta)
    .map((release) => ({ ...release, listed: listedPullRequests(release.body, repository) }));

  const included = [];
  const carried = new Set();
  for (const pullRequest of pullRequests) {
    const shippedIn = earlier.filter((release) => release.listed.has(pullRequest.number));
    const onBranch = current.isBeta ? pullRequest.base === MainBranch : StableBranches.test(pullRequest.base);
    if (shippedIn.length === 0 && onBranch) {
      included.push(pullRequest);
      continue;
    }

    if (current.isBeta) {
      for (const release of shippedIn.filter(({ parsed }) => !parsed.isBeta)) {
        carried.add(release.parsed.version);
      }
    }
  }

  return {
    included,
    carriedReleases: [...carried].sort(compareReleaseVersions)
  };
}

function joinWithAnd(items) {
  return items.length < 2 ? items.join('') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

function entryLine({ number, title, url, author, credited }) {
  return `* ${title} ([#${number}](${url}))${credited ? ` by @${author}` : ''}`;
}

function blankLine(lines) {
  return lines.at(-1) === '' ? [] : [''];
}

export function renderReleaseNotes({
  repository,
  version,
  previousTag,
  config,
  pullRequests,
  carriedReleases = [],
  highlights = []
}) {
  const excluded = new Set(config.excludeLabels);
  const sections = config.categories.map((category) => ({ ...category, entries: [] }));
  const ordered = [...pullRequests].sort((left, right) => left.mergedAt.localeCompare(right.mergedAt)
    || left.number - right.number);
  for (const pullRequest of ordered) {
    if (pullRequest.labels.some((label) => excluded.has(label))) {
      continue;
    }

    const section = sections.find(({ labels }) => labels.some((label) => label === '*'
      || pullRequest.labels.includes(label)));
    section?.entries.push(pullRequest);
  }

  const lines = highlights.length > 0
    ? [HighlightsHeading, ...highlights.map((highlight) => `- ${highlight}`), '', "## What's Changed"]
    : ["## What's Changed"];
  for (const section of sections.filter(({ entries }) => entries.length > 0)) {
    lines.push(`### ${section.title}`);
    const entries = section.entries.map(entryLine);
    if (CollapsedCategories.test(section.title)) {
      const count = entries.length === 1 ? '1 pull request' : `${entries.length} pull requests`;
      // An HTML block runs until a blank line, so without one the next heading is swallowed as raw text.
      lines.push('<details>', `<summary>${count}</summary>`, '', ...entries, '', '</details>', '');
    } else {
      lines.push(...entries);
    }
  }

  if (carriedReleases.length > 0) {
    const links = carriedReleases.map((release) => `[${release}](https://github.com/${repository}/releases/tag/v${release})`);
    lines.push(...blankLine(lines), `Also includes every change from ${joinWithAnd(links)}.`);
  }

  const changelog = previousTag
    ? `https://github.com/${repository}/compare/${previousTag}...v${version}`
    : `https://github.com/${repository}/commits/v${version}`;
  lines.push(...blankLine(lines), `**Full Changelog**: ${changelog}`);
  return `${lines.join('\n')}\n`;
}

async function githubJson(path, token, fetchImpl, { allowMissing = false } = {}) {
  const response = await fetchImpl(`https://api.github.com${path}`, {
    headers: {
      accept: 'application/vnd.github+json',
      'x-github-api-version': '2022-11-28',
      ...(token ? { authorization: `Bearer ${token}` } : {})
    }
  });
  if (allowMissing && response.status === 404) {
    return null;
  }
  if (!response.ok) {
    throw new Error(`GitHub API ${path} answered ${response.status}: ${await response.text()}`);
  }
  return response.json();
}

async function fetchReleases(repository, token, fetchImpl) {
  const releases = [];
  for (let page = 1; ; page += 1) {
    const batch = await githubJson(`/repos/${repository}/releases?per_page=100&page=${page}`, token, fetchImpl);
    releases.push(...batch.filter((release) => !release.draft && release.tag_name.startsWith('v'))
      .map((release) => ({ version: release.tag_name.slice(1), body: release.body ?? '' })));
    if (batch.length < 100) {
      return releases;
    }
  }
}

async function fetchPullRequests(repository, numbers, token, fetchImpl) {
  const results = [];
  const queue = [...numbers];
  async function worker() {
    while (queue.length > 0) {
      const number = queue.shift();
      const pull = await githubJson(`/repos/${repository}/pulls/${number}`, token, fetchImpl, { allowMissing: true });
      if (pull?.merged_at) {
        results.push({
          number,
          title: pull.title,
          author: pull.user?.login ?? 'ghost',
          credited: pull.user?.type !== 'Bot' && !TeamAssociations.has(pull.author_association),
          url: pull.html_url,
          labels: pull.labels.map((label) => label.name),
          base: pull.base.ref,
          mergedAt: pull.merged_at
        });
      }
    }
  }
  await Promise.all(Array.from({ length: FetchConcurrency }, worker));
  return results.sort((left, right) => left.number - right.number);
}

// Notes without highlights beat no notes: a failed summary only costs the highlights block.
async function releaseHighlights(version, notes, apiKey, github, summarize) {
  if (!apiKey) {
    console.error('::warning::ANTHROPIC_API_KEY is not configured; the release notes have no highlights.');
    return [];
  }
  try {
    return await summarize(version, notes, apiKey, github);
  } catch (error) {
    console.error(`::warning::Could not write the highlights; the release notes have none. ${error.message}`);
    return [];
  }
}

export async function generateReleaseNotes({
  version,
  target,
  previousTag,
  repository,
  token,
  apiKey,
  git,
  fetchImpl = fetch,
  summarize = summarizeReleaseNotes
}) {
  const range = previousTag ? `${previousTag}..${target}` : target;
  const subjects = git(['log', '--format=%s', range]).split('\n').filter(Boolean);
  const [pullRequests, releases] = await Promise.all([
    fetchPullRequests(repository, pullRequestNumbers(subjects), token, fetchImpl),
    fetchReleases(repository, token, fetchImpl)
  ]);
  const { included, carriedReleases } = selectPullRequests({ version, repository, pullRequests, releases });
  const notes = {
    repository,
    version,
    previousTag,
    config: parseReleaseConfig(readFileSync(ReleaseConfigUrl, 'utf8')),
    pullRequests: included,
    carriedReleases
  };
  const plain = renderReleaseNotes(notes);
  const highlights = included.length > 0
    ? await releaseHighlights(version, plain, apiKey, { repository, token }, summarize)
    : [];
  return highlights.length > 0 ? renderReleaseNotes({ ...notes, highlights }) : plain;
}

async function main(argv) {
  const [version, target, previousTag] = argv;
  const repository = process.env.GITHUB_REPOSITORY;
  if (!version || !target || !repository) {
    console.error('usage: GITHUB_REPOSITORY=owner/name release-notes.mjs <version> <targetCommit> [previousTag]');
    process.exit(1);
  }

  try {
    process.stdout.write(await generateReleaseNotes({
      version,
      target,
      previousTag: previousTag || null,
      repository,
      token: process.env.GH_TOKEN,
      apiKey: process.env.ANTHROPIC_API_KEY,
      git: (args) => execFileSync('git', args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
    }));
  } catch (error) {
    console.error(error instanceof Error ? error.message : String(error));
    process.exit(1);
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main(process.argv.slice(2));
}
