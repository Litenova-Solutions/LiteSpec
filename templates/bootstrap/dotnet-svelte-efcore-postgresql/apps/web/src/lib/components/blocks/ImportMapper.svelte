<script lang="ts" module>
	import type { ImportDateFormat, ImportErrorCode, ImportMapping, TargetField } from './import-helpers.js';

	export type { ImportDateFormat, ImportErrorCode, ImportMapping, TargetField };

	/** The stage drawn: map chooses the column of each field; review shows the counts, the errors and the preview. */
	export type ImportMapperStage = 'map' | 'review';

	/** The state drawn. A ready mapper with no header or no row draws the empty state. */
	export type ImportMapperState = 'ready' | 'loading' | 'empty' | 'error';

	/** Every visible word of the mapper. The consumer supplies them localized; functions take the numbers and names they show. */
	export interface ImportMapperLabels {
		// Accessible name of the list of fields in the map stage.
		mappingCaption: string;
		// Visible label of each field, by target name.
		fieldLabel: Record<string, string>;
		// Visible word after the label of a required field.
		required: string;
		// The option of a required field with no column yet.
		choose: string;
		// The option of an optional field with no column.
		leaveUnmapped: string;
		// Caption of the sample column in the map stage, and the text drawn when a column has no value in the sample.
		sample: string;
		noValue: string;
		counts: {
			rows: (count: number) => string;
			valid: (count: number) => string;
			withErrors: (count: number) => string;
		};
		// Blocked notice of the review stage. The names are the labels of the required fields with no column.
		blocked: (names: readonly string[]) => string;
		errorsTitle: string;
		// One error line: the row number (from 1), the field label and the reason.
		errorLine: (row: number, field: string, reason: string) => string;
		moreErrors: (count: number) => string;
		// Reason by code, drawn in the error list and under an invalid preview cell.
		reasons: Record<ImportErrorCode, string>;
		// Accessible name of the preview table, the caption of its row column and the count of the rows it shows.
		preview: string;
		rowColumn: string;
		previewCount: (shown: number, total: number) => string;
		// Prefix of the reason under an invalid preview cell, such as Error.
		invalid: string;
		empty: { title: string; description: string };
		loading: string;
		error: { title: string; description: string };
	}
</script>

