<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { DateTimeFieldConfig, FormEntryFormats, FormFieldLineItems, FormFieldUpload, FormFieldsLabels } from './FormFields.svelte';
	import type { Snippet } from 'svelte';
	import type { UnsavedChangesLabels } from './UnsavedChangesGuard.svelte';
	import type { FormField, FormValue, FormValues, TemplateCommand, TemplateState } from './template-helpers.js';

	// The sentence a refused save or switch shows. It sits beside the field it names, or above the fields when it names none.
	export interface SettingsRefusal {
		field?: string;
		text: string;
	}

	// One section is one command the settings screen offers, in record order.
	export interface SettingsSection {
		// The use case id of the command. It names the section, its Save button and its values.
		command: string;
		// The fields the section draws. A section with no fields draws only its body.
		fields?: readonly FormField[];
		// True when Save sends every field, booleans included. Otherwise a boolean applies at once through a switch.
		saveAll?: boolean;
		// True when the section's own body owns its triggers or dialogs, so the template omits the Save button.
		hideSave?: boolean;
	}

	// What a section body receives: the section it is drawn in, whether it is busy, and a way to mark the section changed.
	export interface SectionBodyContext {
		sectionId: string;
		// True while the section saves or a switch applies. The body disables its controls.
		disabled: boolean;
		saving: boolean;
		// Makes the section count as changed, so its Save enables and the unsaved-changes guard asks before a leave.
		markChanged: () => void;
	}

	// The part of a settings screen contract the template reads. The generated contract carries more fields.
	export interface SettingsContract {
		settings: {
			sections: readonly SettingsSection[];
		};
		states: readonly TemplateState[];
	}

	export interface SettingsSectionLabels {
		title: string;
		description?: string;
		save: string;
		saving: string;
		saved: string;
		// Shown while a switch of the section applies.
		applying: string;
		// Text of the Discard button. It draws only while the section is changed, and only when given.
		discard?: string;
	}

	export interface SettingsPageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		back?: string;
		// The accessible name of the section rail.
		railLabel: string;
		// Keyed by section id, which is the use case id of the section's command.
		sections: Record<string, SettingsSectionLabels>;
		// Keyed by field name. A nested field is keyed by its path, such as address.city.
		fields: FormFieldsLabels;
		moneyParts?: { amount: string; currency: string };
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		leave: UnsavedChangesLabels;
		states: Partial<Record<TemplateState, { title: string; description?: string }>>;
	}
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import FormFields from './FormFields.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Section from './Section.svelte';
	import UnsavedChangesGuard from './UnsavedChangesGuard.svelte';
	import {
		settingsChangedIds,
		settingsHasSave,
		settingsSectionAnchorOf
	} from './layout-flow-helpers.js';
	import { labelFor, lineValidationsOf, payloadOf, readForcedState, routeBoundNamesOf, validationErrorsOf } from './template-helpers.js';

	let {
		contract,
		entryFormats,
		labels,
		values = $bindable({}),
		errors = {},
		refusals = {},
		state: stateProp = 'ready',
		commands = [],
		options = {},
		uploads = {},
		lineItems = {},
		dateTimes = {},
		backHref = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		sectionBody = undefined,
		onSave,
		onChange,
		onDiscard = undefined,
		class: className = ''
	}: {
		contract: SettingsContract;
		entryFormats: FormEntryFormats;
		labels: SettingsPageLabels;
		// Each section's draft, by section id. A field is keyed by its name.
		values?: Record<string, FormValues>;
		// Messages from the route, by section id and then field name.
		errors?: Record<string, Record<string, string>>;
		// The refusal of a section, by section id. The route sets it before onSave or onChange returns; it sits beside the field it names.
		refusals?: Record<string, SettingsRefusal>;
		state?: TemplateState | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		// The upload of each file field, and the line configuration of each list, by field name.
		uploads?: Record<string, FormFieldUpload> | undefined;
		lineItems?: Record<string, FormFieldLineItems> | undefined;
		dateTimes?: Record<string, DateTimeFieldConfig> | undefined;
		backHref?: string | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		// Route-owned content of each section, drawn after its fields. It receives the section id, so the route draws its own content for one section.
		// When a body is given, every section draws Save unless hideSave is true, because the body may change any section.
		sectionBody?: Snippet<[SectionBodyContext]> | undefined;
		// Saves one section's draft. The route must not throw: it reports a refusal through refusals.
		onSave: (sectionId: string, values: FormValues) => void | Promise<void>;
		// Applies one boolean of a section that does not save all at once. A rejected change reverts the switch.
		onChange: (sectionId: string, name: string, value: FormValue) => void | Promise<void>;
		// Runs after Discard resets a section's draft to its saved value. The route resets the state its body holds.
		onDiscard?: ((sectionId: string) => void) | undefined;
		class?: string | undefined;
	} = $props();

	// A section as the page draws it: a section with no fields in the contract has an empty list.
	type DrawnSection = SettingsSection & { fields: readonly FormField[] };
	const sections = $derived<DrawnSection[]>(contract.settings.sections.map((section) => ({ ...section, fields: section.fields ?? [] })));

	function copyOf(id: string): SettingsSectionLabels {
		const copy = labels.sections[id];
		if (copy === undefined) throw new Error(`SettingsPage has no labels for the section ${id}.`);
		return copy;
	}

	// The draft each section was first drawn with, or as its last save or switch left it.
	function savedDraftsOf(source: Record<string, FormValues>): Record<string, FormValues> {
		return Object.fromEntries(
			sections.map((section) => [section.command, $state.snapshot(source[section.command] ?? {}) as FormValues])
		);
	}

	let saved = $state<Record<string, FormValues>>(untrack(() => savedDraftsOf(values)));
	// A route-bound field takes no part in the unsaved-changes comparison, so both drafts drop it first.
	function withoutRouteBound(drafts: Readonly<Record<string, FormValues>>): Record<string, FormValues> {
		return Object.fromEntries(
			sections.map((section) => {
				const bound = routeBoundNamesOf(section.fields);
				const draft = Object.entries(drafts[section.command] ?? {}).filter(([name]) => !bound.includes(name));
				return [section.command, Object.fromEntries(draft)];
			})
		);
	}
	// The sections a body marked changed, until their save or discard.
	let bodyChanged = $state<Record<string, boolean>>({});
	// The sections whose draft differs from its saved value, or that a body marked changed. The guard asks only while one is changed.
	const changedIds = $derived.by(() => {
		const fieldChanged = settingsChangedIds(sections, withoutRouteBound(saved), withoutRouteBound(values));
		return sections.map((section) => section.command).filter((id) => fieldChanged.includes(id) || bodyChanged[id] === true);
	});
	const dirty = $derived(changedIds.length > 0);

	// A section always has a draft to bind its fields to.
	$effect.pre(() => {
		for (const section of sections) {
			if (values[section.command] === undefined) values[section.command] = {};
		}
	});

	const drawable = $derived<readonly TemplateState[]>(
		(['ready', 'loading', 'submitting', 'refused', 'error', 'forbidden'] as const).filter(
			(token) => token === 'ready' || contract.states.includes(token)
		)
	);
	let forced = $state<TemplateState | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<TemplateState>(forced ?? stateProp);
	const frameState = $derived<PageFrameState>(
		shown === 'forbidden' || shown === 'signedOut' || shown === 'noBusiness' ? shown : 'ready',
	);
	const guardCopy = $derived(
		shown === 'signedOut'
			? labels.states.signedOut
			: shown === 'noBusiness'
				? labels.states.noBusiness
				: labels.states.forbidden,
	);

	// Each section saves on its own: its own save, its own busy state and its own messages.
	let busy = $state<Record<string, boolean>>({});
	let applying = $state<Record<string, boolean>>({});
	let saveDone = $state<Record<string, boolean>>({});
	let localErrors = $state<Record<string, Record<string, string>>>({});

	function busyOf(id: string): boolean {
		return busy[id] === true || shown === 'submitting';
	}

	const requiredText = $derived(labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`));
	const invalidText = $derived(labels.invalid ?? ((label: string) => `${label} is not valid`));

	function labelOf(name: string): string {
		return labelFor(name, labels.fields[name]?.label);
	}

	// The messages a section's fields show: the route's, the template's, and then the refusal, which wins.
	function messagesOf(id: string): Record<string, string> {
		const refusal = refusals[id];
		return {
			...(errors[id] ?? {}),
			...(localErrors[id] ?? {}),
			...(refusal?.field === undefined ? {} : { [refusal.field]: refusal.text })
		};
	}

	function statusOf(id: string, changed: boolean): string {
		const copy = copyOf(id);
		if (busyOf(id)) return copy.saving;
		if (applying[id] === true) return copy.applying;
		return saveDone[id] === true && !changed ? copy.saved : '';
	}

	async function save(section: DrawnSection): Promise<void> {
		const id = section.command;
		if (busyOf(id)) return;
		const problems = validationErrorsOf(section.fields, values[id] ?? {}, labelOf, {
			required: requiredText,
			invalid: invalidText,
			lines: lineValidationsOf(lineItems)
		});
		localErrors = { ...localErrors, [id]: problems };
		if (Object.keys(problems).length > 0) return;
		busy = { ...busy, [id]: true };
		saveDone = { ...saveDone, [id]: false };
		try {
			await onSave(id, payloadOf($state.snapshot(values[id] ?? {}) as FormValues));
			// A refused draft stays changed, so the route's refusal is read after the save returns.
			if (refusals[id] === undefined) {
				saved = { ...saved, [id]: $state.snapshot(values[id] ?? {}) as FormValues };
				bodyChanged = { ...bodyChanged, [id]: false };
				saveDone = { ...saveDone, [id]: true };
			}
		} finally {
			busy = { ...busy, [id]: false };
		}
	}

	function markBodyChanged(id: string): void {
		bodyChanged = { ...bodyChanged, [id]: true };
	}

	// Resets a section's fields to the saved draft, clears its messages and its body mark, then lets the route reset its body.
	async function discard(id: string): Promise<void> {
		if (busyOf(id)) return;
		values[id] = $state.snapshot(saved[id] ?? {}) as FormValues;
		localErrors = { ...localErrors, [id]: {} };
		bodyChanged = { ...bodyChanged, [id]: false };
		await onDiscard?.(id);
	}

	// A boolean of a section that does not save all at once applies when it changes.
	$effect(() => {
		for (const section of sections) {
			if (section.saveAll === true) continue;
			const id = section.command;
			for (const field of section.fields) {
				if (field.kind !== 'boolean') continue;
				const value = values[id]?.[field.name];
				if (typeof value !== 'boolean' || value === saved[id]?.[field.name] || applying[id] === true) continue;
				untrack(() => void applySwitch(id, field.name, value));
			}
		}
	});

	async function applySwitch(id: string, name: string, value: boolean): Promise<void> {
		applying = { ...applying, [id]: true };
		try {
			await onChange(id, name, value);
			saved = { ...saved, [id]: { ...saved[id], [name]: value } };
		} catch {
			// The route reports why through refusals; the switch goes back to the value it had.
			values[id] = { ...values[id], [name]: saved[id]?.[name] ?? false };
		} finally {
			applying = { ...applying, [id]: false };
		}
	}

	let unsaved = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);

	/**
	 * Runs proceed when no section is changed. Otherwise asks the user to stay or leave, and runs proceed only on leave.
	 * @param proceed the navigation the route wants to make.
	 */
	export function guard(proceed: () => void): void {
		unsaved?.guard(proceed);
	}

	/**
	 * Takes a section's draft as saved, so the guard and the unload warning stop until it changes again.
	 * @param sectionId the use case id of the section's command.
	 */
	export function markSaved(sectionId: string): void {
		saved = { ...saved, [sectionId]: $state.snapshot(values[sectionId] ?? {}) as FormValues };
		bodyChanged = { ...bodyChanged, [sectionId]: false };
	}

	const errorCopy = $derived(labels.states.error);
	const railItemClass =
		'inline-flex h-11 shrink-0 items-center rounded-md px-3 text-sm font-medium whitespace-nowrap text-muted-foreground transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none @2xl:h-auto @2xl:w-full @2xl:min-w-0 @2xl:rounded-lg @2xl:px-3 @2xl:py-2 @2xl:text-start @2xl:whitespace-normal [overflow-wrap:anywhere]';
</script>

{#snippet settingsSection(section: DrawnSection)}
	{@const id = section.command}
	{@const copy = copyOf(id)}
	{@const anchor = settingsSectionAnchorOf(id)}
	{@const changed = changedIds.includes(id)}
	{@const refusal = refusals[id]}
	{@const hasSave = section.hideSave !== true && (settingsHasSave(section) || sectionBody !== undefined)}
	{@const sectionStatus = statusOf(id, changed)}
	{@const formId = `${anchor}-form`}
	<div id={anchor} class="scroll-mt-20">
		<Section title={copy.title} description={copy.description}>
			<div class="flex min-w-0 flex-col gap-group">
				{#if refusal !== undefined && refusal.field === undefined}
					<Alert.Root variant="destructive">
						<Alert.Description>{refusal.text}</Alert.Description>
					</Alert.Root>
				{/if}
				<!-- The body sits outside the form, so its buttons never submit the section. The Save button reaches the form by its id. -->
				<form
					id={formId}
					class={cn('flex min-w-0 flex-col gap-group', section.fields.length === 0 && 'hidden')}
					onsubmit={(event) => {
						event.preventDefault();
						void save(section);
					}}
					novalidate
				>
					<FormFields
						fields={section.fields}
						bind:values={values[id]}
						errors={messagesOf(id)}
						labels={labels.fields}
						options={options}
						{uploads}
						{lineItems}
						{dateTimes}
						{entryFormats}
						moneyParts={labels.moneyParts}
						disabled={busyOf(id) || applying[id] === true}
						booleanControl={section.saveAll === true ? 'checkbox' : 'switch'}
						idPrefix={`${anchor}-`}
					/>
				</form>
				{#if sectionBody !== undefined}
					<div class="flex min-w-0 flex-col gap-group">
						{@render sectionBody({
							sectionId: id,
							disabled: busyOf(id) || applying[id] === true,
							saving: busyOf(id),
							markChanged: () => markBodyChanged(id)
						})}
					</div>
				{/if}
				{#if hasSave || (changed && copy.discard !== undefined) || sectionStatus !== ''}
					<div class="flex flex-wrap items-center gap-3">
						{#if hasSave}
							<Button
								type="submit"
								form={formId}
								variant={changed ? 'default' : 'outline'}
								disabled={!changed || busyOf(id) || applying[id] === true}
								aria-busy={busyOf(id) || undefined}
								data-command={id}
							>
								{busyOf(id) ? copy.saving : copy.save}
							</Button>
						{/if}
						{#if changed && copy.discard !== undefined}
							<Button type="button" variant="ghost" disabled={busyOf(id) || applying[id] === true} onclick={() => void discard(id)} data-discard={id}>
								{copy.discard}
							</Button>
						{/if}
						<p role="status" class="min-w-0 text-sm text-muted-foreground">{sectionStatus}</p>
					</div>
				{/if}
			</div>
		</Section>
	</div>
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		documentTitle={labels.documentTitle}
		description={labels.description}
		{backHref}
		backLabel={labels.back ?? 'Back'}
		state={frameState}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref}
		guardActionLabel={guardActionLabel}
	>
		{#snippet actions()}
			{#each commands as command (command.id)}
				<Button
					variant={command.primary ? 'default' : 'outline'}
					href={command.href}
					type={command.href === undefined ? 'button' : undefined}
					onclick={command.onclick}
					disabled={command.disabled}
					data-command={command.id}>{command.label}</Button
				>
			{/each}
		{/snippet}

		{#if shown === 'error' && errorCopy !== undefined}
			<div class="mb-6 w-full max-w-3xl min-w-0">
				<Alert.Root variant="destructive">
					<Alert.Title>{errorCopy.title}</Alert.Title>
					{#if errorCopy.description !== undefined}
						<Alert.Description>{errorCopy.description}</Alert.Description>
					{/if}
				</Alert.Root>
			</div>
		{/if}

		<div class="grid items-start gap-section @2xl:grid-cols-[13rem_minmax(0,1fr)]">
			<nav data-region="section-rail" aria-label={labels.railLabel} class="min-w-0 @2xl:sticky @2xl:top-16">
				<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
				<div
					class="overflow-x-auto overflow-y-hidden pb-1 @2xl:overflow-visible @2xl:pb-0"
					role="region"
					aria-label={labels.railLabel}
					tabindex="0"
				>
					<ul class="flex gap-1 @2xl:flex-col">
						{#each sections as section (section.command)}
							<li class="shrink-0 @2xl:w-full">
								<a href={`#${settingsSectionAnchorOf(section.command)}`} class={railItemClass}
									>{copyOf(section.command).title}</a
								>
							</li>
						{/each}
					</ul>
				</div>
			</nav>

			<div data-region="sections" class="flex max-w-3xl min-w-0 flex-col gap-section">
				{#if shown === 'loading'}
					{#each sections as section (section.command)}
						<div class="flex flex-col gap-group" aria-busy="true">
							<Skeleton class="h-6 w-48" />
							<Skeleton class="h-10 w-full" />
							<Skeleton class="h-10 w-2/3" />
						</div>
					{/each}
				{:else}
					{#each sections as section (section.command)}
						{@render settingsSection(section)}
					{/each}
				{/if}
			</div>
		</div>
	</PageFrame>

	<UnsavedChangesGuard bind:this={unsaved} {dirty} labels={labels.leave} />
</div>
