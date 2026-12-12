import { describe, expect, it } from 'vitest';
import {
  breakdownBarWidth,
  chartTextAlternative,
  comparisonFigure,
  comparisonTone,
  effectiveSectionId,
  hasErrorText,
  queueReservedSlots,
  rowActionShowsArrow,
  rowActionVariant,
  selectGroupValue,
  shareBarLabel,
  shareText,
  splitRowActions,
} from '#blocks/chart-helpers.js';

// Expected values come from the plan and docs/core/ui-patterns.md: a breakdown
// bar is drawn against the whole, and its width equals the printed share, so a
// partial list reads the same as its shares. A comparison always shows its
// figure. A deselected toggle keeps the current choice.

const LONG_LABEL = 'Quarterly travel and accommodation for client visits across every regional office '.repeat(3).trim();

describe('breakdownBarWidth and shareText', () => {
  it('draws a share as its own width against the whole', () => {
    expect(breakdownBarWidth(38)).toBe(38);
    expect(shareText(38)).toBe('38.0%');
  });

  it('keeps a partial list on the whole, not rescaled to the shares present', () => {
    // Four shares that sum to 80: the 8 bar is 8 wide, not 10.
    expect([38, 30, 8, 4].map(breakdownBarWidth)).toEqual([38, 30, 8, 4]);
  });

  it('rounds the bar and the printed share to the same single decimal', () => {
    expect(breakdownBarWidth(38.04)).toBe(38);
    expect(shareText(38.04)).toBe('38.0%');
    expect(shareText(12.345)).toBe(`${breakdownBarWidth(12.345).toFixed(1)}%`);
  });

  it('shows a single row at its own share', () => {
    expect(breakdownBarWidth(100)).toBe(100);
    expect(shareText(100)).toBe('100.0%');
  });

  it('gives a zero share, as a zero total produces, a zero bar', () => {
    expect(breakdownBarWidth(0)).toBe(0);
    expect(shareText(0)).toBe('0.0%');
  });

  it('clamps a negative share to zero', () => {
    expect(breakdownBarWidth(-5)).toBe(0);
    expect(shareText(-5)).toBe('0.0%');
  });

  it('clamps a share above one hundred to a full bar', () => {
    expect(breakdownBarWidth(140)).toBe(100);
  });

  it('shows a share that rounds to 100 as 100.0% with a full bar', () => {
    expect(breakdownBarWidth(99.96)).toBe(100);
    expect(shareText(99.96)).toBe('100.0%');
  });

  it('draws a share that is not a finite number as zero', () => {
    expect(breakdownBarWidth(Number.NaN)).toBe(0);
    expect(breakdownBarWidth(Number.POSITIVE_INFINITY)).toBe(0);
  });

  it('keeps the bar and the printed share in agreement', () => {
    for (const value of [0, 0.04, 7.25, 33.333, 66.67, 99.96, 100]) {
      expect(Number(shareText(value).slice(0, -1))).toBe(breakdownBarWidth(value));
    }
  });
});

describe('shareBarLabel', () => {
  it('names the printed share and what it is a share of', () => {
    expect(shareBarLabel(38, 'of total')).toBe('38.0% of total');
  });

  it('names a zero share', () => {
    expect(shareBarLabel(0, 'of total')).toBe('0.0% of total');
  });
});

describe('hasErrorText', () => {
  it('reports a message as an error', () => {
    expect(hasErrorText('Vendor spending did not load.')).toBe(true);
  });

  it('reports null and undefined as no error', () => {
    expect(hasErrorText(null)).toBe(false);
    expect(hasErrorText(undefined)).toBe(false);
  });

  it('reports the empty string as no error, and a single character as one', () => {
    expect(hasErrorText('')).toBe(false);
    expect(hasErrorText('x')).toBe(true);
  });
});

describe('comparisonTone', () => {
  it('uses the tone the comparison states', () => {
    expect(comparisonTone({ figure: '-2.4%', tone: 'destructive' })).toBe('destructive');
  });

  it('is neutral when the comparison states no tone', () => {
    expect(comparisonTone({ figure: '+6.4%' })).toBe('neutral');
  });

  it('is neutral when the tone is explicitly undefined, the same as omitting it', () => {
    expect(comparisonTone({ figure: '0', tone: undefined })).toBe('neutral');
  });
});

describe('comparisonFigure', () => {
  it('shows the figure the comparison states', () => {
    expect(comparisonFigure({ figure: '+6.4%' })).toBe('+6.4%');
  });

  it('trims surrounding spaces from the figure', () => {
    expect(comparisonFigure({ figure: '  -2.4%  ' })).toBe('-2.4%');
  });

  it('refuses a comparison with no figure, the case of no prior value', () => {
    expect(() => comparisonFigure({ figure: '' })).toThrow(RangeError);
  });

  it('refuses a figure that is only spaces', () => {
    expect(() => comparisonFigure({ figure: '   ' })).toThrow(RangeError);
  });
});

