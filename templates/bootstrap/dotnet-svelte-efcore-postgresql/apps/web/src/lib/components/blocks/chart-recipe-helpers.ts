/**
 * Pure logic for the chart recipes: TimeSeriesChart, FunnelChart and Sparkline.
 * Components draw what these functions return and decide nothing themselves.
 */

const DAY_MS = 86_400_000;
const ISO_DAY = /^(\d{4})-(\d{2})-(\d{2})$/;

/** The unit a time axis is ticked by, chosen from the span of the data. */
export type TickSpan = 'days' | 'weeks' | 'months' | 'years';

/** How a period with no data draws: the line breaks there, or it connects the periods either side. */
export type GapPolicy = 'break' | 'connect';

/**
 * One period of a time series. `values` holds one number per series key. Null
 * means no data for the whole period, the gap a month with no figures leaves.
 */
export interface TimePoint {
  /** An ISO day, YYYY-MM-DD. */
  date: string;
  values: Record<string, number> | null;
}

/** One period ready to draw. `time` is the instant of the day at UTC midnight. */
export interface TimeSeriesRow {
  date: string;
  time: number;
  values: Record<string, number> | null;
  /** True for a period with no data. Only break keeps such rows. */
  gap: boolean;
}

/** A tick of the time axis: the first period of each unit, and its label. */
export interface TimeSeriesTick {
  time: number;
  label: string;
}

/** A time series in draw order, with the span it is ticked by. */
export interface TimeSeries {
  span: TickSpan;
  rows: TimeSeriesRow[];
  ticks: TimeSeriesTick[];
}

/** The longest data span, in days, that is ticked by days, weeks or months. */
const DAYS_SPAN_MAX = 31;
const WEEKS_SPAN_MAX = 120;
const MONTHS_SPAN_MAX = 1096;

/**
 * The instant of an ISO day at UTC midnight. A date that is not a real day of the calendar is null.
 * @param date an ISO day, YYYY-MM-DD.
 * @returns the instant in milliseconds, or null.
 */
export function isoDayTime(date: string): number | null {
  const match = ISO_DAY.exec(date);
  if (match === null) return null;
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const time = Date.UTC(year, month - 1, day);
  const check = new Date(time);
  if (check.getUTCFullYear() !== year || check.getUTCMonth() !== month - 1 || check.getUTCDate() !== day) {
    return null;
  }
  return time;
}

/** The unit a span of days is ticked by: days up to a month, weeks up to four months, months up to three years, otherwise years. */
export function tickSpanOf(spanDays: number): TickSpan {
  if (spanDays <= DAYS_SPAN_MAX) return 'days';
  if (spanDays <= WEEKS_SPAN_MAX) return 'weeks';
  if (spanDays <= MONTHS_SPAN_MAX) return 'months';
  return 'years';
}

/** The key of the unit a period belongs to. Weeks start on Monday, as ISO weeks do. */
function unitKeyOf(time: number, span: TickSpan): string {
  if (span === 'days') return String(time);
  if (span === 'weeks') {
    const weekday = (new Date(time).getUTCDay() + 6) % 7;
    return String(time - weekday * DAY_MS);
  }
  const date = new Date(time);
  if (span === 'months') return `${date.getUTCFullYear()}-${date.getUTCMonth()}`;
  return String(date.getUTCFullYear());
}

/**
 * Sort a time series by date, refuse what cannot be drawn, choose the tick unit by the span of the data and
 * label the first period of each unit. Under break a period with no data stays in the rows as a gap; under
 * connect it is dropped, so the line runs from the period before to the period after.
 * @param points the periods in any order. Each date is an ISO day and occurs once.
 * @param options the gap policy, and the label function of a tick, which the consumer supplies.
 * @returns the rows to draw, the ticks and the span.
 * @throws RangeError when a date is not an ISO day, a date occurs twice, or a value is not a finite number.
 */
export function timeSeriesOf(
  points: readonly TimePoint[],
  options: { gapPolicy: GapPolicy; formatTick: (date: string, span: TickSpan) => string },
): TimeSeries {
  const parsed = points.map((point, index) => {
    const time = isoDayTime(point.date);
    if (time === null) {
      throw new RangeError(`Point ${index + 1} has the date "${point.date}", which is not an ISO day (YYYY-MM-DD)`);
    }
    if (point.values !== null) {
      for (const [key, value] of Object.entries(point.values)) {
        if (!Number.isFinite(value)) {
          throw new RangeError(`Point ${index + 1} has the value "${String(value)}" for "${key}", which is not a finite number`);
        }
      }
    }
    return { date: point.date, time, values: point.values };
  });
  parsed.sort((left, right) => left.time - right.time);
  for (let index = 1; index < parsed.length; index += 1) {
    const previous = parsed[index - 1];
    const current = parsed[index];
    if (previous !== undefined && current !== undefined && previous.time === current.time) {
      throw new RangeError(`The date "${current.date}" occurs more than once`);
    }
  }
  if (parsed.length === 0) return { span: 'days', rows: [], ticks: [] };

  const first = parsed[0];
  const last = parsed[parsed.length - 1];
  const span = tickSpanOf(first === undefined || last === undefined ? 0 : (last.time - first.time) / DAY_MS);

  const rows: TimeSeriesRow[] = [];
  const ticks: TimeSeriesTick[] = [];
  let previousUnit: string | null = null;
  for (const point of parsed) {
    const gap = point.values === null;
    if (gap && options.gapPolicy === 'connect') continue;
    rows.push({ date: point.date, time: point.time, values: point.values, gap });
    const unit = unitKeyOf(point.time, span);
    if (unit !== previousUnit) {
      ticks.push({ time: point.time, label: options.formatTick(point.date, span) });
      previousUnit = unit;
    }
  }
  return { span, rows, ticks };
}

