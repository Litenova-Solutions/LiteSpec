<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import ShellAuth from '#blocks/ShellAuth.svelte';
	import * as Field from '#lib/components/ui/field/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import EyeIcon from '@lucide/svelte/icons/eye';
	import EyeOffIcon from '@lucide/svelte/icons/eye-off';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let email = $state('');
	let password = $state('');
	let passwordRevealed = $state(false);
	let error = $state<string | null>(null);
	let status = $state('');
	let withRecovery = $state(true);
	let withFooter = $state(true);
	let insideShell = $state(false);

	const emptyNavigation: AppNavigation = { groups: [] };

	const emailInvalid = $derived(error !== null && email.trim() === '');
	const passwordInvalid = $derived(error !== null && password === '');

	function signIn(): void {
		if (email.trim() === '' || password === '') {
			error = 'Enter your email address and password to sign in.';
			status = '';
			return;
		}
		error = null;
		status = `Signed in as ${email.trim()} in this demo.`;
	}
</script>

{#snippet footerNote()}
	<p class="text-center text-sm text-muted-foreground">
		No account yet?
		<button
			type="button"
			class="min-h-11 font-medium text-foreground underline underline-offset-4 @md:min-h-8"
			onclick={() => {
				error = null;
				status = 'Account creation is not part of this preview.';
			}}
		>
			Create one
		</button>
	</p>
{/snippet}

{#snippet auth()}
	<ShellAuth
		title={stress ? 'Sign in to your workspace with a very long title that wraps across lines' : 'Sign in'}
		description={stress
			? 'Access your workspace with your account email address and your password. Use a strong password that you do not reuse elsewhere.'
			: 'Access your workspace with your account email and password.'}
		error={error}
		recoveryHref={withRecovery ? '#reset-password' : undefined}
		recoveryLabel="Reset your password"
		footer={withFooter ? footerNote : undefined}
	>
		{#snippet children({ errorId })}
			<form
				class="grid gap-4"
				novalidate
				onsubmit={(event) => {
					event.preventDefault();
					signIn();
				}}
			>
				<Field.Field data-invalid={emailInvalid ? 'true' : undefined}>
					<Field.Label for="demo-email">Email</Field.Label>
					<Input
						id="demo-email"
						type="email"
						placeholder="name@example.com"
						autocomplete="email"
						class="min-h-11 @md:min-h-9"
						bind:value={email}
						aria-invalid={emailInvalid ? 'true' : undefined}
						aria-describedby={errorId}
					/>
				</Field.Field>
				<Field.Field data-invalid={passwordInvalid ? 'true' : undefined}>
					<Field.Label for="demo-password">Password</Field.Label>
					<div class="flex min-w-0 gap-2">
						<Input
							id="demo-password"
							type={passwordRevealed ? 'text' : 'password'}
							placeholder="Enter your password"
							autocomplete="current-password"
							class="min-h-11 min-w-0 flex-1 @md:min-h-9"
							bind:value={password}
							aria-invalid={passwordInvalid ? 'true' : undefined}
							aria-describedby={errorId}
						/>
						<Button
							variant="outline"
							size="icon-sm"
							class="min-h-11 min-w-11 shrink-0 @md:min-h-9 @md:min-w-9"
							aria-label={passwordRevealed ? 'Hide password' : 'Show password'}
							aria-pressed={passwordRevealed}
							onclick={() => (passwordRevealed = !passwordRevealed)}
						>
							{#if passwordRevealed}
								<EyeOffIcon class="size-4" aria-hidden="true" />
							{:else}
								<EyeIcon class="size-4" aria-hidden="true" />
							{/if}
						</Button>
					</div>
				</Field.Field>
				{#if status !== ''}
					<p class="text-sm" role="status">{status}</p>
				{/if}
				<Button class="min-h-11 w-full @md:min-h-9" type="submit">Sign in</Button>
			</form>
		{/snippet}
	</ShellAuth>
{/snippet}

<div class="space-y-4">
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
	{#if insideShell}
		<AppShell navigation={emptyNavigation} brandName="Registry App">
			{@render auth()}
		</AppShell>
	{:else}
		{@render auth()}
	{/if}
</div>
