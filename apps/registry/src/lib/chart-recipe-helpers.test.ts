import { describe, expect, it } from 'vitest';
import {
	checkSeriesCount,
	funnelStepsOf,
	isoDayTime,
	rateText,
	sparklinePointsOf,
	tickSpanOf,
	timeSeriesOf,
	trendWordOf,
	wholePercentOf,
	type TimePoint
} from '#blocks/chart-recipe-helpers.js';

// Expected values come from the rules in the helper docs and the spread of the
// plan: a time series sorts by date and refuses a date that is not a day or that
// occurs twice; a funnel rate is a whole percent from 0 to 100 that rounds half
// up, and a zero base has no rate; a sparkline scales from its minimum to its
// maximum into its box; a trend compares the first and last values.

const label = (date: string, span: string) => `${span}:${date}`;
const DAY = 86_400_000;

function monthly(count: number): TimePoint[] {
	return Array.from({ length: count }, (_, index) => {
		const month = String(index + 1).padStart(2, '0');
		return { date: `2026-${month}-01`, values: { total: index + 1 } };
	});
}

describe('isoDayTime', () => {
	it('reads a real ISO day at UTC midnight', () => {
		expect(isoDayTime('1970-01-02')).toBe(DAY);
		expect(isoDayTime('2024-02-29')).not.toBeNull();
	});

	it('refuses a day the calendar does not have, a month out of range and a date that is not ISO', () => {
		expect(isoDayTime('2025-02-29')).toBeNull();
		expect(isoDayTime('2026-13-01')).toBeNull();
		expect(isoDayTime('2026-1-01')).toBeNull();
		expect(isoDayTime('01/02/2026')).toBeNull();
	});
});

describe('tickSpanOf', () => {
	it('ticks by days up to 31 days, weeks up to 120, months up to 1096 and years beyond', () => {
		expect(tickSpanOf(31)).toBe('days');
		expect(tickSpanOf(32)).toBe('weeks');
		expect(tickSpanOf(120)).toBe('weeks');
		expect(tickSpanOf(121)).toBe('months');
		expect(tickSpanOf(1096)).toBe('months');
		expect(tickSpanOf(1097)).toBe('years');
	});
});

describe('timeSeriesOf', () => {
	const options = { gapPolicy: 'break' as const, formatTick: label };

	it('sorts the periods by date whatever their input order', () => {
		const series = timeSeriesOf(
			[
				{ date: '2026-03-01', values: { total: 3 } },
				{ date: '2026-01-01', values: { total: 1 } },
				{ date: '2026-02-01', values: { total: 2 } }
			],
			options
		);
		expect(series.rows.map((row) => row.date)).toEqual(['2026-01-01', '2026-02-01', '2026-03-01']);
	});

	it('ticks one period per calendar month for a span of months', () => {
		const series = timeSeriesOf(monthly(12), options);
		expect(series.span).toBe('months');
		expect(series.ticks.map((tick) => tick.label)).toEqual(
			Array.from({ length: 12 }, (_, index) => `months:2026-${String(index + 1).padStart(2, '0')}-01`)
		);
	});

	it('starts a week on Monday, so a Sunday and the Monday after it are two ticks', () => {
		// 2026-01-04 is a Sunday and 2026-01-05 the Monday after it.
		const series = timeSeriesOf(
			[
				{ date: '2026-01-04', values: { total: 1 } },
				{ date: '2026-01-05', values: { total: 2 } }
			],
			options
		);
		expect(series.span).toBe('days');
		expect(series.ticks).toHaveLength(2);
	});

	it('ticks one period per year for a span of years', () => {
		const series = timeSeriesOf(
			[
				{ date: '2020-01-01', values: { total: 1 } },
				{ date: '2026-01-01', values: { total: 2 } }
			],
			options
		);
		expect(series.span).toBe('years');
		expect(series.ticks.map((tick) => tick.label)).toEqual(['years:2020-01-01', 'years:2026-01-01']);
	});

	it('keeps a period with no data as a gap under break', () => {
		const series = timeSeriesOf(
			[
				{ date: '2026-01-01', values: { total: 1 } },
				{ date: '2026-02-01', values: null },
				{ date: '2026-03-01', values: { total: 3 } }
			],
			options
		);
		expect(series.rows).toHaveLength(3);
		expect(series.rows[1]?.gap).toBe(true);
	});

	it('drops a period with no data under connect, so the line runs across it', () => {
		const series = timeSeriesOf(
			[
				{ date: '2026-01-01', values: { total: 1 } },
				{ date: '2026-02-01', values: null },
				{ date: '2026-03-01', values: { total: 3 } }
			],
			{ gapPolicy: 'connect', formatTick: label }
		);
		expect(series.rows.map((row) => row.date)).toEqual(['2026-01-01', '2026-03-01']);
		expect(series.rows.every((row) => !row.gap)).toBe(true);
	});

	it('gives an empty series no rows and no ticks', () => {
		expect(timeSeriesOf([], options)).toEqual({ span: 'days', rows: [], ticks: [] });
	});

	it('refuses a date that is not an ISO day, and names the point', () => {
		expect(() => timeSeriesOf([{ date: '2026-02-30', values: { total: 1 } }], options)).toThrow(RangeError);
		expect(() => timeSeriesOf([{ date: '2026-02-30', values: { total: 1 } }], options)).toThrow(/Point 1/);
	});

	it('refuses two periods on the same date', () => {
		expect(() =>
			timeSeriesOf(
				[
					{ date: '2026-01-01', values: { total: 1 } },
					{ date: '2026-01-01', values: { total: 2 } }
				],
				options
			)
		).toThrow('The date "2026-01-01" occurs more than once');
	});

	it('refuses a value that is not a finite number', () => {
		expect(() => timeSeriesOf([{ date: '2026-01-01', values: { total: Number.NaN } }], options)).toThrow(RangeError);
	});
});