describe('selectGroupValue', () => {
  const chartTypes = ['bar', 'line'] as const;

  it('selects an option the group names', () => {
    expect(selectGroupValue(chartTypes, 'line', 'bar')).toBe('line');
  });

  it('keeps the current value when a toggle is deselected', () => {
    expect(selectGroupValue(chartTypes, '', 'line')).toBe('line');
  });

  it('keeps the current value for a value the group does not name', () => {
    expect(selectGroupValue(chartTypes, 'pie', 'bar')).toBe('bar');
  });

  it('keeps the current value when the same option is selected again', () => {
    expect(selectGroupValue(chartTypes, 'bar', 'bar')).toBe('bar');
  });
});

describe('chartTextAlternative', () => {
  it('names the title and every series label', () => {
    expect(chartTextAlternative('Monthly totals', ['Revenue', 'Costs'])).toBe(
      'Monthly totals: Revenue, Costs',
    );
  });

  it('names the title alone when there are no series', () => {
    expect(chartTextAlternative('Monthly totals', [])).toBe('Monthly totals');
  });

  it('names a single series with no separator', () => {
    expect(chartTextAlternative('Monthly totals', ['Revenue'])).toBe('Monthly totals: Revenue');
  });

  it('never shortens a long label', () => {
    expect(chartTextAlternative('Totals', [LONG_LABEL])).toBe(`Totals: ${LONG_LABEL}`);
  });
});

describe('queueReservedSlots', () => {
  it('reserves no column for a section with no rows', () => {
    expect(queueReservedSlots([])).toEqual({ amount: false, action: false });
  });

  it('reserves the amount column when one row has an amount', () => {
    expect(
      queueReservedSlots([{ amountText: '1,240.50' }, { amountText: undefined }]),
    ).toEqual({ amount: true, action: false });
  });

  it('does not reserve the amount column for an empty amount', () => {
    expect(queueReservedSlots([{ amountText: '' }])).toEqual({ amount: false, action: false });
  });

  it('reserves the action column for a single row with one action', () => {
    expect(queueReservedSlots([{ actions: [{ label: 'Approve' }] }])).toEqual({
      amount: false,
      action: true,
    });
  });

  it('does not reserve the action column for an empty action list', () => {
    expect(queueReservedSlots([{ actions: [] }])).toEqual({ amount: false, action: false });
  });
});

describe('effectiveSectionId', () => {
  const ids = ['review', 'done'];

  it('shows the active section when it names one of the sections', () => {
    expect(effectiveSectionId(ids, 'done')).toBe('done');
  });

  it('shows the first section when the active section is unknown', () => {
    expect(effectiveSectionId(ids, 'missing')).toBe('review');
  });

  it('shows the first section when no section is active', () => {
    expect(effectiveSectionId(ids, '')).toBe('review');
  });

  it('shows nothing when there are no sections', () => {
    expect(effectiveSectionId([], 'review')).toBe('');
  });
});

describe('rowActionVariant and rowActionShowsArrow', () => {
  it('is a ghost action unless it says otherwise', () => {
    expect(rowActionVariant(undefined)).toBe('ghost');
    expect(rowActionVariant('outline')).toBe('outline');
  });

  it('shows the arrow on an outline action', () => {
    expect(rowActionShowsArrow('outline', undefined)).toBe(true);
  });

  it('hides the arrow on a ghost action', () => {
    expect(rowActionShowsArrow('ghost', undefined)).toBe(false);
  });

  it('lets an explicit setting override the variant default', () => {
    expect(rowActionShowsArrow('outline', false)).toBe(false);
  });
});

describe('splitRowActions', () => {
  it('has no row action and no menu when a row has no actions', () => {
    expect(splitRowActions([])).toEqual({ rowAction: undefined, menuActions: [] });
  });

  it('shows one action inline with no menu', () => {
    expect(splitRowActions(['Approve'])).toEqual({ rowAction: 'Approve', menuActions: [] });
  });

  it('shows the first action inline and the rest in the menu', () => {
    expect(splitRowActions(['Approve', 'Return', 'Withdraw'])).toEqual({
      rowAction: 'Approve',
      menuActions: ['Return', 'Withdraw'],
    });
  });

  it('keeps a long action label whole', () => {
    expect(splitRowActions([LONG_LABEL]).rowAction).toBe(LONG_LABEL);
  });
});
