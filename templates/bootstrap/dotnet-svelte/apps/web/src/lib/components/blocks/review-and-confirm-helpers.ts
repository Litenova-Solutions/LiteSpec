// Pure helpers of the ReviewAndConfirm item: the sections it draws, the change action of each answer,
// the press guard of the confirm command, and the text of the one alert it draws.

import type { FactListItem } from './fact-list-helpers.js';

/** The state of a review: ready to confirm, submitting, refused by a rule, or failed. */
export type ReviewState = 'ready' | 'pending' | 'refused' | 'error';

/** One section of the review: its id, its optional title and the answers it groups, in the order the reader gave them. */
export interface ReviewSection {
	id: string;
	title?: string | undefined;
	facts: readonly FactListItem[];
}

/**
 * The sections that hold at least one answer. A section with no answers draws nothing.
 * @param sections the sections in review order.
 * @returns the sections with one or more facts, in the same order.
 */
export function sectionsWithFacts(sections: readonly ReviewSection[]): ReviewSection[] {
	return sections.filter((section) => section.facts.length > 0);
}

/** The change fields a review answer draws. */
export type ReviewChange = Pick<FactListItem, 'changeHref' | 'changeLabel' | 'onChange'>;

/**
 * The change link of one answer. An answer with a change address draws an anchor. An answer with its own change action draws a button that runs the review's handler with the answer's name. An answer with neither draws no link.
 * @param fact the answer.
 * @param changeLabel the accessible name of the link, from the consumer's labels, given the answer's label.
 * @param handler the review's change handler, called with the answer's name.
 * @returns the change fields to draw; all undefined for an answer with no change target.
 */
export function changeOf(
	fact: FactListItem,
	changeLabel: (factLabel: string) => string,
	handler?: ((factName: string) => void) | undefined,
): ReviewChange {
	if (fact.changeHref !== undefined) {
		return { changeHref: fact.changeHref, changeLabel: changeLabel(fact.label), onChange: undefined };
	}
	if (fact.onChange !== undefined) {
		const own = fact.onChange;
		return {
			changeHref: undefined,
			changeLabel: changeLabel(fact.label),
			onChange: () => {
				own();
				handler?.(fact.name);
			},
		};
	}
	return { changeHref: undefined, changeLabel: undefined, onChange: undefined };
}

/**
 * Whether a press of the confirm command runs the confirm action. Pending holds it, and a press that is still held runs it no second time.
 * @param state the state of the review.
 * @param held true from a press until its action settles.
 * @returns true only when the review is not pending and no press is held.
 */
export function confirmRuns(state: ReviewState, held: boolean): boolean {
	return state !== 'pending' && !held;
}

/**
 * The text of the one alert the review draws before its heading.
 * @param state the state of the review.
 * @param refusal the refusal sentence, when the rule refused the command.
 * @param errorText the sentence for a failed check.
 * @returns the error sentence for error, the refusal sentence for refused, and undefined otherwise or when refused names no sentence.
 */
export function alertTextOf(
	state: ReviewState,
	refusal: string | undefined,
	errorText: string,
): string | undefined {
	if (state === 'error') return errorText;
	if (state === 'refused') return refusal;
	return undefined;
}
