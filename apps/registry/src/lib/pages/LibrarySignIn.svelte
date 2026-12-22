<script lang="ts">
	import AuthPage, { type AuthField, type AuthPageLabels } from '#blocks/AuthPage.svelte';
	import type { FormRefusal } from '#blocks/template-helpers.js';
	import type { FormValues } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The sign-in fields of the library-app sign-in screen, in record order. The autocomplete values and the
	// secret marker are the route's data: AuthPage draws each field with them.
	const fields: AuthField[] = [
		{ name: 'email', kind: 'email', required: true, autocomplete: 'username' },
		{ name: 'password', kind: 'text', required: true, secret: true, autocomplete: 'current-password' },
		{ name: 'remember', kind: 'boolean', required: false }
	];

	const labels: AuthPageLabels = {
		title: 'Sign in',
		description: 'Sign in to see your loans and holds.',
		fields: {
			email: { label: 'Email', placeholder: 'name@example.org' },
			password: { label: 'Password' },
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
			}
		}
	};

	// The email stays filled in after a refused sign-in; the password is cleared.
	let values = $state<FormValues>({ email: 'reader@example.org', password: '', remember: false });

	const refusal = $derived<FormRefusal | undefined>(
		stateProp === 'refused' ? { text: 'The email and password do not match. Check them and try again.' } : undefined
	);
</script>

<AuthPage
	{fields}
	{labels}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	bind:values
	{refusal}
	state={stateProp}
	command="library-app.sign-in"
	recoveryHref="#reset-password"
	recoveryLabel="Forgot your password?"
	onSubmit={() => undefined}
/>
