<script lang="ts">
	import ChevronLeft from '@lucide/svelte/icons/chevron-left';
	import ChevronRight from '@lucide/svelte/icons/chevron-right';
	import ChevronsLeft from '@lucide/svelte/icons/chevrons-left';
	import ChevronsRight from '@lucide/svelte/icons/chevrons-right';
	import { cn } from '#lib/utils.js';
	import * as Button from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import * as Select from '#lib/components/ui/select/index.js';
	import { offsetPageState } from './table-toolbar-helpers.js';

	// showingLabel and pageLabel are templates: {from}, {to} and {total}
	// are replaced in showingLabel; {page} and {pages} in pageLabel.
	let {
		pageIndex,
		pageSize,
		totalCount,
		pageSizeOptions = undefined,
		onPageChange,
		onPageSizeChange = undefined,
		showingLabel = 'Showing {from} to {to} of {total}',
		previousLabel = 'Previous',
		nextLabel = 'Next',
		firstLabel = 'First page',
		lastLabel = 'Last page',
		rowsPerPageLabel = 'Rows per page',
		pageLabel = 'Page {page} of {pages}',
		locale = undefined,
		paginationLabel = 'Pagination',
		showPageJump = false,
		pageJumpLabel = 'Go to page',
		class: className = '',
	}: {
		pageIndex: number;
		pageSize: number;
		totalCount: number;
		pageSizeOptions?: readonly number[] | undefined;
		onPageChange: (pageIndex: number) => void;
		onPageSizeChange?: ((pageSize: number) => void) | undefined;
		showingLabel?: string | undefined;
		previousLabel?: string | undefined;
		nextLabel?: string | undefined;
		firstLabel?: string | undefined;
		lastLabel?: string | undefined;
		rowsPerPageLabel?: string | undefined;
		pageLabel?: string | undefined;
		locale?: string | undefined;
		paginationLabel?: string | undefined;
		showPageJump?: boolean | undefined;
		pageJumpLabel?: string | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const pageSizeId = `${uid}-page-size`;
	const pageJumpId = `${uid}-page-jump`;

	const numberFormatter = $derived(new Intl.NumberFormat(locale));
	function formatCount(value: number): string {
		return numberFormatter.format(value);
	}

	const page = $derived(offsetPageState(totalCount, pageSize, pageIndex));
	const safePageSize = $derived(pageSize > 0 ? pageSize : 1);
	const pageCount = $derived(page.pageCount);
	const currentPage = $derived(page.currentPage);
	const fromRow = $derived(page.from);
	const toRow = $derived(page.to);

	const showingText = $derived(
		showingLabel
			.replaceAll('{from}', formatCount(fromRow))
			.replaceAll('{to}', formatCount(toRow))
			.replaceAll('{total}', formatCount(Math.max(0, totalCount))),
	);
	const pageText = $derived(
		pageLabel.replaceAll('{page}', formatCount(currentPage + 1)).replaceAll('{pages}', formatCount(pageCount)),
	);

	const sizeOptions = $derived.by(() => {
		const base = pageSizeOptions !== undefined && pageSizeOptions.length > 0 ? [...pageSizeOptions] : [10, 25, 50, 100];
		const withCurrent = base.includes(safePageSize) ? base : [...base, safePageSize];
		return [...new Set(withCurrent.filter((option) => Number.isFinite(option) && option > 0))].sort(
			(a, b) => a - b,
		);
	});

	function handlePageSizeChange(value: string): void {
		const next = Number.parseInt(value, 10);
		if (Number.isFinite(next) && next > 0) onPageSizeChange?.(next);
	}

	// A direct jump earns its place only on a long page list, where stepping
	// page by page stops being reasonable.
	const showJump = $derived(showPageJump && pageCount > 20);

	function applyPageJump(raw: string): void {
		const next = Number.parseInt(raw, 10);
		if (!Number.isFinite(next)) return;
		const clamped = Math.min(Math.max(next, 1), Math.max(pageCount, 1));
		onPageChange(clamped - 1);
	}
</script>

<nav
	aria-label={paginationLabel}
	class={cn('@container flex min-w-0 flex-wrap items-center justify-between gap-x-4 gap-y-2 text-xs', className)}
>
	<p role="status" aria-live="polite" class="min-w-0 text-xs text-muted-foreground tabular-nums">{showingText}</p>
	<div class="flex w-full min-w-0 flex-wrap items-center justify-end gap-2.5 @md:w-auto @md:gap-4">
		{#if onPageSizeChange !== undefined}
			<div class="flex min-w-0 items-center gap-2">
				<Label
					for={pageSizeId}
					title={rowsPerPageLabel}
					class="hidden @md:inline text-xs font-normal text-muted-foreground"
				>
					{rowsPerPageLabel}
				</Label>
				<Select.Root type="single" value={String(safePageSize)} onValueChange={handlePageSizeChange}>
					<Select.Trigger id={pageSizeId} size="sm" aria-label={rowsPerPageLabel} class="h-8 w-16 text-xs tabular-nums">
						<Select.Value />
					</Select.Trigger>
					<Select.Content>
						{#each sizeOptions as option (option)}
							<Select.Item value={String(option)} label={formatCount(option)} />
						{/each}
					</Select.Content>
				</Select.Root>
			</div>
		{/if}
		<span class="text-xs whitespace-nowrap text-muted-foreground tabular-nums">{pageText}</span>
		{#if showJump}
			<div class="flex items-center gap-1.5">
				<Label for={pageJumpId} class="text-xs font-normal text-muted-foreground">
					{pageJumpLabel}
				</Label>
				<Input
					id={pageJumpId}
					type="number"
					min={1}
					max={pageCount}
					placeholder={formatCount(currentPage + 1)}
					aria-label={pageJumpLabel}
					class="h-8 w-16 text-xs tabular-nums"
					onchange={(event) => applyPageJump(event.currentTarget.value)}
					onkeydown={(event) => {
						if (event.key === 'Enter') applyPageJump(event.currentTarget.value);
					}}
				/>
			</div>
		{/if}
		<div class="flex shrink-0 items-center gap-1">
			<Button.Root
				variant="outline"
				size="icon-sm"
				class="hidden @md:inline-flex"
				disabled={currentPage <= 0}
				aria-label={firstLabel}
				onclick={() => onPageChange(0)}
			>
				<ChevronsLeft class="size-3.5" aria-hidden="true" />
			</Button.Root>
			<Button.Root
				variant="outline"
				size="icon-sm"
				disabled={currentPage <= 0}
				aria-label={previousLabel}
				onclick={() => onPageChange(currentPage - 1)}
			>
				<ChevronLeft class="size-3.5" aria-hidden="true" />
			</Button.Root>
			<Button.Root
				variant="outline"
				size="icon-sm"
				disabled={currentPage >= pageCount - 1}
				aria-label={nextLabel}
				onclick={() => onPageChange(currentPage + 1)}
			>
				<ChevronRight class="size-3.5" aria-hidden="true" />
			</Button.Root>
			<Button.Root
				variant="outline"
				size="icon-sm"
				class="hidden @md:inline-flex"
				disabled={currentPage >= pageCount - 1}
				aria-label={lastLabel}
				onclick={() => onPageChange(pageCount - 1)}
			>
				<ChevronsRight class="size-3.5" aria-hidden="true" />
			</Button.Root>
		</div>
	</div>
</nav>
