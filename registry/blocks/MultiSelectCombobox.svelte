<script lang="ts" module>
	export interface MultiSelectOption {
		value: string;
		label: string;
		code?: string;
		group?: string;
		description?: string;
		disabled?: boolean;
	}
</script>

<script lang="ts">
	import { tick } from 'svelte';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import * as Command from '#lib/components/ui/command/index.js';
	import { Badge } from '#lib/components/ui/badge/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import CheckIcon from '@lucide/svelte/icons/check';
	import ChevronsUpDownIcon from '@lucide/svelte/icons/chevrons-up-down';
	import LoaderCircleIcon from '@lucide/svelte/icons/loader-circle';
	import XIcon from '@lucide/svelte/icons/x';
	import { SvelteMap } from 'svelte/reactivity';
	import { cn } from '#lib/utils.js';

	let {
		options,
		values = $bindable<string[]>([]),
		placeholder = 'Select options',
		searchPlaceholder = 'Search...',
		emptyText = 'No matching options.',
		maxSelected,
		maxSelectedLabel = 'Maximum selections reached',
		chipDisplay = 'chips',
		countLabel,
		removeLabel,
		clearAllLabel = 'Clear all',
		loading = false,
		loadingLabel = 'Loading options',
		disabled = false,
		id,
		ariaInvalid = false,
		onValuesChange,
		class: className
	}: {
		options: readonly MultiSelectOption[];
		values?: string[];
		placeholder?: string;
		searchPlaceholder?: string;
		emptyText?: string;
		maxSelected?: number;
		maxSelectedLabel?: string;
		chipDisplay?: 'chips' | 'count';
		countLabel?: (count: number) => string;
		removeLabel?: (label: string) => string;
		clearAllLabel?: string;
		loading?: boolean;
		loadingLabel?: string;
		disabled?: boolean;
		id?: string;
		ariaInvalid?: boolean;
		onValuesChange?: (values: string[]) => void;
		class?: string;
	} = $props();

	const uid = $props.id();
	const listboxId = `${uid}-listbox`;

	let open = $state(false);
	let search = $state('');
	let triggerRef = $state<HTMLElement | null>(null);
	let searchRef = $state<HTMLInputElement | null>(null);
	let announcement = $state('');
	let announcementNonce = $state(0);

	const optionByValue = $derived(new Map(options.map((option) => [option.value, option])));

	const selectedOptions = $derived(
		values.map((value) => {
			const option = optionByValue.get(value);
			return {
				value,
				label: option?.label ?? value,
				disabled: option?.disabled ?? false
			};
		})
	);

	const grouped = $derived.by(() => {
		const groups = new SvelteMap<string | undefined, MultiSelectOption[]>();
		for (const option of options) {
			const existing = groups.get(option.group);
			if (existing) {
				existing.push(option);
			} else {
				groups.set(option.group, [option]);
			}
		}
		return [...groups.entries()].map(([key, groupOptions]) => ({
			key,
			options: groupOptions
		}));
	});

	const triggerText = $derived(
		chipDisplay === 'count' && values.length > 0
			? (countLabel?.(values.length) ?? `${values.length} selected`)
			: placeholder
	);

	const showTriggerText = $derived(chipDisplay === 'count' || values.length === 0);

	function commit(next: string[]): void {
		values = next;
		onValuesChange?.(next);
	}

	function announce(message: string): void {
		announcement = message;
		announcementNonce += 1;
	}

	async function focusSearchOrTrigger(): Promise<void> {
		if (open) {
			await tick();
			searchRef?.focus();
		} else {
			triggerRef?.focus();
		}
	}

	function toggleOption(option: MultiSelectOption): void {
		if (disabled || option.disabled) {
			return;
		}
		if (values.includes(option.value)) {
			commit(values.filter((value) => value !== option.value));
			return;
		}
		if (maxSelected !== undefined && values.length >= maxSelected) {
			announce(maxSelectedLabel);
			return;
		}
		commit([...values, option.value]);
	}

	function handleRemove(event: MouseEvent, value: string): void {
		event.stopPropagation();
		commit(values.filter((entry) => entry !== value));
		void focusSearchOrTrigger();
	}

	async function handleClearAll(): Promise<void> {
		if (values.length === 0) {
			return;
		}
		commit([]);
		await focusSearchOrTrigger();
	}

	function handleSearchKeydown(event: KeyboardEvent): void {
		if (event.key !== 'Backspace' || search !== '') {
			return;
		}
		const lastRemovable = [...values]
			.reverse()
			.find((value) => !(optionByValue.get(value)?.disabled ?? false));
		if (lastRemovable === undefined) {
			return;
		}
		event.preventDefault();
		const label = optionByValue.get(lastRemovable)?.label ?? lastRemovable;
		commit(values.filter((value) => value !== lastRemovable));
		announce(`${label} removed`);
	}
</script>

<div
	class={cn(
		'@container flex min-h-9 w-full min-w-0 flex-wrap items-center gap-1 rounded-lg border border-input bg-background px-1.5 py-1',
		disabled && 'opacity-50',
		className
	)}
