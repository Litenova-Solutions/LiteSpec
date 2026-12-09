<script lang="ts">
	import ShellAuth from '#blocks/ShellAuth.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let email = $state('');
	let password = $state('');
	let status = $state('');
	let isError = $state(false);

	function signIn(): void {
		if (email.trim() === '' || password === '') {
			isError = true;
			status = 'Enter your email address and password to sign in.';
			return;
		}
		isError = false;
		status = `Signed in as ${email.trim()} in this demo.`;
	}
</script>

<ShellAuth
	title={stress ? 'Sign in to your workspace with a very long title that wraps' : 'Sign in'}
	description={stress
		? 'Access your workspace with your account email address and your password. Use a strong password that you do not reuse elsewhere.'
		: 'Access your workspace with your account email and password.'}
>
	<form
		class="space-y-4"
		onsubmit={(event) => {
			event.preventDefault();
			signIn();
		}}
	>
		<div class="space-y-2">
			<Label for="demo-email">Email</Label>
			<Input id="demo-email" type="email" placeholder="name@example.com" autocomplete="email" bind:value={email} />
		</div>
		<div class="space-y-2">
			<Label for="demo-password">Password</Label>
			<Input
				id="demo-password"
				type="password"
				placeholder="Enter your password"
				autocomplete="current-password"
				bind:value={password}
			/>
		</div>
		{#if status !== ''}
			<p class="text-sm" role={isError ? 'alert' : 'status'}>{status}</p>
		{/if}
		<Button class="w-full" type="submit">Sign in</Button>
	</form>

	{#snippet footer()}
		<p class="text-center text-sm text-muted-foreground">
			No account yet?
			<button
				type="button"
				class="font-medium text-foreground underline underline-offset-4"
				onclick={() => {
					isError = false;
					status = 'Account creation is not part of this preview.';
				}}
			>
				Create one
			</button>
		</p>
	{/snippet}
</ShellAuth>