<script lang="ts">
	import { cn } from '#lib/utils.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { previewOf, unmappedRequiredOf, validateRows } from './import-helpers.js';

	let {
		headers,
		rows,
		targets,
		mapping = $bindable({}),
		stage,
		labels,
		currency = undefined,
		dateFormat = 'iso',
		maxPreviewRows,
		maxErrorsShown,
		state: requestedState = 'ready',
		onChange = undefined,
		onReadyChange = undefined,
		class: className = ''
	}: {
		// The header names of the file, in column order.
		headers: readonly string[];
		// The data rows of the file, each a list of cell texts in column order.
		rows: readonly (readonly string[])[];
		// The fields the import fills, in draw order.
		targets: readonly TargetField[];
		// The column of each target: a header index, or null for none.
		mapping?: ImportMapping;
		stage: ImportMapperStage;
		labels: ImportMapperLabels;
		// The ISO 4217 code of the money fields. Without one, money carries two decimals.
		currency?: string | undefined;
		// The order of a date that is not ISO. ISO is always read.
		dateFormat?: ImportDateFormat | undefined;
		maxPreviewRows: number;
		maxErrorsShown: number;
		state?: ImportMapperState | undefined;
		// Called with the new mapping after each change.
		onChange?: ((mapping: ImportMapping) => void) | undefined;
		// Called with true when every required field has a column, and false when one has none.
		onReadyChange?: ((ready: boolean) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const checkOptions = $derived({ currency, dateFormat });
	const isEmpty = $derived(headers.length === 0 || rows.length === 0);
	const shown = $derived<ImportMapperState>(requestedState === 'ready' && isEmpty ? 'empty' : requestedState);
	const errors = $derived(validateRows(rows, mapping, targets, checkOptions));
	const errorAt = $derived(new Map(errors.map((error) => [`${error.rowIndex}|${error.field}`, error.code])));
	const withErrors = $derived(new Set(errors.map((error) => error.rowIndex)).size);
	const unmapped = $derived(unmappedRequiredOf(targets, mapping));
	const canReview = $derived(unmapped.length === 0);
	const preview = $derived(previewOf(rows, mapping, targets, maxPreviewRows, checkOptions));
	const shownErrors = $derived(errors.slice(0, maxErrorsShown));
	const fieldIndex = $derived(new Map(targets.map((target, index) => [target.name, index])));

	$effect(() => {
		onReadyChange?.(canReview);
	});

	function labelOf(name: string): string {
		return labels.fieldLabel[name] ?? name;
	}

	function cellId(rowIndex: number, name: string): string {
		return `${uid}-cell-${rowIndex}-${fieldIndex.get(name) ?? 0}`;
	}

	// The sample of a column: the first three cell texts that hold a value.
	function sampleOf(column: number | null | undefined): string {
		if (column === null || column === undefined) return '';
		return rows
			.slice(0, 3)
			.map((row) => (row[column] ?? '').trim())
			.filter((text) => text !== '')
			.join(', ');
	}

	// A column holds one field: a column chosen here is taken from the field that held it.
	function setColumn(target: TargetField, value: string): void {
		const column = value === '' ? null : Number(value);
		const next: ImportMapping = { ...mapping, [target.name]: column };
		if (column !== null) {
			for (const other of targets) {
				if (other.name !== target.name && next[other.name] === column) next[other.name] = null;
			}
		}
		mapping = next;
		onChange?.(mapping);
	}
</script>

{#snippet statusBlock(title: string, description: string)}
	<div class="grid gap-1 px-4 py-8 text-center">
		<p class="font-medium">{title}</p>
		<p class="text-sm text-muted-foreground">{description}</p>
	</div>
{/snippet}

<div class={cn('@container grid min-w-0 gap-4', className)} data-stage={stage} data-state={shown}>
	{#if shown === 'loading'}
		<div class="grid gap-3" aria-busy="true">
			<p class="text-sm text-muted-foreground">{labels.loading}</p>
			<Skeleton class="h-6 w-full" />
			<Skeleton class="h-6 w-full" />
			<Skeleton class="h-6 w-2/3" />
		</div>
	{:else if shown === 'error'}
		{@render statusBlock(labels.error.title, labels.error.description)}
	{:else if shown === 'empty'}
		{@render statusBlock(labels.empty.title, labels.empty.description)}
	{:else if stage === 'map'}
		<ul class="divide-y rounded-lg border" aria-label={labels.mappingCaption}>
			{#each targets as target (target.name)}
				{@const column = mapping[target.name]}
				<li class="grid gap-2 px-3 py-3 @md:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)] @md:items-center">
					<div class="min-w-0">
						<label for={`${uid}-map-${target.name}`} class="font-medium break-words">{labelOf(target.name)}</label>
						{#if target.required}
							<span class="ms-2 text-sm text-muted-foreground">{labels.required}</span>
						{/if}
					</div>
					<NativeSelect.Root
						id={`${uid}-map-${target.name}`}
						class="h-11 w-full @md:h-8"
						value={column === null || column === undefined ? '' : String(column)}
						onchange={(event) => setColumn(target, event.currentTarget.value)}
					>
						<NativeSelect.Option value="">{target.required ? labels.choose : labels.leaveUnmapped}</NativeSelect.Option>
						{#each headers as header, index (index)}
							<NativeSelect.Option value={String(index)}>{header}</NativeSelect.Option>
						{/each}
					</NativeSelect.Root>
					<p class="min-w-0 text-sm break-words text-muted-foreground">
						<span class="me-1">{labels.sample}:</span>{sampleOf(column) === '' ? labels.noValue : sampleOf(column)}
					</p>
				</li>
			{/each}
		</ul>
	{:else}
		<div class="grid gap-2 text-sm" data-slot="import-counts">
			<p>{labels.counts.rows(rows.length)}</p>
			<p>{labels.counts.valid(rows.length - withErrors)}</p>
			<p>{labels.counts.withErrors(withErrors)}</p>
		</div>

		{#if !canReview}
			<p class="rounded-lg border px-3 py-2 text-sm font-medium">
				{labels.blocked(unmapped.map((name) => labelOf(name)))}
			</p>
		{/if}

		{#if errors.length > 0}
			<section class="grid gap-2" aria-labelledby={`${uid}-errors`}>
				<h3 id={`${uid}-errors`} class="text-sm font-semibold">{labels.errorsTitle}</h3>
				<ul class="grid list-disc gap-1 ps-5 text-sm">
					{#each shownErrors as error, index (index)}
						{@const reason = labels.reasons[error.code]}
						{@const text = labels.errorLine(error.rowIndex + 1, labelOf(error.field), reason)}
						<li class="break-words">
							{#if error.rowIndex < maxPreviewRows}
								<a class="underline underline-offset-4" href={`#${cellId(error.rowIndex, error.field)}`}>{text}</a>
							{:else}
								{text}
							{/if}
						</li>
					{/each}
				</ul>
				{#if errors.length > shownErrors.length}
					<p class="text-sm text-muted-foreground">{labels.moreErrors(errors.length - shownErrors.length)}</p>
				{/if}
			</section>
		{/if}

		<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
		<div
			role="region"
			tabindex="0"
			aria-label={labels.preview}
			class="relative min-w-0 overflow-x-auto overflow-y-hidden rounded-lg border focus-visible:ring-3 focus-visible:ring-ring/50 outline-none"
		>
			<table class="w-full border-collapse text-sm @2xl:min-w-max">
				<thead>
					<tr>
						<th scope="col" class="border-b px-2 py-1.5 text-start font-medium text-muted-foreground">{labels.rowColumn}</th>
						{#each targets as target (target.name)}
							<th scope="col" class="border-b px-2 py-1.5 text-start font-medium text-muted-foreground">{labelOf(target.name)}</th>
						{/each}
					</tr>
				</thead>
				<tbody>
					{#each preview as previewRow (previewRow.rowIndex)}
						<tr class="align-top">
							<th scope="row" class="border-b px-2 py-1.5 text-start font-normal text-muted-foreground tabular-nums">{previewRow.rowIndex + 1}</th>
							{#each targets as target (target.name)}
								{@const code = errorAt.get(`${previewRow.rowIndex}|${target.name}`)}
								<td id={cellId(previewRow.rowIndex, target.name)} class="border-b px-2 py-1.5 break-words">
									{#if mapping[target.name] === null || mapping[target.name] === undefined}
										{labels.noValue}
									{:else}
										{previewRow.values[target.name] === '' ? labels.noValue : previewRow.values[target.name]}
									{/if}
									{#if code !== undefined}
										<span class="block text-xs font-medium">{labels.invalid}: {labels.reasons[code]}</span>
									{/if}
								</td>
							{/each}
						</tr>
					{/each}
				</tbody>
			</table>
		</div>
		<p class="text-sm text-muted-foreground" data-slot="import-preview-count">
			{labels.previewCount(preview.length, rows.length)}
		</p>
	{/if}
</div>
