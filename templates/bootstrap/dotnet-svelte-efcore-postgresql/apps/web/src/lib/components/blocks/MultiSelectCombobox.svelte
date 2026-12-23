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
	import { hasErrorMessage, lastRemovableValue, toggleSelection } from './combobox-helpers.js';
	import * as Field from '#lib/components/ui/field/index.js';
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
		label,
		hideLabel = false,
		description,
		placeholder = 'Select options',
		searchPlaceholder = 'Search...',
		searchLabel = 'Search options',
		emptyText = 'No matching options.',
		maxSelected,
		maxSelectedLabel = 'Maximum selections reached',
		chipDisplay = 'chips',
		countLabel,
		removeLabel,
		removedLabel = undefined,
		clearAllLabel = 'Clear all',
		clearAllAnnouncement = undefined,
		maxVisibleChips = undefined,
		overflowLabel = undefined,
		loading = false,
		loadingLabel = 'Loading options',
		disabled = false,
		id,
		error = null,
		ariaInvalid = false,
		onValuesChange,
		class: className
	}: {
		options: readonly MultiSelectOption[];
		values?: string[];
		label: string;
		hideLabel?: boolean;
		description?: string;
		placeholder?: string;
		searchPlaceholder?: string;
		searchLabel?: string;
		emptyText?: string;
		maxSelected?: number;
		maxSelectedLabel?: string;
		chipDisplay?: 'chips' | 'count';
		countLabel?: (count: number) => string;
		removeLabel?: (label: string) => string;
		// The live-region announcement after a chip is removed, by the removed chip's label.
		removedLabel?: ((label: string) => string) | undefined;
		clearAllLabel?: string;
		// The live-region announcement after all selections are cleared.
		clearAllAnnouncement?: string | undefined;
		// How many selected chips show before the rest collapse into one overflow chip. Undefined shows every chip.
		maxVisibleChips?: number | undefined;
		// The overflow chip's text: the hidden count by this function, or this text as it stands.
		overflowLabel?: string | ((hidden: number) => string) | undefined;
		loading?: boolean;
		loadingLabel?: string;
		disabled?: boolean;
		id?: string;
		error?: string | null | undefined;
		ariaInvalid?: boolean;
		onValuesChange?: (values: string[]) => void;
		class?: string;
	} = $props();

	const uid = $props.id();
	const listboxId = `${uid}-listbox`;
	const descriptionId = `${uid}-description`;
	const errorId = `${uid}-error`;
	const inputId = $derived(id ?? `${uid}-trigger`);

	let open = $state(false);
	let search = $state('');
	let triggerRef = $state<HTMLElement | null>(null);
	let searchRef = $state<HTMLInputElement | null>(null);
	let announcement = $state('');
	let announcementNonce = $state(0);

	const hasError = $derived(hasErrorMessage(error));
	const invalid = $derived(ariaInvalid || hasError);
	const describedBy = $derived(
		[description ? descriptionId : undefined, hasError ? errorId : undefined]
			.filter((part) => part !== undefined)
			.join(' ') || undefined
	);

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

	const visibleSelectedOptions = $derived(
		maxVisibleChips === undefined
			? selectedOptions
			: selectedOptions.slice(0, Math.max(0, Math.trunc(maxVisibleChips)))
	);
	const hiddenSelectedCount = $derived(selectedOptions.length - visibleSelectedOptions.length);

	function overflowTextFor(hidden: number): string {
		if (typeof overflowLabel === 'function') return overflowLabel(hidden);
		if (typeof overflowLabel === 'string') return overflowLabel;
		return `+${hidden} more`;
	}

	const overflowText = $derived(hiddenSelectedCount > 0 ? overflowTextFor(hiddenSelectedCount) : '');

	const triggerText = $derived(
		chipDisplay === 'count' && values.length > 0
			? (countLabel?.(values.length) ?? `${values.length} selected`)
			: placeholder
	);

	const showTriggerText = $derived(chipDisplay === 'count' || values.length === 0);

	const boxHeight = 'min-h-11 md:min-h-9';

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
		const result = toggleSelection(values, option.value, maxSelected);
		if (result.refused) {
			announce(maxSelectedLabel);
			return;
		}
		commit(result.values);
	}

	function handleRemove(event: MouseEvent, value: string): void {
		event.stopPropagation();
		const removedText = optionByValue.get(value)?.label ?? value;
		commit(values.filter((entry) => entry !== value));
		announce(removedLabel?.(removedText) ?? `${removedText} removed`);
		void focusSearchOrTrigger();
	}

	async function handleClearAll(): Promise<void> {
		if (values.length === 0) {
			return;
		}
		commit([]);
		announce(clearAllAnnouncement ?? 'All selections cleared');
		await focusSearchOrTrigger();
	}

	function handleSearchKeydown(event: KeyboardEvent): void {
		if (event.key !== 'Backspace' || search !== '') {
			return;
		}
		const target = lastRemovableValue(values, (value) => optionByValue.get(value)?.disabled ?? false);
		if (target === undefined) {
			return;
		}
		event.preventDefault();
		const targetLabel = optionByValue.get(target)?.label ?? target;
		commit(values.filter((value) => value !== target));
		announce(removedLabel?.(targetLabel) ?? `${targetLabel} removed`);
	}
