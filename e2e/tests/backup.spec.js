import { readdirSync } from 'node:fs';
import { join } from 'node:path';
import { expect, test, useIsolatedHost } from './support/fixtures.js';
import {
  connectWebClient,
  createDesktopBackup,
  expectLivePush,
  openDesktop,
  openDesktopBackups,
  restoreDesktopBackup,
  signInWebClient,
  webDeck,
} from './support/pages.js';

useIsolatedHost('backup', { prepare: api => api.completeOnboarding() });

function failedLeftovers(directory) {
  const found = [];
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const path = join(directory, entry.name);
    if (entry.name.includes('.failed-')) {
      found.push(path);
    }
    if (entry.isDirectory()) {
      found.push(...failedLeftovers(path));
    }
  }
  return found;
}

async function createBackup(api) {
  const created = await api.post('/api/backups', { note: 'e2e' });
  expect(created.success).toBe(true);
  await expect.poll(async () => (await api.get('/api/backups/status')).stage, { timeout: 60_000 })
    .toMatch(/^(Idle|Completed)$/);
  return created.backup;
}

async function waitUntilOnline(api, deviceId) {
  await expect.poll(async () => (await api.devices()).find(device => device.id === deviceId)?.online ?? false, {
    timeout: 60_000,
    message: 'the paired Web Client is online again',
  }).toBe(true);
}

async function restore(api, host, backupId, components) {
  const prepared = await api.post('/api/backups/restore/prepare', { backupId, components });
  expect(prepared, JSON.stringify(prepared.error)).toMatchObject({ success: true });
  const starts = host.starts;
  const committed = await api.post('/api/backups/restore/commit', { restoreId: prepared.restoreId });
  expect(committed).toMatchObject({ success: true, restartRequested: true });
  await host.waitForRestart(starts);
}

// E2E-BAK-01: a full restore brings deleted data back and asks every client to sign in again, a partial
// one keeps clients signed in, and neither leaves a failed restore behind in the data directory.
test('a full restore brings deleted data back and asks the paired Web Client to sign in again', async ({ page, browser, api, host }) => {
  test.setTimeout(240_000);
  // A profile of its own to keep, so deleting the backed-up one is never refused as the last one.
  await api.profile('E2E Keeper');
  const profile = await api.profile('E2E Backed Up', { columns: 3, rows: 2 });
  const button = await api.actionButton(profile.rootFolder.id, { label: 'backed up' });
  await api.variable('e2e_backed_up', { value: 'keep me' });
  const web = await connectWebClient(browser, host, api);
  await api.openProfileOnDevice(web.device.id, profile.id);

  await openDesktop(page, host);
  await openDesktopBackups(page);
  const backupId = await createDesktopBackup(page, api);
  await api.delete(`/api/profiles/${profile.id}`);
  await api.deleteVariable('e2e_backed_up');
  expect((await api.profiles()).some(item => item.id === profile.id)).toBe(false);

  await restoreDesktopBackup(page, host, backupId);

  await expect.poll(async () => (await api.profiles()).some(item => item.id === profile.id), { timeout: 30_000 })
    .toBe(true);
  expect(await api.variableValue('e2e_backed_up')).toBe('keep me');
  expect(failedLeftovers(host.dataDir)).toEqual([]);

  await expect(web.page.getByText('Sign in to continue')).toBeVisible({ timeout: 60_000 });
  await signInWebClient(web.page);
  await waitUntilOnline(api, web.device.id);
  await api.openProfileOnDevice(web.device.id, profile.id);
  await expect(webDeck(web.page)).toBeVisible();
  await expectLivePush(web.page, api, button.id, undefined, 30_000);
  await web.context.close();
});

test('restoring only integrations keeps the account and the paired Web Client', async ({ browser, api, host }) => {
  test.setTimeout(240_000);
  const profile = await api.profile('E2E Partial Restore', { columns: 3, rows: 2 });
  const button = await api.actionButton(profile.rootFolder.id, { label: 'partial' });
  const backup = await createBackup(api);
  const web = await connectWebClient(browser, host, api);
  await api.openProfileOnDevice(web.device.id, profile.id);

  await restore(api, host, backup.id, ['Integrations']);
  expect(failedLeftovers(host.dataDir)).toEqual([]);

  await waitUntilOnline(api, web.device.id);
  await expect(web.page.getByText('Sign in to continue')).toHaveCount(0);
  await api.openProfileOnDevice(web.device.id, profile.id);
  await expectLivePush(web.page, api, button.id, undefined, 30_000);

  const login = await api.request.post(`${host.publicUrl}/api/auth/login`, {
    data: { username: 'e2e-user', password: 'macro-deck-e2e-password', scope: 'client' },
  });
  expect(login.ok()).toBe(true);
  await web.context.close();
});

// The UI adds the groups a choice depends on, and Integrations needs Accounts, so the UI picks Variables.
test('a partial restore chosen in the desktop UI keeps the account and the paired Web Client', async ({ page, browser, api, host }) => {
  test.setTimeout(240_000);
  const profile = await api.profile('E2E Partial UI Restore', { columns: 3, rows: 2 });
  const button = await api.actionButton(profile.rootFolder.id, { label: 'partial ui' });
  await api.variable('e2e_partial_ui', { value: 'from the backup' });
  await openDesktop(page, host);
  await openDesktopBackups(page);
  const backupId = await createDesktopBackup(page, api);
  await api.setVariable('e2e_partial_ui', 'changed later');
  const web = await connectWebClient(browser, host, api);
  await api.openProfileOnDevice(web.device.id, profile.id);

  const prepared = await restoreDesktopBackup(page, host, backupId, ['Variables']);
  expect(prepared.components).toEqual(['Variables']);
  expect(failedLeftovers(host.dataDir)).toEqual([]);
  expect(await api.variableValue('e2e_partial_ui')).toBe('from the backup');

  await waitUntilOnline(api, web.device.id);
  await expect(web.page.getByText('Sign in to continue')).toHaveCount(0);
  await api.openProfileOnDevice(web.device.id, profile.id);
  await expectLivePush(web.page, api, button.id, undefined, 30_000);
  await web.context.close();
});
