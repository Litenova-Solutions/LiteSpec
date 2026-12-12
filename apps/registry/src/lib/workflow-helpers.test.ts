import { describe, expect, it } from 'vitest';
import {
  pillToChip,
  readinessPercent,
  resolveWizardStatus,
  stepProgressPercent,
  tabCountText,
  type ActionBannerPill,
  type UnderlineTabItem,
  type WizardStep,
  type WizardStepStatus
} from '#blocks/workflow-helpers.js';

function steps(count: number, status: WizardStepStatus): WizardStepStatus[] {
  return Array.from({ length: count }, () => status);
}

describe('tabCountText', () => {
  it('returns the countText when both countText and count are set', () => {
    const item: UnderlineTabItem = { id: 'a', label: 'A', countText: '24', count: 9 };
    expect(tabCountText(item)).toBe('24');
  });

  it('returns zero as text for a count of zero', () => {
    const item: UnderlineTabItem = { id: 'a', label: 'A', count: 0 };
    expect(tabCountText(item)).toBe('0');
  });

  it('returns undefined when neither count nor countText is set', () => {
    const item: UnderlineTabItem = { id: 'a', label: 'A' };
    expect(tabCountText(item)).toBeUndefined();
  });

  it('returns a very large count as its full digits', () => {
    const item: UnderlineTabItem = { id: 'a', label: 'A', count: 1234567890 };
    expect(tabCountText(item)).toBe('1234567890');
  });
});

describe('resolveWizardStatus', () => {
  const plain: WizardStep = { id: 's', title: 'Step' };

  it('completes every step of a finished wizard without an explicit status', () => {
    expect(resolveWizardStatus(plain, 2, 5, 1, true)).toBe('complete');
  });

  it('keeps an explicit status over a finished wizard', () => {
    const skipped: WizardStep = { id: 's', title: 'Step', status: 'skipped' };
    expect(resolveWizardStatus(skipped, 0, 1, undefined, true)).toBe('skipped');
  });

  it('marks the only step of a one-step wizard as current when no step is given', () => {
    expect(resolveWizardStatus(plain, 0, 1, undefined, false)).toBe('current');
  });

  it('marks the last step current when the current step is the last one', () => {
    expect(resolveWizardStatus(plain, 4, 5, 4, false)).toBe('current');
    expect(resolveWizardStatus(plain, 3, 5, 4, false)).toBe('complete');
  });

  it('clamps a current step past the last step to the last step', () => {
    expect(resolveWizardStatus(plain, 4, 5, 9, false)).toBe('current');
  });

  it('marks a later step upcoming when no current step is given', () => {
    expect(resolveWizardStatus(plain, 2, 5, undefined, false)).toBe('upcoming');
  });
});

describe('stepProgressPercent', () => {
  it('returns zero for a wizard with no steps', () => {
    expect(stepProgressPercent([], false)).toBe(0);
  });

  it('returns 100 for one completed step and zero for one upcoming step', () => {
    expect(stepProgressPercent(['complete'], false)).toBe(100);
    expect(stepProgressPercent(['upcoming'], false)).toBe(0);
  });

  it('returns n divided by N for n completed of N steps', () => {
    const statuses: WizardStepStatus[] = [...steps(3, 'complete'), ...steps(1, 'upcoming')];
    expect(stepProgressPercent(statuses, false)).toBe(75);
  });

  it('returns 100 when every step is complete, the last step included', () => {
    expect(stepProgressPercent(steps(4, 'complete'), false)).toBe(100);
  });

  it('returns zero when no step is complete', () => {
    expect(stepProgressPercent(steps(4, 'upcoming'), false)).toBe(0);
  });

  it('keeps a finished wizard below 100 when one step failed', () => {
    expect(stepProgressPercent(['complete', 'error'], true)).toBe(50);
  });

  it('returns 100 for a finished wizard with no failed step', () => {
    expect(stepProgressPercent(['complete', 'skipped'], true)).toBe(100);
  });

  it('computes the percentage over a very large step count', () => {
    const statuses: WizardStepStatus[] = [...steps(250, 'complete'), ...steps(750, 'upcoming')];
    expect(stepProgressPercent(statuses, false)).toBe(25);
  });
});

describe('readinessPercent', () => {
  it('returns completed over total as a percentage', () => {
    expect(readinessPercent(1, 4)).toBe(25);
    expect(readinessPercent(3, 4)).toBe(75);
  });

  it('returns zero when there are no steps', () => {
    expect(readinessPercent(0, 0)).toBe(0);
  });

  it('returns 100 for a single step that is ready', () => {
    expect(readinessPercent(1, 1)).toBe(100);
  });

  it('returns 100 when all steps are ready', () => {
    expect(readinessPercent(5, 5)).toBe(100);
  });

  it('returns zero when no step is ready', () => {
    expect(readinessPercent(0, 5)).toBe(0);
  });

  it('returns zero for a negative completed count', () => {
    expect(readinessPercent(-1, 4)).toBe(0);
  });

  it('clamps a completed count above the total to 100', () => {
    expect(readinessPercent(6, 4)).toBe(100);
  });

  it('computes the percentage over very large counts', () => {
    expect(readinessPercent(1_000_000_000, 2_000_000_000)).toBe(50);
  });
});

describe('pillToChip', () => {
  const pill = (overrides: Partial<ActionBannerPill> = {}): ActionBannerPill => ({
    id: 'p',
    label: 'Pending',
    ...overrides
  });

  it('keeps the pill tone when it has one, and turns its count into count text', () => {
    const chip = pillToChip(pill({ count: 12, tone: 'info' }), 'caution');
    expect(chip.countText).toBe('12');
    expect(chip.tone).toBe('info');
  });

  it('takes the banner tone when the pill has no tone', () => {
    expect(pillToChip(pill(), 'caution').tone).toBe('caution');
  });

  it('turns a count of zero into count text of zero', () => {
    expect(pillToChip(pill({ count: 0 }), 'caution').countText).toBe('0');
  });

  it('leaves count text undefined when the pill has no count', () => {
    expect(pillToChip(pill(), 'caution').countText).toBeUndefined();
  });

  it('turns a very large count into its full digits', () => {
    expect(pillToChip(pill({ count: 1234567890 }), 'info').countText).toBe('1234567890');
  });

  it('carries the link and the handler through', () => {
    const onSelect = () => {};
    const chip = pillToChip(pill({ href: '#open', onSelect }), 'info');
    expect(chip.href).toBe('#open');
    expect(chip.onSelect).toBe(onSelect);
  });
});
