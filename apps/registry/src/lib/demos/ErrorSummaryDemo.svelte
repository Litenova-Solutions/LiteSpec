<script lang="ts">
	import ErrorSummary, { type ErrorSummaryItem } from '#blocks/ErrorSummary.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Field, FieldError, FieldLabel } from '#lib/components/ui/field/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(false);
	let name = $state('');
	let email = $state('');

	// Each entry names one field by its id; the last entry names no field.
	const items = $derived<ErrorSummaryItem[]>([
		{
			target: 'demo-name',
			text: stress
				? 'Enter the full name of every traveller on the trip, including the spelling used on the passport and any middle names'
				: 'Enter a name'
		},
		{ target: 'demo-email', text: 'Enter an email address in the form name@example.com' },
		{ target: null, text: 'The request could not be sent. Try again later.' }
	]);
</script>

<div class="flex flex-wrap items-center gap-2">
	<Button size="sm" variant={open ? 'outline' : 'default'} aria-pressed={open} onclick={() => (open = !open)}>
		{open ? 'Hide the summary' : 'Show the summary'}
	</Button>
</div>

<div class="mt-3 flex w-full max-w-form-body min-w-0 flex-col gap-5">
	{#if open}
		<ErrorSummary items={items} />
	{/if}

	<Field data-invalid={open}>
		<FieldLabel for="demo-name">Full name</FieldLabel>
		<Input id="demo-name" bind:value={name} aria-invalid={open ? true : undefined} />
		{#if open}
			<FieldError>Enter a name</FieldError>
		{/if}
	</Field>

	<Field data-invalid={open}>
		<FieldLabel for="demo-email">Email</FieldLabel>
		<Input id="demo-email" type="email" bind:value={email} aria-invalid={open ? true : undefined} />
		{#if open}
			<FieldError>Enter an email address in the form name@example.com</FieldError>
		{/if}
	</Field>
</div>