describe('funnelStepsOf', () => {
	it('gives each stage its share of the stage before and of the first', () => {
		const steps = funnelStepsOf([
			{ label: 'Submitted', count: 40 },
			{ label: 'With receipt', count: 30 },
			{ label: 'Approved', count: 20 },
			{ label: 'Reimbursed', count: 0 }
		]);
		expect(steps.map((step) => step.fromFirst)).toEqual([100, 75, 50, 0]);
		expect(steps.map((step) => step.fromPrevious)).toEqual([null, 75, 67, 0]);
		expect(steps.map((step) => step.widthPercent)).toEqual([100, 75, 50, 0]);
	});

	it('gives every rate null when the first stage is zero', () => {
		const steps = funnelStepsOf([
			{ label: 'Submitted', count: 0 },
			{ label: 'Approved', count: 0 }
		]);
		expect(steps.map((step) => step.fromFirst)).toEqual([null, null]);
		expect(steps.map((step) => step.fromPrevious)).toEqual([null, null]);
		expect(steps.map((step) => step.widthPercent)).toEqual([0, 0]);
	});

	it('draws a stage that keeps every record as one hundred percent', () => {
		const steps = funnelStepsOf([
			{ label: 'Submitted', count: 5 },
			{ label: 'Approved', count: 5 }
		]);
		expect(steps[1]?.fromPrevious).toBe(100);
		expect(steps[1]?.fromFirst).toBe(100);
	});

	it('holds a rate above the first stage to one hundred percent', () => {
		const steps = funnelStepsOf([
			{ label: 'Submitted', count: 10 },
			{ label: 'Approved', count: 12 }
		]);
		expect(steps[1]?.fromFirst).toBe(100);
	});

	it('refuses a negative count and a count that is not a whole number', () => {
		expect(() => funnelStepsOf([{ label: 'Submitted', count: -1 }])).toThrow(RangeError);
		expect(() => funnelStepsOf([{ label: 'Submitted', count: 1.5 }])).toThrow(RangeError);
	});
});

describe('wholePercentOf', () => {
	it('rounds half up with integer math', () => {
		expect(wholePercentOf(1, 8)).toBe(13);
		expect(wholePercentOf(1, 3)).toBe(33);
		expect(wholePercentOf(2, 3)).toBe(67);
	});

	it('gives no rate for a zero base', () => {
		expect(wholePercentOf(0, 0)).toBeNull();
	});
});

describe('sparklinePointsOf', () => {
	it('gives no points for no values', () => {
		expect(sparklinePointsOf([], 80, 24)).toEqual([]);
	});

	it('draws one value as a dot in the middle of the box', () => {
		expect(sparklinePointsOf([7], 80, 24)).toEqual([{ x: 40, y: 12 }]);
	});

	it('draws a constant series on the middle line', () => {
		expect(sparklinePointsOf([3, 3, 3], 80, 24)).toEqual([
			{ x: 0, y: 12 },
			{ x: 40, y: 12 },
			{ x: 80, y: 12 }
		]);
	});

	it('scales the minimum to the bottom edge and the maximum to the top edge', () => {
		expect(sparklinePointsOf([0, 5, 10], 80, 24)).toEqual([
			{ x: 0, y: 24 },
			{ x: 40, y: 12 },
			{ x: 80, y: 0 }
		]);
	});

	it('refuses a box that is not above zero and a value that is not finite', () => {
		expect(() => sparklinePointsOf([1, 2], 0, 24)).toThrow(RangeError);
		expect(() => sparklinePointsOf([1, 2], 80, -1)).toThrow(RangeError);
		expect(() => sparklinePointsOf([1, Number.NaN], 80, 24)).toThrow(RangeError);
	});
});

describe('trendWordOf', () => {
	it('is up when the last value is above the first, down when below', () => {
		expect(trendWordOf([1, 9])).toBe('up');
		expect(trendWordOf([9, 1])).toBe('down');
	});

	it('is flat when the last value equals the first, whatever lies between', () => {
		expect(trendWordOf([3, 8, 3])).toBe('flat');
		expect(trendWordOf([1, 2, 1])).toBe('flat');
	});

	it('is flat with fewer than two values', () => {
		expect(trendWordOf([])).toBe('flat');
		expect(trendWordOf([4])).toBe('flat');
	});
});

describe('rateText and checkSeriesCount', () => {
	it('prints a rate as a percent and a missing rate as its label', () => {
		expect(rateText(75, 'none')).toBe('75%');
		expect(rateText(null, 'none')).toBe('none');
	});

	it('accepts one to three series and refuses any other count', () => {
		expect(() => checkSeriesCount(1)).not.toThrow();
		expect(() => checkSeriesCount(3)).not.toThrow();
		expect(() => checkSeriesCount(0)).toThrow(RangeError);
		expect(() => checkSeriesCount(4)).toThrow(RangeError);
		expect(() => checkSeriesCount(1.5)).toThrow(RangeError);
	});
});
