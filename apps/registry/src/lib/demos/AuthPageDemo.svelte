<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import AuthPage, { type AuthField, type AuthPageLabels } from '#blocks/AuthPage.svelte';
	import type { FormRefusal } from '#blocks/template-helpers.js';
	import { textValueOf, type FormValues, type TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// The one password the demo accepts. Any other password is refused, so the refusal can be shown.
	const demoPassword = 'library';

	const fields: AuthField[] = [
		{ name: 'email', kind: 'email', required: true, autocomplete: 'username' },
		{ name: 'password', kind: 'text', required: true, secret: true, autocomplete: 'current-password' },
		{ name: 'remember', kind: 'boolean', required: false }
	];

	const labels = $derived<AuthPageLabels>({
		title: stress ? 'Sign in to your library account with a very long title that wraps across lines' : 'Sign in',
		description: stress
			? 'Access your loans and holds with your account email address and your password. Use the password you set when you joined.'
			: 'Access your loans and holds with your email and password.',
		fields: {
			email: { label: 'Email', placeholder: 'name@example.org' },
			password: { label: stress ? 'Password for the account, as set when you joined the library' : 'Password' },
			remember: { label: 'Keep me signed in on this device' }
		},
		reveal: { show: 'Show password', hide: 'Hide password' },
		submit: 'Sign in',
		submitting: 'Signing in',
		required: (label) => `Enter your ${label.toLowerCase()}`,
		invalid: (label) => `${label} is not valid`,
		errorSummaryTitle: 'There is a problem with your sign-in',
		states: {
			error: {
				title: 'Sign-in is not available',
				description: 'The sign-in service did not answer. Your entries are still here; try again.'
			},
			forbidden: {
				title: 'This account is locked',
				description: 'Ask the library desk to unlock it.'
			}
		}
	});

	const states: readonly TemplateState[] = ['ready', 'submitting', 'refused', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let values = $state<FormValues>({ email: '', password: '', remember: false });
	let status = $state('');
	let insideShell = $state(false);
	let withRecovery = $state(true);
	let withFooter = $state(true);

	const emptyNavigation: AppNavigation = { groups: [] };

	// A refused sign-in keeps the email and says so; a sign-in that passes clears the refusal.
	const refusal = $derived<FormRefusal | undefined>(
		chosen === 'refused' ? { text: 'The email and password do not match. Check them and try again.' } : undefined
	);

	function onSubmit(next: FormValues): void {
		if (textValueOf(next.password) !== demoPassword) {
			chosen = 'refused';
			status = '';
			return;
		}
		chosen = 'ready';
		status = `Signed in as ${textValueOf(next.email)} in this demo.`;
	}
</script>

{#snippet footerNote()}
	<p class="text-center text-sm text-muted-foreground">
		New reader?
		<button
			type="button"
			class="min-h-11 font-medium text-foreground underline underline-offset-4 @md:min-h-8"
			onclick={() => (status = 'Joining the library is not part of this preview.')}
		>
			Join the library
		</button>
	</p>
{/snippet}

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
		{#each states as token (token)}
			<Button
				size="sm"
				variant={chosen === token ? 'default' : 'outline'}
				aria-pressed={chosen === token}
				onclick={() => (chosen = token)}>{token}</Button
			>
		{/each}
	</div>
	<div class="flex flex-wrap items-center gap-x-6 gap-y-2 border-b pb-4">
		<Label for="auth-demo-shell" class="flex min-h-11 cursor-pointer items-center gap-2 text-sm md:min-h-8">
			<Switch id="auth-demo-shell" bind:checked={insideShell} />
			Inside app shell
		</Label>
		<Label for="auth-demo-recovery" class="flex min-h-11 cursor-pointer items-center gap-2 text-sm md:min-h-8">
			<Switch id="auth-demo-recovery" bind:checked={withRecovery} />
			Recovery link
		</Label>
		<Label for="auth-demo-footer" class="flex min-h-11 cursor-pointer items-center gap-2 text-sm md:min-h-8">
			<Switch id="auth-demo-footer" bind:checked={withFooter} />
			Footer
		</Label>
	</div>

	{#snippet auth()}
		<AuthPage
			{fields}
			{labels}
			entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
			bind:values
			{refusal}
			state={chosen}
			command="library-app.sign-in"
			recoveryHref={withRecovery ? '#reset-password' : undefined}
			recoveryLabel="Reset your password"
			footer={withFooter ? footerNote : undefined}
			{onSubmit}
		/>
	{/snippet}

	{#if insideShell}
		<AppShell navigation={emptyNavigation} brandName="Library">
			{@render auth()}
		</AppShell>
	{:else}
		{@render auth()}
	{/if}

	{#if status !== ''}
		<p class="text-sm" role="status">{status}</p>
	{/if}
</div>
