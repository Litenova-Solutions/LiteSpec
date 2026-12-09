<script lang="ts">
	import SettingsPageLayout from '#blocks/SettingsPageLayout.svelte';
	import type { SettingsNavItem } from '#blocks/SettingsPageLayout.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import * as Select from '#lib/components/ui/select/index.js';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let activeId = $state('profile');
	let mobileNav = $state<'pills' | 'select'>('pills');
	let saving = $state(false);
	let status = $state('');

	const mobileNavOptions: { value: 'pills' | 'select'; label: string }[] = [
		{ value: 'pills', label: 'Pill bar' },
		{ value: 'select', label: 'Select menu' }
	];

	function toggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}

	interface SettingsValues {
		displayName: string;
		email: string;
		workspaceName: string;
		notificationFrequency: string;
	}

	const initialValues: SettingsValues = {
		displayName: 'Alex Morgan',
		email: 'alex@example.com',
		workspaceName: 'Registry workspace',
		notificationFrequency: 'immediate'
	};
	let saved = $state<SettingsValues>({ ...initialValues });
	let displayName = $state(initialValues.displayName);
	let email = $state(initialValues.email);
	let workspaceName = $state(initialValues.workspaceName);
	let notificationFrequency = $state(initialValues.notificationFrequency);

	const dirty = $derived(
		displayName !== saved.displayName ||
			email !== saved.email ||
			workspaceName !== saved.workspaceName ||
			notificationFrequency !== saved.notificationFrequency
	);

	const navItems: SettingsNavItem[] = $derived(
		stress
			? [
					{ id: 'profile', label: 'Profile and account details', description: 'Name and sign-in email' },
					{ id: 'workspace', label: 'Workspace', description: 'Name shown to every member', badge: '12' },
					{ id: 'notifications', label: 'Notifications for the whole team', description: 'Frequency of updates' },
					{ id: 'billing', label: 'Billing and subscription', description: 'Plan and invoices' },
					{ id: 'integrations', label: 'Integrations', description: 'Connected services' }
				]
			: [
					{ id: 'profile', label: 'Profile', description: 'Name and sign-in email' },
					{ id: 'workspace', label: 'Workspace', description: 'Name shown to every member' },
					{ id: 'notifications', label: 'Notifications', description: 'Frequency of updates' },
					{ id: 'billing', label: 'Billing', description: 'Plan and invoices' }
				]
	);

	async function save(): Promise<void> {
		saving = true;
		await new Promise((resolve) => setTimeout(resolve, 600));
		saved = { displayName, email, workspaceName, notificationFrequency };
		saving = false;
		status = 'Settings saved in this demo.';
	}

	function discard(): void {
		displayName = saved.displayName;
		email = saved.email;
		workspaceName = saved.workspaceName;
		notificationFrequency = saved.notificationFrequency;
		status = 'Changes discarded.';
	}
</script>

<div class="space-y-3">
	<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Mobile navigation">
		{#each mobileNavOptions as option (option.value)}
			<button
				type="button"
				aria-pressed={mobileNav === option.value}
				class={toggleClass(mobileNav === option.value)}
				onclick={() => (mobileNav = option.value)}
			>
				{option.label}
			</button>
		{/each}
	</div>

	<SettingsPageLayout
		title="Workspace settings"
	description="Change a field, then save or discard from the unsaved changes bar."
	{navItems}
	bind:activeId
	mobileNav={mobileNav}
	{dirty}
	{saving}
	onSave={() => void save()}
	onDiscard={discard}
>
	<div class="space-y-4">
		{#if status !== ''}
			<p class="text-sm" aria-live="polite">{status}</p>
		{/if}

		{#if activeId === 'profile'}
			<div class="space-y-2">
				<h3 class="text-base font-semibold tracking-tight">Profile</h3>
				<div class="space-y-1.5">
					<Label for="demo-settings-name">Display name</Label>
					<Input id="demo-settings-name" bind:value={displayName} />
				</div>
				<div class="space-y-1.5">
					<Label for="demo-settings-email">Email</Label>
					<Input id="demo-settings-email" type="email" bind:value={email} />
				</div>
			</div>
		{:else if activeId === 'workspace'}
			<div class="space-y-2">
				<h3 class="text-base font-semibold tracking-tight">Workspace</h3>
				<div class="space-y-1.5">
					<Label for="demo-settings-workspace">Workspace name</Label>
					<Input id="demo-settings-workspace" bind:value={workspaceName} />
				</div>
			</div>
		{:else if activeId === 'notifications'}
			<div class="space-y-2">
				<h3 class="text-base font-semibold tracking-tight">Notifications</h3>
				<div class="flex items-center gap-2">
					<Label for="demo-settings-frequency">Send updates</Label>
					<Select.Root type="single" bind:value={notificationFrequency}>
						<Select.Trigger id="demo-settings-frequency" class="w-48">
							<Select.Value placeholder="Frequency" />
						</Select.Trigger>
						<Select.Content>
							<Select.Item value="immediate" label="Immediately" />
							<Select.Item value="daily" label="Once a day" />
							<Select.Item value="weekly" label="Once a week" />
						</Select.Content>
					</Select.Root>
				</div>
			</div>
		{:else if activeId === 'billing'}
			<div class="space-y-2">
				<h3 class="text-base font-semibold tracking-tight">Billing</h3>
				<p class="text-sm text-muted-foreground">
					Current plan amount: <span class="font-medium text-foreground">{formatAmountText(locale, 49)}</span> per month.
				</p>
				<Button size="sm" variant="outline" onclick={() => (status = 'Invoices open in the billing portal of this demo.')}>
					View invoices
				</Button>
			</div>
		{:else}
			<div class="space-y-2">
				<h3 class="text-base font-semibold tracking-tight">Integrations</h3>
				<p class="text-sm text-muted-foreground">Connected services appear here.</p>
				<Button size="sm" variant="outline" onclick={() => (status = 'No new integrations in this demo.')}>
					Browse integrations
				</Button>
			</div>
		{/if}
	</div>
</SettingsPageLayout>
</div>
