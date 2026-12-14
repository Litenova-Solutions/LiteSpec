// Pure helpers of the ReportPage item: the report rows as a tree, the period two date parameters hold, and the
// picker value a report starts with. A row names its parent by a field; a period is whole calendar days.

import type { PeriodPickerLabels, PeriodPickerPreset, PeriodPickerValue } from './PeriodPicker.svelte';
import { isCalendarDay, isSamePeriod, periodOf, type Period } from './period-helpers.js';
import type { ReportTreeColumn, ReportTreeLabels, ReportTreeTotalRow } from './ReportTree.svelte';
import { validateTree, type TreeRow } from './report-tree-helpers.js';
import type { FormValues } from './template-helpers.js';
import type { TemplateValue } from './value-format.js';

export type ReportRow = Record<string, TemplateValue>;

// The two date parameters the period picker draws in place of two date fields. The picker's
// value is written to both fields, and a route that sets the fields moves the picker.
export interface ReportPeriod {
	fromField: string;
	toField: string;
	// Today as YYYY-MM-DD. The calendar presets name the period that holds this day.
	anchor: string;
	fiscalYearStartMonth?: number | undefined;
	// The presets the picker offers, in order. Defaults to the picker's five.
	presets?: readonly PeriodPickerPreset[] | undefined;
	// Whether the report offers a comparison period.
	comparison?: boolean | undefined;
	labels: PeriodPickerLabels;
}

// Draws the results as a hierarchy instead of a table. Each row names its parent in parentKey.
export interface ReportTreeConfig {
	// The row field that names the parent id; null for a root.
	parentKey: string;
	// The column that holds the row label. It draws first.
	labelColumn: string;
	// The row field that holds the unique row id.
	idKey: string;
	// The address of the drill link of a leaf row; undefined draws no link for that row.
	drillHref?: ((row: ReportRow) => string | undefined) | undefined;
	// The ISO 4217 code of every money column.
	currency: string;
	// The ids of the parents that start open. Empty by default, so every parent starts closed.
	expanded?: ReadonlySet<string> | undefined;
	// The foot total row: true or undefined draws the computed foot, false draws none, and a list replaces the computed foot.
	totals?: boolean | readonly ReportTreeTotalRow[] | undefined;
	labels: ReportTreeLabels;
}

function keyTextOf(value: TemplateValue | undefined): string | null {
	if (value === undefined || value === null) return null;
	if (typeof value === 'string') return value;
	if (typeof value === 'boolean') return String(value);
	return value.amount;
}

/**
 * Converts the report rows to the flat rows of the tree, and checks that they form a forest.
 * @param rows the report rows, in sibling order.
 * @param tree the tree configuration.
 * @param columns the tree columns; each cell is read from the row field of the same name.
 * @returns the tree rows, and the fault text when the rows are not a forest or a row has no id.
 */
export function treeOf(
	rows: readonly ReportRow[],
	tree: ReportTreeConfig,
	columns: readonly ReportTreeColumn[]
): { rows: TreeRow[]; fault: string | null } {
	try {
		const converted: TreeRow[] = rows.map((row) => {
			const id = keyTextOf(row[tree.idKey]);
			if (id === null) {
				throw new RangeError(`A row has no ${tree.idKey}`);
			}
			return {
				id,
				parentId: keyTextOf(row[tree.parentKey]),
				cells: Object.fromEntries(columns.map((column) => [column.id, keyTextOf(row[column.id])])),
				drillHref: tree.drillHref?.(row)
			};
		});
		validateTree(converted);
		return { rows: converted, fault: null };
	} catch (error) {
		return { rows: [], fault: error instanceof Error ? error.message : String(error) };
	}
}

/**
 * The period that two date parameters hold.
 * @param values the parameters as the user has them.
 * @param fromField the name of the first day.
 * @param toField the name of the last day.
 * @returns the period, or null when either field is not a calendar day or the first day is after the last.
 */
export function periodFromValues(values: FormValues, fromField: string, toField: string): Period | null {
	const from = values[fromField];
	const to = values[toField];
	if (typeof from !== 'string' || typeof to !== 'string') return null;
	if (!isCalendarDay(from) || !isCalendarDay(to) || from > to) return null;
	return { from, to };
}

/**
 * The preset that names a period around the anchor, or custom when no calendar preset does.
 * @param period the period to name.
 * @param anchor the day the calendar presets hold, as YYYY-MM-DD.
 * @param fiscalYearStartMonth the first month of the fiscal year, 1 to 12.
 * @returns month, quarter, year or fiscal-year when the period is that calendar period, otherwise custom.
 */
export function presetOf(period: Period, anchor: string, fiscalYearStartMonth: number): PeriodPickerPreset {
	const options = { fiscalYearStartMonth };
	for (const preset of ['month', 'quarter', 'year', 'fiscal-year'] as const) {
		if (isSamePeriod(periodOf(preset, anchor, options), period)) return preset;
	}
	return 'custom';
}

/**
 * The picker value a report starts with: the period the two date parameters hold, or the month around the anchor when they hold none.
 * @param values the parameters as the route gives them.
 * @param period the period configuration.
 * @returns the picker value, with no comparison.
 */
export function initialPickerOf(values: FormValues, period: ReportPeriod): PeriodPickerValue {
	const fiscalYearStartMonth = period.fiscalYearStartMonth ?? 1;
	const given = periodFromValues(values, period.fromField, period.toField);
	if (given === null) {
		return {
			period: periodOf('month', period.anchor, { fiscalYearStartMonth }),
			preset: 'month',
			comparison: null
		};
	}
	return { period: given, preset: presetOf(given, period.anchor, fiscalYearStartMonth), comparison: null };
}