>
	{#if chipDisplay === 'chips'}
		{#each selectedOptions as selected (selected.value)}
			<Badge variant="secondary" class="min-w-0 max-w-full shrink">
				<span class="min-w-0 truncate" title={selected.label}>{selected.label}</span>
				{#if !selected.disabled}
					<button
						type="button"
						aria-label={removeLabel?.(selected.label) ?? `Remove ${selected.label}`}
						title={removeLabel?.(selected.label) ?? `Remove ${selected.label}`}
						{disabled}
						onclick={(event) => handleRemove(event, selected.value)}
						class="inline-flex size-4 shrink-0 cursor-pointer items-center justify-center rounded-full text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring motion-reduce:transition-none"
					>
						<XIcon class="size-3" aria-hidden="true" />
					</button>
				{/if}
			</Badge>
		{/each}
	{/if}
	<Popover.Root
		bind:open
		onOpenChange={(nextOpen) => {
			if (!nextOpen) {
				search = '';
			}
		}}
	>
		<Popover.Trigger>
			{#snippet child({ props })}
				<Button
					{...props}
					bind:ref={triggerRef}
					variant="ghost"
					size="sm"
					role="combobox"
					aria-label={placeholder}
					aria-expanded={open}
					aria-haspopup="listbox"
					aria-controls={listboxId}
					title={showTriggerText ? triggerText : undefined}
					{id}
					aria-invalid={ariaInvalid}
					{disabled}
					class="min-w-0 flex-1 justify-between px-1.5"
				>
					<span
						class={cn(
							'min-w-0 flex-1 truncate text-left',
							!(chipDisplay === 'count' && values.length > 0) && 'text-muted-foreground'
						)}
					>
						{#if showTriggerText}
							{triggerText}
						{/if}
					</span>
					{#if loading}
						<LoaderCircleIcon
							class="size-4 shrink-0 animate-spin opacity-50 motion-reduce:animate-none"
							aria-hidden="true"
						/>
					{:else}
						<ChevronsUpDownIcon class="size-4 shrink-0 opacity-50" aria-hidden="true" />
					{/if}
				</Button>
			{/snippet}
		</Popover.Trigger>
		<Popover.Content
			class="w-(--bits-popover-anchor-width) min-w-56 max-w-[calc(100vw-2rem)] p-0"
			align="start"
		>
			<Command.Root>
				<Command.Input
					bind:value={search}
					bind:ref={searchRef}
					placeholder={searchPlaceholder}
					disabled={loading || disabled}
					onkeydown={handleSearchKeydown}
				/>
				<Command.List id={listboxId} aria-multiselectable="true" aria-busy={loading}>
					{#if loading}
						<div
							class="flex items-center gap-2 px-3 py-6 text-sm text-muted-foreground"
							role="status"
						>
							<LoaderCircleIcon
								class="size-4 animate-spin motion-reduce:animate-none"
								aria-hidden="true"
							/>
							<span>{loadingLabel}</span>
						</div>
					{:else}
						<Command.Empty>{emptyText}</Command.Empty>
						{#each grouped as group (group.key ?? 'options')}
							<Command.Group heading={group.key}>
								{#each group.options as option (option.value)}
									{@const checked = values.includes(option.value)}
									<Command.Item
										value={option.value}
										keywords={[option.label, option.code ?? '', option.description ?? '']}
										disabled={option.disabled}
										data-checked={checked}
										aria-selected={checked}
										onSelect={() => toggleOption(option)}
										class="[&>svg]:hidden"
									>
										<span
											aria-hidden="true"
											class={cn(
												'flex size-4 shrink-0 items-center justify-center rounded-[4px] border',
												checked
													? 'border-primary bg-primary text-primary-foreground'
													: 'border-input bg-background text-transparent'
											)}
										>
											<CheckIcon class="size-3" aria-hidden="true" />
										</span>
										<span class="flex min-w-0 flex-1 flex-col">
											<span class="truncate" title={option.label}>{option.label}</span>
											{#if option.description}
												<span
													class="truncate text-xs text-muted-foreground"
													title={option.description}
												>
													{option.description}
												</span>
											{/if}
										</span>
										{#if option.code}
											<span
												class="ml-auto max-w-24 shrink-0 truncate font-mono text-xs text-muted-foreground"
												title={option.code}
											>
												{option.code}
											</span>
										{/if}
									</Command.Item>
								{/each}
							</Command.Group>
						{/each}
					{/if}
				</Command.List>
				{#if values.length > 0 && !loading}
					<div class="flex items-center justify-end border-t border-border p-1">
						<Button
							variant="ghost"
							size="sm"
							{disabled}
							onclick={handleClearAll}
							class="focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
						>
							<XIcon class="size-4" aria-hidden="true" />
							<span>{clearAllLabel}</span>
						</Button>
					</div>
				{/if}
			</Command.Root>
		</Popover.Content>
	</Popover.Root>
	<div class="sr-only" aria-live="polite" aria-atomic="true">
		{#key announcementNonce}
			{announcement}
		{/key}
	</div>
</div>
