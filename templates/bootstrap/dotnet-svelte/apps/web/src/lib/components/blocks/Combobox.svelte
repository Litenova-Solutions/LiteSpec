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
		placeholder = 'Select an option',
		searchPlaceholder = 'Search options...',
		emptyText = 'No results found.',
		clearable = false,
		clearLabel = 'Clear selection',
		loading = false,
		loadingLabel = 'Loading options...',
		disabled = false,
		id,
		ariaLabel,
		ariaInvalid,
		error = null,
		size = 'default',
		onValueChange,
		class: className
	}: {
		options: readonly ComboboxOption[];
		value?: string;
		placeholder?: string;
		searchPlaceholder?: string;
		emptyText?: string;
		clearable?: boolean;
		clearLabel?: string;
		loading?: boolean;
		loadingLabel?: string;
		disabled?: boolean;
		id?: string;
		ariaLabel?: string;
		ariaInvalid?: boolean;
		error?: string | null | undefined;
		size?: 'default' | 'sm';
		onValueChange?: (value: string) => void;
		class?: string;
	} = $props();

	const uid = $props.id();
	const listboxId = `${uid}-listbox`;

	let open = $state(false);
	let triggerRef = $state<HTMLElement | null>(null);

	const selected = $derived(options.find((option) => option.value === value));

	const showClear = $derived(clearable && !disabled && !loading && value !== '');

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

<div
	class={cn(
		'@container flex w-full min-w-0 items-center rounded-md border border-input bg-background',
		size === 'sm' ? 'h-8' : 'h-9'
	)}
>
	<Popover.Root bind:open>
		<Popover.Trigger>
			{#snippet child({ props })}
				<Button
					{...props}
					bind:ref={triggerRef}
					variant="ghost"
					role="combobox"
					aria-label={ariaLabel ?? placeholder}
					aria-expanded={open}
					aria-haspopup="listbox"
					aria-controls={listboxId}
					title={selected?.label}
					{id}
					aria-invalid={ariaInvalid}
					{disabled}
					class={cn(
						'w-full min-w-0 flex-1 shrink justify-between',
						size === 'sm' ? 'h-8 px-2.5 text-xs' : 'h-9',
						showClear && 'rounded-r-none',
						className
					)}
				>
					<span
						class={cn('min-w-0 flex-1 truncate text-left', selected == null && 'text-muted-foreground')}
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
		>
			<Command.Root>
				<Command.Input placeholder={searchPlaceholder} />
				<Command.List id={listboxId} aria-busy={loading}>
					{#if error != null && error !== ''}
						<div class="px-3 py-6 text-sm text-destructive" role="alert">{error}</div>
					{:else if loading}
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
											<span class="ml-auto max-w-24 truncate font-mono text-xs text-muted-foreground" title={option.code}>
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
			class={cn('shrink-0 rounded-l-none', size === 'sm' ? 'h-8' : 'h-9')}
		>
			<XIcon class={size === 'sm' ? 'size-3.5' : 'size-4'} aria-hidden="true" />
		</Button>
	{/if}
</div>
