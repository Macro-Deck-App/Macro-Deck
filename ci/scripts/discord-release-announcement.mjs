#!/usr/bin/env node
// Usage: discord-release-announcement.mjs <version> <releaseUrl> <releaseNotesFile>
// Prints the Discord webhook payload. Reads ANTHROPIC_API_KEY, GITHUB_REPOSITORY and GH_TOKEN, all optional.

import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

import { extractHighlights, parseReleaseNotes, summarizeReleaseNotes } from './release-highlights.mjs';
import { parseReleaseVersion } from './release-version.mjs';

const ReleaseColor = 0x3fb950;
const PrereleaseColor = 0xd29922;
const BugFixCategory = /bug fixes/i;

export function buildPayload(version, releaseUrl, highlights, bugFixes = 0) {
  const isPrerelease = parseReleaseVersion(version).isBeta;
  const bugFixLine = bugFixes === 1 ? '🐞 Plus 1 bug fix' : `🐞 Plus ${bugFixes} bug fixes`;
  const lines = bugFixes > 0 ? [...highlights, bugFixLine] : highlights;
  const changelogLink = `[Read the full changelog for v${version}](${releaseUrl})`;
  const description = highlights.length === 0
    ? `A new Macro Deck release is available.\n\n${changelogLink}`
    : `**Highlights**\n${lines.join('\n')}\n\n${changelogLink}`;

  return {
    embeds: [
      {
        title: `${isPrerelease ? '[Pre-Release] ' : ''}Macro Deck ${version} released`,
        url: releaseUrl,
        description,
        color: isPrerelease ? PrereleaseColor : ReleaseColor,
        footer: { text: isPrerelease ? 'Pre-release' : 'Release' }
      }
    ],
    allowed_mentions: { parse: [] }
  };
}

// An announcement without highlights beats no announcement: every summary failure degrades to that.
export async function releaseAnnouncement(version, releaseUrl, notes, apiKey, github = {}, fetchImpl = fetch) {
  const entries = parseReleaseNotes(notes);
  const bugFixes = entries.filter((entry) => BugFixCategory.test(entry.category)).length;
  let highlights = extractHighlights(notes);
  if (highlights.length > 0) {
    return buildPayload(version, releaseUrl, highlights, bugFixes);
  }
  if (!apiKey) {
    console.error('::warning::ANTHROPIC_API_KEY is not configured; announcing without highlights.');
  } else if (entries.length > bugFixes) {
    try {
      highlights = await summarizeReleaseNotes(version, notes, apiKey, github, fetchImpl);
    } catch (error) {
      console.error(`::warning::Could not summarise the release notes; announcing without highlights. ${error.message}`);
    }
  }

  return buildPayload(version, releaseUrl, highlights, bugFixes);
}

async function main(argv) {
  const [version, releaseUrl, notesFile] = argv;
  if (!version || !releaseUrl || !notesFile) {
    console.error('usage: discord-release-announcement.mjs <version> <releaseUrl> <releaseNotesFile>');
    process.exit(1);
  }

  const notes = readFileSync(notesFile, 'utf8');
  const github = { repository: process.env.GITHUB_REPOSITORY, token: process.env.GH_TOKEN };
  const payload = await releaseAnnouncement(version, releaseUrl, notes, process.env.ANTHROPIC_API_KEY, github);
  console.log(JSON.stringify(payload));
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main(process.argv.slice(2));
}
