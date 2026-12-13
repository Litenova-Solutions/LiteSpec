// Shared types and pure helpers for the workflow blocks. This file imports
// no block, so the registry dependency graph has no cycle through it.

import type { StatusTone } from './status-tone.js';
import type { FactListItem } from './fact-list-helpers.js';
import type { DataTableColumnKind } from './table-helpers.js';
import {
	isEmptyValue,
	labelFor,
	type FormField,
	type FormFieldKind,
	type FormValue,
	type FormValues,
} from './template-helpers.js';
import type { TemplateValue } from './value-format.js';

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

/** One step of the wizard page: its id, its label and the names of the fields it asks, in the order the step lists them. */
export interface WizardPageStep {
	id: string;
	label: string;
	fields: readonly string[];
}

/** The labels the review of a wizard page reads. */
export interface WizardReviewLabels {
	yes: string;
	no: string;
	change: (label: string) => string;
}

/**
 * The fields a step asks, in record order, so a step draws its fields in the order the record gives them.
 * @param fields the form fields of the command, in record order.
 * @param names the field names the step lists.
 * @returns the fields whose names the step lists. A name the record does not give is dropped.
 */
export function stepFieldsOf(fields: readonly FormField[], names: readonly string[]): FormField[] {
	return fields.filter((field) => names.includes(field.name));
}

/**
 * The index of the step the page is on. The page starts on its first step, so an id the steps do not hold reads as the first.
 * @param steps the steps of the wizard.
 * @param id the id of the current step, or undefined before the page has chosen one.
 * @returns the zero-based index of the step with that id, or 0 when none has it.
 */
export function stepIndexOf(steps: readonly { id: string }[], id: string | undefined): number {
	if (id === undefined) return 0;
	const index = steps.findIndex((step) => step.id === id);
	return index === -1 ? 0 : index;
}

/**
 * The first step that asks a field with an error, so a submit that fails returns the reader to the field it cannot send.
 * @param steps the steps of the wizard, in order.
 * @param errors the messages by field name.
 * @returns the zero-based index of the first step that lists an errored field, or -1 when no step does.
 */
export function firstStepWithErrorOf(steps: readonly WizardPageStep[], errors: Readonly<Record<string, string>>): number {
	return steps.findIndex((step) => step.fields.some((name) => errors[name] !== undefined));
}

/** The record type kind of a form field, as the fact list formats it. */
function factKindOf(kind: FormFieldKind): DataTableColumnKind {
	switch (kind) {
		case 'integer':
		case 'decimal':
			return 'quantity';
		case 'money':
			return 'money';
		case 'date':
			return 'date';
		case 'date-time':
			return 'date-time';
		case 'id':
			return 'id';
		default:
			return 'text';
	}
}

/**
 * The value of an answer as the review draws it: a choice or a reference by its text, a checkbox by yes or no, a list joined, and no answer as null.
 * @param field the form field the answer is for.
 * @param value the answer as the draft holds it.
 * @param options the options of each reference field, by field name.
 * @param labels the review's words for a checkbox.
 * @param choices the text of each choice, by choice value.
 * @returns the value the fact draws.
 */
function answerOf(
	field: FormField,
	value: FormValue | undefined,
	options: Readonly<Record<string, readonly { value: string; label: string }[]>>,
	labels: WizardReviewLabels,
	choices: Readonly<Record<string, string>>,
): TemplateValue {
	if (typeof value === 'boolean') return value ? labels.yes : labels.no;
	if (Array.isArray(value)) {
		if (value.length === 0) return null;
		return value.map((item) => choices[item] ?? item).join(', ');
	}
	if (isEmptyValue(value)) return null;
	if (typeof value === 'string') {
		if (field.kind === 'choice') return choices[value] ?? value;
		if (field.kind === 'id') return options[field.name]?.find((option) => option.value === value)?.label ?? value;
		return value;
	}
	return value ?? null;
}

/** The labels and values the review reads from the wizard, with the change action of each step. */
export interface ReviewFactsInput {
	steps: readonly WizardPageStep[];
	fields: readonly FormField[];
	values: Readonly<FormValues>;
	labels: Readonly<Record<string, { label?: string; choices?: Readonly<Record<string, string>> }>>;
	options: Readonly<Record<string, readonly { value: string; label: string }[]>>;
	review: WizardReviewLabels;
	onChange: (stepId: string) => void;
}

/**
 * The answers the review of a wizard shows: one fact for each field of every step before the last, in step order, each with a change action that returns to its step.
 * The last step is the review itself and shows no answer of its own.
 * @param input the steps, fields, draft, labels, options, review words and the change action.
 * @returns one fact per field the answering steps list. A field the record does not give is skipped.
 */
export function reviewFactsOf(input: ReviewFactsInput): FactListItem[] {
	const facts: FactListItem[] = [];
	for (const step of input.steps.slice(0, -1)) {
		for (const name of step.fields) {
			const field = input.fields.find((candidate) => candidate.name === name);
			if (field === undefined) continue;
			const label = labelFor(name, input.labels[name]?.label);
			facts.push({
				name,
				kind: factKindOf(field.kind),
				label,
				value: answerOf(field, input.values[name], input.options, input.review, input.labels[name]?.choices ?? {}),
				changeLabel: input.review.change(label),
				onChange: () => input.onChange(step.id),
			});
		}
	}
	return facts;
}
