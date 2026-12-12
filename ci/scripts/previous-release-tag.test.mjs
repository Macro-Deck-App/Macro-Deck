import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

import { previousReleaseTag } from './previous-release-tag.mjs';

const scriptPath = fileURLToPath(new URL('./previous-release-tag.mjs', import.meta.url));

// The tag list as it stood when 3.0.3 was released: a beta tagged after 3.0.2 made GitHub compare against 3.0.1.
const tags = [
  'v3.1.0-beta.2',
  'v3.0.2',
  'v3.1.0-beta.1',
  'v3.0.1',
  'v3.0.0',
  'v3.0.0-beta.20',
  'v3.0.0-beta.9'
];

test('a stable release is compared with the newest earlier stable release, never a beta', () => {
  assert.equal(previousReleaseTag('3.0.3', tags), 'v3.0.2');
  assert.equal(previousReleaseTag('3.1.0', tags), 'v3.0.2');
});

test('a beta is compared with the newest earlier release of either channel', () => {
  assert.equal(previousReleaseTag('3.1.0-beta.3', tags), 'v3.1.0-beta.2');
  assert.equal(previousReleaseTag('3.0.0-beta.21', tags), 'v3.0.0-beta.20');
});

// 27.1.0-beta.1 was compared with 3.1.0-beta.5 and listed everything 3.1.0 had already shipped.
test('a beta after a stable release of the previous line is compared with that stable release', () => {
  const afterStable = ['v3.1.0', 'v3.1.0-beta.5', 'v3.1.0-beta.4', 'v3.0.5'];
  assert.equal(previousReleaseTag('27.1.0-beta.1', afterStable), 'v3.1.0');
  assert.equal(previousReleaseTag('27.1.0-beta.2', ['v3.1.2', 'v27.1.0-beta.1', ...afterStable]), 'v27.1.0-beta.1');
});

test('a rebuild of an already tagged version still compares with the release before it', () => {
  assert.equal(previousReleaseTag('3.0.2', tags), 'v3.0.1');
});

test('no earlier release of the channel yields none, and foreign tags are ignored', () => {
  assert.equal(previousReleaseTag('3.0.0', ['v3.0.0-beta.20', 'nightly', 'v2.14.1-b3', 'v3.0.0']), null);
});

test('reads tags from stdin and prints an empty line when there is no previous release', () => {
  assert.equal(execFileSync(process.execPath, [scriptPath, '3.0.3'], { input: tags.join('\n') }).toString(), 'v3.0.2\n');
  assert.equal(execFileSync(process.execPath, [scriptPath, '3.0.0'], { input: '' }).toString(), '\n');
});
