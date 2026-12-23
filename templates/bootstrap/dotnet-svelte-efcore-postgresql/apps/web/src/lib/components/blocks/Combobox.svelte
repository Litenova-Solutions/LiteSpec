<script lang="ts" module>
	export interface ComboboxOption {
		value: string;
		label: string;
		code?: string;
		group?: string;
		description?: string;
		disabled?: boolean;
	}
</script>

<script lang="ts">
	import { canClearValue, hasErrorMessage } from './combobox-helpers.js';
	import * as Field from '#lib/components/ui/field/index.js';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import * as Command from '#lib/components/ui/command/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import ChevronsUpDownIcon from '@lucide/svelte/icons/chevrons-up-down';
	import LoaderCircleIcon from '@lucide/svelte/icons/loader-circle';
	import XIcon from '@lucide/svelte/icons/x';
	import { SvelteMap } from 'svelte/reactivity';
	import { cn } from '#lib/utils.js';

	let {
		options,
		value = $bindable(''),
		label,
		hideLabel = false,
		description,
		placeholder = 'Select an option',
		searchPlaceholder = 'Search options...',
		searchLabel = 'Search options',
		emptyText = 'No results found.',
		clearable = false,
		clearLabel = 'Clear selection',
		loading = false,
		loadingLabel = 'Loading options...',
		disabled = false,
		id,
		error = null,
		ariaInvalid = false,
		size = 'default',
		onValueChange,
		onSearchChange = undefined,
		class: className
	}: {
		options: readonly ComboboxOption[];
		value?: string;
		label: string;
		hideLabel?: boolean;
		description?: string;
		placeholder?: string;
		searchPlaceholder?: string;
		searchLabel?: string;
		emptyText?: string;
		clearable?: boolean;
		clearLabel?: string;
		loading?: boolean;
		loadingLabel?: string;
		disabled?: boolean;
		id?: string;
		error?: string | null | undefined;
		ariaInvalid?: boolean;
		size?: 'default' | 'sm';
		onValueChange?: (value: string) => void;
		// Runs when the search query changes, so a caller can load server-filtered options. Client-side filtering stays the default when it is not given.
		onSearchChange?: ((query: string) => void) | undefined;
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

	const selected = $derived(options.find((option) => option.value === value));

	const hasError = $derived(hasErrorMessage(error));
	const invalid = $derived(ariaInvalid || hasError);
	const describedBy = $derived(
		[description ? descriptionId : undefined, hasError ? errorId : undefined]
			.filter((part) => part !== undefined)
			.join(' ') || undefined
	);

	const showClear = $derived(canClearValue(clearable, disabled, loading, value));

	const boxHeight = $derived(size === 'sm' ? 'h-11 md:h-8' : 'h-11 md:h-9');
	const textSize = $derived(size === 'sm' ? 'text-base md:text-xs' : 'text-base md:text-sm');
	const clearWidth = $derived(size === 'sm' ? 'w-11 md:w-8' : 'w-11 md:w-9');

	const grouped = $derived.by(() => {
		const groups = new SvelteMap<string | undefined, { key: string | undefined; options: ComboboxOption[] }>();
		for (const option of options) {
			const existing = groups.get(option.group);
			if (existing) {
				existing.options.push(option);
			} else {
				groups.set(option.group, { key: option.group, options: [option] });
			}
		}
		return [...groups.values()];
	});

	function handleSelect(next: string): void {
		value = next;
		onValueChange?.(next);
		open = false;
		triggerRef?.focus();
	}

	function handleClear(): void {
		value = '';
		onValueChange?.('');
		triggerRef?.focus();
	}
</script>

<Field.Field data-invalid={invalid} class={cn('min-w-0', className)}>
	<Field.Label for={inputId} class={cn(hideLabel && 'sr-only !w-px')}>{label}</Field.Label>
	{#if description}
		<Field.Description id={descriptionId}>{description}</Field.Description>
	{/if}
	<div
		class={cn(
			'@container flex w-full min-w-0 items-center rounded-md border border-input bg-background',
			boxHeight
		)}
	>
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
						role="combobox"
						aria-expanded={open}
						aria-haspopup="listbox"
						aria-controls={listboxId}
						aria-describedby={describedBy}
						title={selected?.label}
						id={inputId}
						aria-invalid={invalid}
						{disabled}
						class={cn(
							'h-full w-full min-w-0 flex-1 shrink justify-between',
							textSize,
							showClear && 'rounded-e-none'
						)}
					>
						<span
							class={cn('min-w-0 flex-1 truncate text-start', selected == null && 'text-muted-foreground')}
						>
							{selected?.label ?? placeholder}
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
						placeholder={searchPlaceholder}
						aria-label={searchLabel}
						class="text-base md:text-sm"
						oninput={(event) => onSearchChange?.(event.currentTarget.value)}
					/>
					<Command.List id={listboxId} tabindex={0} aria-busy={loading}>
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
										<Command.Item
											value={option.value}
											keywords={[option.label, option.code ?? '', option.description ?? '']}
											disabled={option.disabled}
											data-checked={option.value === value}
											onSelect={() => handleSelect(option.value)}
											class="min-h-11 text-base md:min-h-8 md:text-sm"
										>
											<span class="min-w-0 flex-1">
												<span class="block truncate" title={option.label}>{option.label}</span>
												{#if option.description}
													<span class="block truncate text-xs text-muted-foreground" title={option.description}>
														{option.description}
													</span>
												{/if}
											</span>
											{#if option.code}
												<span class="ms-auto max-w-24 truncate font-mono text-xs text-muted-foreground" title={option.code}>
													{option.code}
												</span>
											{/if}
										</Command.Item>
									{/each}
								</Command.Group>
							{/each}
						{/if}
					</Command.List>
				</Command.Root>
			</Popover.Content>
		</Popover.Root>
		{#if showClear}
			<Button
				variant="ghost"
				size={size === 'sm' ? 'icon-sm' : 'icon-lg'}
				aria-label={clearLabel}
				title={clearLabel}
				onclick={handleClear}
				class={cn('h-full shrink-0 rounded-s-none', clearWidth)}
			>
				<XIcon class={size === 'sm' ? 'size-3.5' : 'size-4'} aria-hidden="true" />
			</Button>
		{/if}
	</div>
	{#if hasError}
		<Field.Error id={errorId}>{error}</Field.Error>
	{/if}
</Field.Field>
