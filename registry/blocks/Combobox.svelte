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
	import { cn } from '#lib/utils.js';

	let {
		options,
		value = $bindable(''),
		placeholder = 'Select an option',
		searchPlaceholder = 'Search options...',
		emptyText = 'No results found.',
		disabled = false,
		id,
		ariaLabel,
		ariaInvalid,
		onValueChange,
		class: className
	}: {
		options: readonly ComboboxOption[];
		value?: string;
		placeholder?: string;
		searchPlaceholder?: string;
		emptyText?: string;
		disabled?: boolean;
		id?: string;
		ariaLabel?: string;
		ariaInvalid?: boolean;
		onValueChange?: (value: string) => void;
		class?: string;
	} = $props();

	let open = $state(false);
	let triggerRef = $state<HTMLElement | null>(null);

	const selected = $derived(options.find((option) => option.value === value));

	const grouped = $derived.by(() => {
		const groups: { key: string | undefined; options: ComboboxOption[] }[] = [];
		for (const option of options) {
			const existing = groups.find((group) => group.key === option.group);
			if (existing) {
				existing.options.push(option);
			} else {
				groups.push({ key: option.group, options: [option] });
			}
		}
		return groups;
	});

	function handleSelect(next: string): void {
		value = next;
		onValueChange?.(next);
		open = false;
		triggerRef?.focus();
	}
</script>

<Popover.Root bind:open>
	<Popover.Trigger>
		{#snippet child({ props })}
			<Button
				{...props}
				bind:ref={triggerRef}
				variant="outline"
				role="combobox"
				aria-label={ariaLabel ?? placeholder}
				aria-expanded={open}
				{id}
				aria-invalid={ariaInvalid}
				{disabled}
				class={cn('w-auto min-w-44 justify-between', className)}
			>
				<span
					class={cn('min-w-0 flex-1 truncate text-left', selected == null && 'text-muted-foreground')}
				>
					{selected?.label ?? placeholder}
				</span>
				<ChevronsUpDownIcon class="size-4 shrink-0 opacity-50" aria-hidden="true" />
			</Button>
		{/snippet}
	</Popover.Trigger>
	<Popover.Content class="w-(--bits-popover-anchor-width) min-w-56 p-0" align="start">
		<Command.Root>
			<Command.Input placeholder={searchPlaceholder} />
			<Command.List>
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
								<span class="min-w-0 flex-1 truncate">{option.label}</span>
								{#if option.code}
									<span class="ml-auto font-mono text-xs text-muted-foreground">
										{option.code}
									</span>
								{/if}
							</Command.Item>
						{/each}
					</Command.Group>
				{/each}
			</Command.List>
		</Command.Root>
	</Popover.Content>
</Popover.Root>
