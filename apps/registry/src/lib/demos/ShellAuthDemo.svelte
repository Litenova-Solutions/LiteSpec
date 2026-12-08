<script lang="ts">
	import ShellAuth from '#blocks/ShellAuth.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();
</script>

<ShellAuth
	title={stress ? 'Sign in to your workspace with a very long title that wraps' : 'Sign in'}
	description={stress
		? 'Access your workspace with your account email address and your password. Use a strong password that you do not reuse elsewhere.'
		: 'Access your workspace with your account email and password.'}
>
	<div class="space-y-2">
		<Label for="demo-email">Email</Label>
		<Input id="demo-email" type="email" placeholder="name@example.com" autocomplete="email" />
	</div>
	<div class="space-y-2">
		<Label for="demo-password">Password</Label>
		<Input id="demo-password" type="password" placeholder="Enter your password" autocomplete="current-password" />
	</div>
	<Button class="w-full" type="button">Sign in</Button>

	{#snippet footer()}
		<p class="text-center text-sm text-muted-foreground">
			No account yet?
			<a href="#demo" class="font-medium text-foreground underline underline-offset-4">Create one</a>
		</p>
	{/snippet}
</ShellAuth>
