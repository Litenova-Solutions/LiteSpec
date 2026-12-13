<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import FactList from './FactList.svelte';
	import Section from './Section.svelte';
	import type { FactListEntryFormats, FactListItem } from './fact-list-helpers.js';
	import type { TemplateCommand } from './template-helpers.js';
	import {
		alertTextOf,
		changeOf,
		confirmRuns,
		sectionsWithFacts,
		type ReviewSection,
		type ReviewState,
	} from './review-and-confirm-helpers.js';

	// The words the region draws. The consumer supplies them localized; the item draws no literal.
	export interface ReviewAndConfirmLabels {
		heading: string;
		intro?: string | undefined;
		// The text of the confirm command while the command is pending.
		pendingConfirm: string;
		// Accessible name of a change link, given the answer's label. Drawn as the link text too.
		changeLabel: (factLabel: string) => string;
		// Title of the alert the refusal or the failed check draws.
		alertTitle: string;
		// The sentence drawn when the check fails.
		error: string;
	}

	let {
		sections,
		entryFormats,
		labels,
		confirm,
		back = undefined,
		declaration = undefined,
		state: reviewState = 'ready',
		refusal = undefined,
		onChange = undefined,
		onConfirm,
		class: className = '',
	}: {
		// The answers in review order. A section with no answers draws nothing.
		sections: readonly ReviewSection[];
		entryFormats: FactListEntryFormats;
		labels: ReviewAndConfirmLabels;
		// The one primary command. Its id and label are drawn; activation runs onConfirm.
		confirm: TemplateCommand;
		// The secondary command, such as going back to the last step.
		back?: TemplateCommand | undefined;
		// A sentence the reader accepts by confirming. Drawn above the command row; never a checkbox.
		declaration?: string | undefined;
		state?: ReviewState | undefined;
		refusal?: { code: string; message: string } | undefined;
		// Called with the name of an answer whose change action is a button.
		onChange?: ((factName: string) => void) | undefined;
		// Runs once per press. A returned promise holds further presses until it settles.
		onConfirm: () => void | Promise<void>;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const alertId = `${uid}-alert`;
	const shown = $derived(sectionsWithFacts(sections));
	const alertText = $derived(alertTextOf(reviewState, refusal?.message, labels.error));

	let alertRoot = $state<HTMLElement | null>(null);
	let held = false;

	// The alert takes focus when it appears, as ErrorSummary does; it carries no live region of its own.
	$effect(() => {
		alertRoot?.focus();
	});

	function factsOf(facts: readonly FactListItem[]): FactListItem[] {
		return facts.map((fact) => ({ ...fact, ...changeOf(fact, labels.changeLabel, onChange) }));
	}

	function confirmPressed(): void {
		if (!confirmRuns(reviewState, held)) return;
		held = true;
		const result = onConfirm();
		if (result instanceof Promise) {
			result.then(release, release);
		} else {
			release();
		}
	}

	function release(): void {
		held = false;
	}
</script>

<div data-region="review-and-confirm" aria-busy={reviewState === 'pending'} class={cn('@container flex min-w-0 flex-col gap-group', className)}>
	{#if alertText !== undefined}
		{#key refusal}
			<Alert.Root
				bind:ref={alertRoot}
				variant="destructive"
				role="region"
				tabindex={-1}
				aria-labelledby={alertId}
				data-slot="review-alert"
				class="outline-none focus-visible:ring-3 focus-visible:ring-ring/50"
			>
				<Alert.Title id={alertId}>{labels.alertTitle}</Alert.Title>
				<Alert.Description>{alertText}</Alert.Description>
			</Alert.Root>
		{/key}
	{/if}

	<Section title={labels.heading} description={labels.intro}>
		{#each shown as section (section.id)}
			{#if section.title !== undefined}
				<Section title={section.title}>
					<FactList facts={factsOf(section.facts)} {entryFormats} />
				</Section>
			{:else}
				<FactList facts={factsOf(section.facts)} {entryFormats} />
			{/if}
		{/each}

		<div class="flex min-w-0 flex-col gap-group">
			{#if declaration !== undefined}
				<p class="text-body break-words">{declaration}</p>
			{/if}
			<div class="flex min-w-0 flex-wrap items-center gap-tight">
				{#if back !== undefined}
					<Button
						variant="outline"
						href={back.href}
						type={back.href === undefined ? 'button' : undefined}
						onclick={back.onclick}
						data-command={back.id}>{back.label}</Button
					>
				{/if}
				<Button
					type="button"
					class="ms-auto"
					disabled={reviewState === 'pending'}
					aria-busy={reviewState === 'pending'}
					onclick={confirmPressed}
					data-command={confirm.id}>{reviewState === 'pending' ? labels.pendingConfirm : confirm.label}</Button
				>
			</div>
		</div>
	</Section>
</div>
