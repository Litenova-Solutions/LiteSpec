import type { StatusTone } from './status-tone.js';

/**
 * Pure logic for the chart and metric UI Registry items. Components draw
 * what these functions return and decide nothing themselves.
 */

/**
 * A share of the whole, clamped to 0 through 100. A value that is not a
 * finite number is 0.
 */
export function safeSharePercent(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.min(100, Math.max(0, value));
}

/**
 * The width of a breakdown bar, as a percent of its track. The track is the
 * whole, so the width is the printed share: a partial list reads the same as
 * its shares. The width is rounded to one decimal place, the same rounding as
 * the printed share.
 */
export function breakdownBarWidth(value: number): number {
  return Number(safeSharePercent(value).toFixed(1));
}

/** The printed share: the bar width with one decimal place and a percent sign. */
export function shareText(value: number): string {
  return `${breakdownBarWidth(value).toFixed(1)}%`;
}

/** The accessible name of a bar: the printed share and what it is a share of. */
export function shareBarLabel(value: number, ofTotalLabel: string): string {
  return `${shareText(value)} ${ofTotalLabel}`;
}

/**
 * Whether an error message is set. Null, undefined and the empty string
 * mean no error.
 */
export function hasErrorText(error: string | null | undefined): error is string {
  return error !== null && error !== undefined && error !== '';
}

/** The fields of a metric comparison that the helpers read. */
export interface ComparisonLike {
  figure: string;
  tone?: StatusTone | undefined;
}

/** The tone of a comparison. A comparison without a tone is neutral. */
export function comparisonTone(comparison: ComparisonLike): StatusTone {
  return comparison.tone ?? 'neutral';
}

/**
 * The figure a comparison shows, trimmed. A comparison always shows its
 * figure, so a figure that is empty after trimming throws a RangeError
 * rather than rendering a comparison with nothing to compare.
 */
export function comparisonFigure(comparison: ComparisonLike): string {
  const figure = comparison.figure.trim();
  if (figure === '') {
    throw new RangeError('A comparison must carry its figure');
  }
  return figure;
}

/**
 * The value of a single-choice group after a selection. A value that names
 * one of the options is selected. Any other value, including the empty
 * string a deselected toggle reports, keeps the current value.
 */
export function selectGroupValue<T extends string>(
  options: readonly T[],
  value: string,
  current: T,
): T {
  const match = options.find((option) => option === value);
  return match ?? current;
}

/**
 * The accessible text alternative of a chart: its title and the labels of its
 * series. With no series it is the title alone. Labels are never shortened.
 */
export function chartTextAlternative(title: string, seriesLabels: readonly string[]): string {
  if (seriesLabels.length === 0) return title;
  return `${title}: ${seriesLabels.join(', ')}`;
}

/** The fields of a queue row that decide the reserved columns. */
export interface QueueRowLike {
  amountText?: string | undefined;
  actions?: readonly unknown[] | undefined;
}

/**
 * Whether a section reserves a column for amounts and a column for row
 * actions. A column is reserved when at least one row fills it, so every row
 * in the section lines up. A section with no rows reserves neither.
 */
export function queueReservedSlots(items: readonly QueueRowLike[]): {
  amount: boolean;
  action: boolean;
} {
  return {
    amount: items.some((item) => item.amountText !== undefined && item.amountText !== ''),
    action: items.some((item) => item.actions !== undefined && item.actions.length > 0),
  };
}

/**
 * The section that is shown. The active section is shown when it names one of
 * the sections; otherwise the first section is shown. With no sections the
 * result is the empty string.
 */
export function effectiveSectionId(sectionIds: readonly string[], activeId: string): string {
  if (sectionIds.includes(activeId)) return activeId;
  return sectionIds[0] ?? '';
}

/** The variant of a row action. A row action is ghost unless it says otherwise. */
export function rowActionVariant(variant: 'ghost' | 'outline' | undefined): 'ghost' | 'outline' {
  return variant ?? 'ghost';
}

/**
 * Whether a row action shows its arrow. An action shows the arrow when it says
 * so, and otherwise when it is an outline action.
 */
export function rowActionShowsArrow(
  variant: 'ghost' | 'outline',
  showArrow: boolean | undefined,
): boolean {
  return showArrow ?? variant === 'outline';
}

/**
 * Split a row's actions into the row action, shown inline, and the rest, which
 * open from a menu. The menu is needed only when there is more than one action.
 */
export function splitRowActions<T>(actions: readonly T[]): {
  rowAction: T | undefined;
  menuActions: readonly T[];
} {
  return { rowAction: actions[0], menuActions: actions.slice(1) };
}
