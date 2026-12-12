export function offersPasteMenu(event: MouseEvent): boolean {
  const target = event.target as HTMLElement | null;
  return !target?.closest('.action-card, input, textarea, select, [contenteditable="true"]');
}

// Menus and popovers render in place, inside a card wrapper but outside the card, so their clicks
// bubble up to the list and the panel.
export function isBackgroundClick(event: MouseEvent): boolean {
  const target = event.target as HTMLElement | null;
  return offersPasteMenu(event) && !target?.closest('shared-overlay-panel');
}
