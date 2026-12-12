// Shared types and pure helpers for the workflow blocks. This file imports
// no block, so the registry dependency graph has no cycle through it.

import type { StatusTone } from './status-tone.js';

export interface UnderlineTabItem {
	id: string;
	label: string;
	count?: number;
	countText?: string;
	disabled?: boolean;
	href?: string;
}

export type WizardStepStatus =
	| 'complete'
	| 'current'
	| 'upcoming'
	| 'error'
	| 'skipped'
	| 'disabled';

export interface WizardStep {
	id: string;
	title: string;
	description?: string;
	status?: WizardStepStatus;
	optional?: boolean;
}

export interface AttentionChipItem {
	id: string;
	label: string;
	countText?: string | undefined;
	href?: string | undefined;
	onSelect?: (() => void) | undefined;
	tone?: StatusTone | undefined;
}

export interface ActionBannerPill {
	id: string;
	label: string;
	count?: number;
	tone?: StatusTone;
	href?: string;
	onSelect?: () => void;
}

export function tabCountText(item: UnderlineTabItem): string | undefined {
	if (item.countText !== undefined) {
		return item.countText;
	}
	if (item.count !== undefined) {
		return String(item.count);
	}
	return undefined;
}

// An explicit step status wins. Otherwise a finished wizard completes every
// step, and a current step splits the rest into complete and upcoming.
export function resolveWizardStatus(
	step: WizardStep,
	index: number,
	total: number,
	currentStep: number | undefined,
	finished: boolean
): WizardStepStatus {
	if (step.status !== undefined) {
		return step.status;
	}
	if (finished) {
		return 'complete';
	}
	if (currentStep !== undefined) {
		const currentIndex = Math.min(Math.max(Math.trunc(currentStep), 0), Math.max(total - 1, 0));
		if (index < currentIndex) {
			return 'complete';
		}
		if (index === currentIndex) {
			return 'current';
		}
		return 'upcoming';
	}
	return index === 0 ? 'current' : 'upcoming';
}

// The bar and the percentage read this one number, counted over the same
// steps: completed and skipped steps count as done, and a failed step
// keeps a finished wizard below 100.
export function stepProgressPercent(
	statuses: readonly WizardStepStatus[],
	finished: boolean
): number {
	if (statuses.length === 0) {
		return 0;
	}
	if (finished && !statuses.includes('error')) {
		return 100;
	}
	const done = statuses.filter((status) => status === 'complete' || status === 'skipped').length;
	return Math.round((done / statuses.length) * 100);
}

export function readinessPercent(completedCount: number, totalCount: number): number {
	if (!Number.isFinite(completedCount) || !Number.isFinite(totalCount) || totalCount <= 0) {
		return 0;
	}
	return Math.min(100, Math.max(0, Math.round((completedCount / totalCount) * 100)));
}

// A pill is an attention chip. A pill with no tone takes the banner tone,
// and a count becomes the chip's count text.
export function pillToChip(pill: ActionBannerPill, bannerTone: StatusTone): AttentionChipItem {
	return {
		id: pill.id,
		label: pill.label,
		countText: pill.count === undefined ? undefined : String(pill.count),
		href: pill.href,
		onSelect: pill.onSelect,
		tone: pill.tone ?? bannerTone
	};
}