</script>

<Field.Field data-invalid={invalid} class={cn('min-w-0', className)}>
	<Field.Label for={inputId} class={cn(hideLabel && 'sr-only !w-px')}>{label}</Field.Label>
	{#if description}
		<Field.Description id={descriptionId}>{description}</Field.Description>
	{/if}
	<div
		class={cn(
			'@container flex w-full min-w-0 flex-wrap items-center gap-1 rounded-lg border border-input bg-background px-1.5 py-1',
			boxHeight,
			disabled && 'cursor-not-allowed bg-muted'
		)}
	>
		{#if chipDisplay === 'chips'}
			{#each visibleSelectedOptions as selected (selected.value)}
				<Badge variant="secondary" class="h-auto min-h-5 min-w-0 max-w-full shrink py-0.5 text-base md:text-xs">
					<span class="min-w-0 truncate" title={selected.label}>{selected.label}</span>
					{#if !selected.disabled}
						<button
							type="button"
							aria-label={removeLabel?.(selected.label) ?? `Remove ${selected.label}`}
							title={removeLabel?.(selected.label) ?? `Remove ${selected.label}`}
							{disabled}
							onclick={(event) => handleRemove(event, selected.value)}
							class="-me-1 inline-flex size-6 shrink-0 cursor-pointer items-center justify-center rounded-full text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring motion-reduce:transition-none"
						>
							<XIcon class="size-3" aria-hidden="true" />
						</button>
					{/if}
				</Badge>
			{/each}
			{#if hiddenSelectedCount > 0}
				<Badge variant="secondary" class="h-auto min-h-5 shrink py-0.5 text-base md:text-xs">
					<span class="truncate">{overflowText}</span>
				</Badge>
			{/if}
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
						aria-expanded={open}
						aria-haspopup="listbox"
						aria-controls={listboxId}
						aria-describedby={describedBy}
						title={showTriggerText ? triggerText : undefined}
						id={inputId}
						aria-invalid={invalid}
						{disabled}
						class="h-auto min-h-9 min-w-0 flex-1 justify-between px-1.5 text-base md:min-h-8 md:text-sm"
					>
						<span
							class={cn(
								'min-w-0 flex-1 truncate text-start',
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
				onCloseAutoFocus={(event) => {
					event.preventDefault();
					triggerRef?.focus();
				}}
			>
				<Command.Root>
					<Command.Input
						bind:value={search}
						bind:ref={searchRef}
						placeholder={searchPlaceholder}
						aria-label={searchLabel}
						disabled={loading || disabled}
						onkeydown={handleSearchKeydown}
						class="text-base md:text-sm"
					/>
					<Command.List id={listboxId} tabindex={0} aria-multiselectable="true" aria-busy={loading}>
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
											aria-checked={checked}
											onSelect={() => toggleOption(option)}
											class="min-h-11 text-base md:min-h-8 md:text-sm [&>svg]:hidden"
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
													class="ms-auto max-w-24 shrink-0 truncate font-mono text-xs text-muted-foreground"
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
								class="min-h-11 text-base md:min-h-8 md:text-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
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
	{#if hasError}
		<Field.Error id={errorId}>{error}</Field.Error>
	{/if}
</Field.Field>
