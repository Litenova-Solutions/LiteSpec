import type { AttentionChipItem } from './AttentionChips.svelte';
import { draftChanged, type FormField, type FormValues } from './template-helpers.js';

/**
 * Pure logic for the page layout UI Registry items: the wizard's step flow,
 * the settings sections, and the home page's attention rules. Components draw
 * what these functions return and decide nothing themselves.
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

/** The part of a settings section the helpers read: its use case id, its fields, whether Save covers every field, and whether Save is hidden. */
export interface SettingsSectionShape {
  command: string;
  fields: readonly FormField[];
  saveAll?: boolean;
  hideSave?: boolean;
}

/**
 * The DOM id of a settings section, made from its use case id. The rail links
 * to it, so the id holds no slash or dot.
 * @param sectionId the use case id of the section's command.
 * @returns the id, with every run of other characters changed to a hyphen.
 */
export function settingsSectionAnchorOf(sectionId: string): string {
  return `settings-${sectionId.replace(/[^A-Za-z0-9_-]+/g, '-')}`;
}

/**
 * Drops the named fields from a draft. A switch that applies at once is kept
 * out of the Save, so changing it never marks its section changed.
 */
function withoutFields(draft: FormValues, names: readonly string[]): FormValues {
  return Object.fromEntries(Object.entries(draft).filter(([name]) => !names.includes(name)));
}

/**
 * The boolean fields of a section that apply at once. A section that saves all
 * its fields at once has none: its booleans are checkboxes saved with the rest.
 */
function switchedFieldsOf(section: SettingsSectionShape): string[] {
  if (section.saveAll === true) return [];
  return section.fields.filter((field) => field.kind === 'boolean').map((field) => field.name);
}

/**
 * The sections whose draft differs from its saved value. A boolean of a section
 * that does not save all at once is applied by its switch, so it does not count.
 * @param sections the sections in the order the page draws them.
 * @param saved each section's draft as last saved, by section id.
 * @param values each section's draft now, by section id.
 * @returns the ids of the changed sections, in section order.
 */
export function settingsChangedIds(
  sections: readonly SettingsSectionShape[],
  saved: Readonly<Record<string, FormValues>>,
  values: Readonly<Record<string, FormValues>>
): string[] {
  return sections
    .filter((section) => {
      const switched = switchedFieldsOf(section);
      return draftChanged(
        withoutFields(saved[section.command] ?? {}, switched),
        withoutFields(values[section.command] ?? {}, switched)
      );
    })
    .map((section) => section.command);
}

/**
 * Whether a section draws a Save button. A section whose fields all apply at
 * once through switches, or whose Save button is hidden, has nothing to save.
 */
export function settingsHasSave(section: SettingsSectionShape): boolean {
  if (section.hideSave === true) return false;
  return section.saveAll === true || section.fields.some((field) => field.kind !== 'boolean');
}

/** The attention row shows when it has a chip or an action, and it comes first on the page. */
export function homeHasAttention(chipCount: number, hasAction: boolean): boolean {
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
