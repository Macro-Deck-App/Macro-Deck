const RESET_REQUESTED_KEY = 'md.installation.resetRequested';

export function markResetRequested(requested: boolean): void {
  try {
    if (requested) {
      localStorage.setItem(RESET_REQUESTED_KEY, '1');
    } else {
      localStorage.removeItem(RESET_REQUESTED_KEY);
    }
  } catch {
    // Storage can be blocked, and then nothing is kept that would need clearing.
  }
}

export function clearStorageAfterReset(): void {
  try {
    if (localStorage.getItem(RESET_REQUESTED_KEY) !== null) {
      localStorage.clear();
    }
  } catch {
    // Nothing was kept.
  }
}
