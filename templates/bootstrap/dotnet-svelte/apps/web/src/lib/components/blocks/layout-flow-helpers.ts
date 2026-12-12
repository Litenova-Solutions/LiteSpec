import type { AttentionChipItem } from './AttentionChips.svelte';

/**
 * Pure logic for the page layout UI Registry items: the wizard's step flow,
 * the settings section and unsaved-changes guard, and the dashboard's
 * attention rules. Components draw what these functions return and decide
 * nothing themselves.
 */

/** True on the last step, and on every step once the wizard is finished. */
export function wizardIsLastStep(currentStep: number, stepCount: number, finished: boolean): boolean {
  return finished || currentStep === stepCount - 1;
}

/**
 * The Back command shows when the route handles it and the wizard is past
 * its first step, or when the route asks for it on the first step too.
 */
export function wizardShowsBack(
  currentStep: number,
  hasBack: boolean,
  showBackOnFirstStep: boolean
): boolean {
  return hasBack && (currentStep > 0 || showBackOnFirstStep);
}

/** The submit label, replaced by the pending label while a submit runs. */
export function wizardSubmitLabel(
  submitting: boolean,
  submitLabel: string,
  submitPendingLabel: string | undefined
): string {
  return submitting && submitPendingLabel !== undefined ? submitPendingLabel : submitLabel;
}

/**
 * The completed count the readiness checklist reads, held between zero and
 * the step count. A count that is not a finite number is 0.
 */
export function wizardCompletedCount(completedCount: number, stepCount: number): number {
  if (!Number.isFinite(completedCount)) return 0;
  return Math.min(stepCount, Math.max(0, Math.trunc(completedCount)));
}

/**
 * The section that is shown. A section id that is not in the list falls back
 * to the first section, and an empty list has no section.
 */
export function settingsActiveId(sectionIds: readonly string[], activeId: string): string {
  if (sectionIds.includes(activeId)) return activeId;
  return sectionIds[0] ?? '';
}

/**
 * A link to another page leaves the form, so it asks first while changes are
 * unsaved. A section button stays on the page and never asks.
 */
export function navigationNeedsGuard(dirty: boolean, href: string | undefined): boolean {
  return dirty && href !== undefined && href !== '';
}

/** The browser warns when the tab closes with unsaved changes, unless the page is already leaving. */
export function unloadNeedsWarning(dirty: boolean, leaving: boolean): boolean {
  return dirty && !leaving;
}

/** The attention row shows when it has a chip or an action, and it comes first on the page. */
export function dashboardHasAttention(chipCount: number, hasAction: boolean): boolean {
  return chipCount > 0 || hasAction;
}

/**
 * The ids of the chips that show a count but link nowhere. A chip with a
 * count links to the list it counts. A chip without a count is a status label
 * and needs no link.
 */
export function attentionChipsWithoutLink(items: readonly AttentionChipItem[]): string[] {
  return items
    .filter(
      (item) =>
        item.countText !== undefined &&
        (item.href === undefined || item.href === '') &&
        item.onSelect === undefined
    )
    .map((item) => item.id);
}
