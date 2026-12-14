<script lang="ts" module>
	import type { FormEntryFormats, FormFieldMarks, FormFieldsLabels } from './FormFields.svelte';
	import type { FormField, FormRefusal, FormValues, TemplateState } from './template-helpers.js';

	// A sign-in field. The autocomplete value and the secret marker are data the route passes, and FormFields draws both.
	export type AuthField = FormField & FormFieldMarks;

	export interface AuthPageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		// Keyed by field name, the same as FormPage.
		fields: FormFieldsLabels;
		// The accessible names of the password reveal toggle.
		reveal: { show: string; hide: string };
		submit: string;
		submitting: string;
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		errorSummaryTitle?: string;
		states: Partial<Record<TemplateState, { title: string; description?: string }>>;
	}
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import { hasContext, type Snippet } from 'svelte';
	import { appShellContextKey } from './shell-helpers.js';
	import ErrorSummary, { type ErrorSummaryItem } from './ErrorSummary.svelte';
	import FormFields from './FormFields.svelte';
	import { fieldAnchorOf, formErrorItemsOf, labelFor, readForcedState, validationErrorsOf } from './template-helpers.js';

	// AppShell owns the one main element and sets this context. Inside it, the auth page draws a div,
	// so the page keeps a single main.
	const insideAppShell = hasContext(appShellContextKey);

	let {
		fields,
		labels,
		entryFormats,
		values = $bindable({}),
		errors = {},
		refusal = undefined,
		state: stateProp = 'ready',
		command,
		onSubmit,
		recoveryHref = undefined,
		recoveryLabel = 'Forgot your password?',
		providers = undefined,
		body = undefined,
		footer = undefined,
		class: className = ''
	}: {
		fields: readonly AuthField[];
		labels: AuthPageLabels;
		entryFormats: FormEntryFormats;
		values?: FormValues;
		// Messages from the route by field name, such as a check the server ran.
		errors?: Record<string, string>;
		// The sentence for a wrong sign-in. It sits in the error summary, and names no field.
		refusal?: FormRefusal | undefined;
		state?: TemplateState | undefined;
		// The use case id the submit carries as data-command. A sign-in names none, so the route passes its own id.
		command: string;
		onSubmit: (values: FormValues) => void | Promise<void>;
		recoveryHref?: string | undefined;
		recoveryLabel?: string | undefined;
		// Provider buttons drawn above the credential form, such as OAuth or SSO entry points.
		// Each button the route draws carries its own data-command.
		providers?: Snippet | undefined;
		// Replaces the credential form and its submit region, such as a consent decision
		// or a workspace chooser. The brand, title, alerts and footer stay drawn here.
		body?: Snippet | undefined;
		// Content under the recovery link, such as a link to the other auth screen.
		footer?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const drawable = $derived<readonly TemplateState[]>(['ready', 'submitting', 'refused', 'error', 'forbidden']);
	let forced = $state<TemplateState | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<TemplateState>(forced ?? stateProp);

	// Submitting holds the form: a second submit does nothing until the first returns.
	let busy = $state(false);
	const locked = $derived(busy || shown === 'submitting' || shown === 'forbidden');

	// Problems found by the template on the last submit, and the attempt that found them.
	let localErrors = $state<Record<string, string>>({});
	let attempt = $state(0);

	const requiredText = $derived(labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`));
	const invalidText = $derived(labels.invalid ?? ((label: string) => `${label} is not valid`));

	function labelOf(name: string): string {
		return labelFor(name, labels.fields[name]?.label);
	}

	const items = $derived(formErrorItemsOf(fields, { ...errors, ...localErrors }, refusal));
	const summaryItems = $derived<ErrorSummaryItem[]>(
		items.map((item) => ({ target: item.field === null ? null : fieldAnchorOf(item.field), text: item.text }))
	);
	const messageByField = $derived<Record<string, string>>(
		Object.fromEntries(items.flatMap((item) => (item.field === null ? [] : [[item.field, item.text]])))
	);

	async function submit(event: SubmitEvent): Promise<void> {
		event.preventDefault();
		if (locked) return;
		localErrors = validationErrorsOf(fields, values, labelOf, {
			required: requiredText,
			invalid: invalidText
		});
		attempt += 1;
		if (Object.keys(localErrors).length > 0) return;
		busy = true;
		try {
			await onSubmit($state.snapshot(values) as FormValues);
		} finally {
			busy = false;
		}
	}

	const errorCopy = $derived(labels.states.error);
	const forbiddenCopy = $derived(labels.states.forbidden);
</script>

<svelte:head>
	<title>{labels.documentTitle ?? labels.title}</title>
</svelte:head>

{#snippet authCard()}
	<Card.Root class="w-full max-w-md">
		<Card.Header class="space-y-1">
			<h1 class="break-words text-xl font-semibold tracking-tight text-foreground [overflow-wrap:anywhere]">
				{labels.title}
			</h1>
			{#if labels.description}
				<Card.Description>{labels.description}</Card.Description>
			{/if}
		</Card.Header>
		<Card.Content data-frame class="grid gap-3">
			<div data-region="form" class="grid min-w-0 gap-3">
				{#if shown === 'error' && errorCopy !== undefined}
					<Alert.Root variant="destructive">
						<Alert.Title>{errorCopy.title}</Alert.Title>
						{#if errorCopy.description !== undefined}
							<Alert.Description>{errorCopy.description}</Alert.Description>
						{/if}
					</Alert.Root>
				{/if}
				{#if shown === 'forbidden' && forbiddenCopy !== undefined}
					<Alert.Root variant="destructive">
						<Alert.Title>{forbiddenCopy.title}</Alert.Title>
						{#if forbiddenCopy.description !== undefined}
							<Alert.Description>{forbiddenCopy.description}</Alert.Description>
						{/if}
					</Alert.Root>
				{/if}

				{#if providers !== undefined}
					<div data-region="providers" class="grid min-w-0 gap-3">
						{@render providers()}
					</div>
				{/if}
				{#if body !== undefined}
					{#if summaryItems.length > 0}
						{#key attempt}
							<ErrorSummary title={labels.errorSummaryTitle} items={summaryItems} />
						{/key}
					{/if}
					<div data-region="body" class="grid min-w-0 gap-3">
						{@render body()}
					</div>
				{:else}
					<form class="grid gap-3" onsubmit={submit} novalidate>
					{#if summaryItems.length > 0}
						{#key attempt}
							<ErrorSummary title={labels.errorSummaryTitle} items={summaryItems} />
						{/key}
					{/if}
					<FormFields
						{fields}
						bind:values
						errors={messageByField}
						labels={labels.fields}
						revealLabels={labels.reveal}
						{entryFormats}
						disabled={locked}
					/>
					<div>
						<Button
							type="submit"
							class="w-full"
							disabled={locked}
							data-command={command}
							aria-busy={locked}
						>
							{shown === 'submitting' ? labels.submitting : labels.submit}
						</Button>
					</div>
					</form>
				{/if}
			</div>
		</Card.Content>
		{#if recoveryHref || footer}
			<Card.Footer data-frame class="flex-col items-stretch gap-3">
				<div data-region="recovery" class="grid min-w-0 gap-3">
					{#if recoveryHref}
						<Button variant="link" class="justify-start px-0" href={recoveryHref}>
							{recoveryLabel}
						</Button>
					{/if}
					{#if footer}
						<div class="min-w-0 break-words [overflow-wrap:anywhere]">
							{@render footer()}
						</div>
					{/if}
				</div>
			</Card.Footer>
		{/if}
	</Card.Root>
{/snippet}

{#if insideAppShell}
	<div data-state={shown} class={cn('flex w-full min-w-0 justify-center p-4', className)}>
		{@render authCard()}
	</div>
{:else}
	<main
		id="main-content"
		data-state={shown}
		class={cn('flex min-h-screen w-full items-center justify-center bg-background p-4', className)}
	>
		{@render authCard()}
	</main>
{/if}