/**
 * The number of series a time series or a sparkline set draws. The chart palette has three series colors.
 * @param count the number of series.
 * @throws RangeError when the count is not one, two or three.
 */
export function checkSeriesCount(count: number): void {
  if (!Number.isInteger(count) || count < 1 || count > 3) {
    throw new RangeError(`A chart draws one to three series, not ${count}`);
  }
}

/** One stage of a funnel: how many records reached it. */
export interface FunnelStepInput {
  label: string;
  count: number;
}

/** A stage with its conversion. A rate is a whole percent from 0 to 100, or null when its base is zero. */
export interface FunnelStep {
  label: string;
  count: number;
  /** Share of the stage before it. The first stage has none. */
  fromPrevious: number | null;
  /** Share of the first stage. */
  fromFirst: number | null;
  /** Bar width as a percent of the first stage, 0 when the first stage is zero. */
  widthPercent: number;
}

/**
 * A whole-percent share of a base, rounded half up with integer math and held to 0 through 100.
 * @param part the count of the stage, zero or more.
 * @param base the count it is a share of.
 * @returns the rounded percent, or null when the base is zero.
 */
export function wholePercentOf(part: number, base: number): number | null {
  if (base === 0) return null;
  const rounded = Math.floor((part * 200 + base) / (base * 2));
  return Math.min(100, Math.max(0, rounded));
}

/**
 * The stages of a funnel with the conversion from the stage before and from the first stage.
 * @param steps the stages in order, each with a whole count of zero or more.
 * @returns the stages with their rates.
 * @throws RangeError when a count is negative or not a whole number.
 */
export function funnelStepsOf(steps: readonly FunnelStepInput[]): FunnelStep[] {
  steps.forEach((step) => {
    if (!Number.isInteger(step.count) || step.count < 0) {
      throw new RangeError(`The stage "${step.label}" has the count ${step.count}, which is not a whole number of zero or more`);
    }
  });
  const first = steps[0]?.count ?? 0;
  return steps.map((step, index) => {
    const previous = index === 0 ? undefined : steps[index - 1];
    const fromFirst = wholePercentOf(step.count, first);
    return {
      label: step.label,
      count: step.count,
      fromPrevious: previous === undefined ? null : wholePercentOf(step.count, previous.count),
      fromFirst,
      widthPercent: fromFirst ?? 0,
    };
  });
}

/** A point of a sparkline, in the units of the box it is drawn in. */
export interface SparklinePoint {
  x: number;
  y: number;
}

/**
 * The points of a sparkline. Values are scaled from their minimum to their maximum into the box, the first value at the
 * left edge and the last at the right. A constant series draws on the middle line, one value draws a dot in the middle,
 * and no values draw nothing.
 * @param values the values in order, each finite.
 * @param width the width of the box, above zero.
 * @param height the height of the box, above zero.
 * @returns the points in order, empty for no values.
 * @throws RangeError when the box is not above zero or a value is not finite.
 */
export function sparklinePointsOf(values: readonly number[], width: number, height: number): SparklinePoint[] {
  if (!(width > 0) || !(height > 0)) {
    throw new RangeError('A sparkline box has a width and a height above zero');
  }
  values.forEach((value, index) => {
    if (!Number.isFinite(value)) throw new RangeError(`Value ${index + 1} is not a finite number`);
  });
  if (values.length === 0) return [];
  if (values.length === 1) return [{ x: width / 2, y: height / 2 }];
  const low = Math.min(...values);
  const high = Math.max(...values);
  const step = width / (values.length - 1);
  return values.map((value, index) => ({
    x: index * step,
    y: high === low ? height / 2 : height - ((value - low) / (high - low)) * height,
  }));
}

/** The direction of a series. */
export type TrendWord = 'up' | 'down' | 'flat';

/**
 * The direction of a series from its first and last values. A series with fewer than two values, or whose last value
 * equals its first, is flat.
 * @param values the values in order.
 * @returns up when the last value is above the first, down when below, otherwise flat.
 */
export function trendWordOf(values: readonly number[]): TrendWord {
  const first = values[0];
  const last = values[values.length - 1];
  if (values.length < 2 || first === undefined || last === undefined) return 'flat';
  if (last > first) return 'up';
  if (last < first) return 'down';
  return 'flat';
}

/**
 * The printed text of a rate, such as 75%, or the label for no rate when the base is zero.
 * @param rate the whole percent, or null.
 * @param noRateLabel the consumer's text for a missing rate.
 */
export function rateText(rate: number | null, noRateLabel: string): string {
  return rate === null ? noRateLabel : `${rate}%`;
}
