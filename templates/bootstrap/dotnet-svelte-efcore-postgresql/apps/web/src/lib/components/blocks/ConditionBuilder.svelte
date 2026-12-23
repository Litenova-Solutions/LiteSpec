<script lang="ts" module>
	import type { Snippet } from 'svelte';
	import type { ConditionField, ConditionGroup, ConditionMatch } from './condition-helpers.js';

	export type { ConditionField, ConditionGroup, ConditionMatch };

	// Words the item draws. The consumer supplies them localized; the functions take the count, the title or the sentence part.
	export type ConditionBuilderLabels = {
		// The legend of each group reads: matchBefore, the match select, matchAfter.
		matchBefore: string;
		matchAfter: string;
		matchAll: string;
		matchAny: string;
		// Accessible name of the match select.
		matchSelect: string;
		// Accessible names of the field, operator and value controls of a condition.
		field: string;
		operator: string;
		value: string;
		// Accessible names of the two values of a between test.
		from: string;
		to: string;
		// Placeholder option of a choice field.
		choose: string;
		// Text of each operator by its id, such as "is greater than".
		operators: Record<string, string>;
		// Joins the values of a test and the conditions of a group in the sentence.
		and: string;
		or: string;
		// Drawn in the sentence for a value that is not set.
		blank: string;
		// Drawn in the sentence for a group with no conditions.
		nothing: string;
		// Wraps the joined sentences of a group by its match.
		group: Record<ConditionMatch, (items: string) => string>;
		// Drawn in a group with no conditions yet.
		emptyGroup: string;
		addCondition: string;
		addGroup: string;
		// Reasons drawn beside Add when it is unavailable.
		depthLimit: (max: number) => string;
		conditionLimit: (max: number) => string;
		// Title of a group by its number in reading order, such as "Group 2". Titles name the buttons of a node.
		groupTitle: (position: number) => string;
		// Title of a condition whose field is not chosen yet.
		untitled: string;
		remove: (title: string) => string;
		moveUp: (title: string) => string;
		moveDown: (title: string) => string;
		// Announced and drawn after a removal, with the Undo action.
		removed: (title: string) => string;
		undo: string;
		// Drawn when some conditions have no value yet.
		incomplete: (count: number) => string;
	};
</script>

<script lang="ts">
	import { tick } from 'svelte';
	import XIcon from '@lucide/svelte/icons/x';
	import ChevronUpIcon from '@lucide/svelte/icons/chevron-up';
	import ChevronDownIcon from '@lucide/svelte/icons/chevron-down';
	import { Button } from '#lib/components/ui/button/index.js';
	import * as Checkbox from '#lib/components/ui/checkbox/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { cn } from '#lib/utils.js';
	import DateInput from './DateInput.svelte';
	import {
		addCondition,
		addGroup,
		conditionCount,
		conditionFor,
		describeRule,
		depthOf,
		findNode,
		groupsOf,
		incompleteConditions,
		insertNode,
		isGroup,
		moveNode,
		operatorsOf,
		positionOf,
		removeNode,
		setMatch,
		updateCondition,
		valueForOperator,
		valueShapeOf,
		type Condition,
		type RuleWords
	} from './condition-helpers.js';

	type Removed = { node: Condition | ConditionGroup; parentId: string; index: number; title: string };

	let {
		value = $bindable({ id: 'root', match: 'all', children: [] }),
		fields,
		labels,
		maxDepth = 3,
		maxConditions = 20,
		errors = {},
		disabled = false,
		onChange,
		summary,
		class: className
	}: {
		// The rule. The root group is always drawn; its id keys its focus and must be unique in the rule.
		value?: ConditionGroup;
		// The fields a condition can test, in the order the field select draws them.
		fields: readonly ConditionField[];
		labels: ConditionBuilderLabels;
		// The deepest a group may sit. The root is depth 1.
		maxDepth?: number | undefined;
		// The most conditions the rule may hold, at every depth.
		maxConditions?: number | undefined;
		// A message by node id (a condition or a group), drawn under the node.
		errors?: Record<string, string> | undefined;
		disabled?: boolean | undefined;
		// Called with the new rule after each change.
		onChange?: ((rule: ConditionGroup) => void) | undefined;
		// Replaces the default sentence of the rule in its polite region.
		summary?: Snippet<[string]> | undefined;
		class?: string | undefined;
	} = $props();

	const baseId = $props.id();
	let container = $state<HTMLElement | null>(null);
	let pending = $state<Removed | null>(null);
	let seq = 0;
	// The id the last Add gave the node it made, so focus can move to it after the change.
	let lastId = '';

	function newId(): string {
		seq += 1;
		lastId = `${baseId}-${seq}`;
		return lastId;
	}

	const words = $derived<RuleWords>({
		operator: (operator) => labels.operators[operator] ?? operator,
		and: labels.and,
		or: labels.or,
		blank: labels.blank,
		nothing: labels.nothing,
		group: labels.group
	});
	const sentence = $derived(describeRule(value, words));
	const incompleteCount = $derived(incompleteConditions(value, fields).length);
	const conditionsFull = $derived(conditionCount(value) >= maxConditions);

	function commit(next: ConditionGroup): void {
		if (next === value) return;
		value = next;
		onChange?.(next);
	}

	function fieldOf(name: string): ConditionField | undefined {
		return fields.find((field) => field.name === name);
	}

	function groupTitleOf(groupId: string): string {
		return labels.groupTitle(groupsOf(value).findIndex((group) => group.id === groupId) + 1);
	}

	function titleOf(node: Condition | ConditionGroup): string {
		return isGroup(node) ? groupTitleOf(node.id) : node.field === '' ? labels.untitled : node.field;
	}

	// Moves focus to the first control of a node, or the first control named by the node's id, once the change has drawn.
	async function focusNode(id: string): Promise<void> {
		await tick();
		const node = container?.querySelector<HTMLElement>(`[data-node-id="${CSS.escape(id)}"]`);
		node?.querySelector<HTMLElement>('select, input, button')?.focus();
	}

	async function focusAddCondition(groupId: string): Promise<void> {
		await tick();
		const buttons = container?.querySelectorAll<HTMLElement>('[data-add-condition]') ?? [];
		for (const button of buttons) {
			if (button.dataset.addCondition === groupId) button.focus();
		}
	}

	function addConditionTo(groupId: string): void {
		const field = fields[0];
		if (field === undefined) return;
		pending = null;
		const next = addCondition(value, groupId, field, { newId, maxConditions });
		if (next === value) return;
		commit(next);
		void focusNode(lastId);
	}

	function addGroupTo(groupId: string): void {
		pending = null;
		const next = addGroup(value, groupId, { newId, maxDepth });
		if (next === value) return;
		commit(next);
		void focusNode(lastId);
	}

	function remove(id: string): void {
		const node = findNode(value, id);
		const position = positionOf(value, id);
		if (node === undefined || position === undefined) return;
		pending = { node, parentId: position.parentId, index: position.index, title: titleOf(node) };
		commit(removeNode(value, id));
		void focusAddCondition(position.parentId);
	}

	function undo(): void {
		if (pending === null) return;
		const { node, parentId, index } = pending;
		pending = null;
		commit(insertNode(value, parentId, index, node));
		void focusNode(node.id);
	}

	function move(id: string, delta: number): void {
		const position = positionOf(value, id);
		if (position === undefined) return;
		pending = null;
		commit(moveNode(value, id, position.parentId, position.index + delta));
		void focusNode(id);
	}

	// Whether a node can move one place in its group: the target place must exist.
	function canMove(id: string, delta: number): boolean {
		const position = positionOf(value, id);
		if (position === undefined) return false;
		const parent = findNode(value, position.parentId);
		if (parent === undefined || !isGroup(parent)) return false;
		const target = position.index + delta;
		return target >= 0 && target < parent.children.length;
	}

	function updateNode(id: string, patch: Partial<Pick<Condition, 'field' | 'operator' | 'value'>>): void {
		pending = null;
		commit(updateCondition(value, id, patch));
	}

	function chooseField(condition: Condition, name: string): void {
		const field = fieldOf(name);
		if (field === undefined) return;
		const fresh = conditionFor(field, condition.id);
		updateNode(condition.id, { field: fresh.field, operator: fresh.operator, value: fresh.value });
	}

	function chooseOperator(condition: Condition, operator: string): void {
		updateNode(condition.id, { operator, value: valueForOperator(condition.value, operator) });
	}

	function setPart(condition: Condition, index: number, text: string): void {
		const current = Array.isArray(condition.value) ? condition.value : ['', ''];
		updateNode(condition.id, { value: current.map((part, position) => (position === index ? text : part)) });
	}

	function toggleChoice(condition: Condition, choice: string, checked: boolean): void {
		const current = Array.isArray(condition.value) ? condition.value : [];
		const next = checked ? [...current.filter((item) => item !== choice), choice] : current.filter((item) => item !== choice);
		updateNode(condition.id, { value: next });
	}

	function reasonId(id: string): string {
		return `${baseId}-reason-${id}`;
	}

	function errorId(id: string): string {
		return `${baseId}-error-${id}`;
	}
</script>

{#snippet conditionRow(condition: Condition)}
	{@const field = fieldOf(condition.field)}
	{@const title = titleOf(condition)}
	{@const message = errors[condition.id]}
	{@const shape = valueShapeOf(condition.operator)}
	{@const kind = field?.kind ?? 'text'}
	<div data-node-id={condition.id} class="flex min-w-0 flex-col gap-tight @md:flex-row @md:flex-wrap @md:items-start">
		<NativeSelect.Root
			class="min-w-0 @md:w-44"
			{disabled}
			value={condition.field}
			aria-label={labels.field}
			aria-invalid={message !== undefined}
			aria-describedby={message !== undefined ? errorId(condition.id) : undefined}
			onchange={(event) => chooseField(condition, event.currentTarget.value)}
		>
			{#if field === undefined}
				<NativeSelect.Option value={condition.field}>{title}</NativeSelect.Option>
			{/if}
			{#each fields as option (option.name)}
				<NativeSelect.Option value={option.name}>{option.name}</NativeSelect.Option>
			{/each}
		</NativeSelect.Root>
		<NativeSelect.Root
			class="min-w-0 @md:w-44"
			{disabled}
			value={condition.operator}
			aria-label={labels.operator}
			onchange={(event) => chooseOperator(condition, event.currentTarget.value)}
		>
			{#each operatorsOf(kind) as operator (operator)}
				<NativeSelect.Option value={operator}>{labels.operators[operator] ?? operator}</NativeSelect.Option>
			{/each}
		</NativeSelect.Root>
		<div class="flex min-w-0 flex-1 flex-col gap-tight @md:flex-row">
			{#if shape === 'single' && kind === 'choice'}
				<NativeSelect.Root
					class="min-w-0 flex-1"
					{disabled}
					value={typeof condition.value === 'string' ? condition.value : ''}
					aria-label={labels.value}
					aria-invalid={message !== undefined}
					aria-describedby={message !== undefined ? errorId(condition.id) : undefined}
					onchange={(event) => updateNode(condition.id, { value: event.currentTarget.value })}
				>
					<NativeSelect.Option value="">{labels.choose}</NativeSelect.Option>
					{#each field?.choices ?? [] as choice (choice)}
						<NativeSelect.Option value={choice}>{choice}</NativeSelect.Option>
					{/each}
				</NativeSelect.Root>
			{:else if shape === 'list'}
				<fieldset class="flex min-w-0 flex-1 flex-wrap gap-x-4 gap-y-tight">
					<legend class="sr-only">{labels.value}</legend>
					{#each field?.choices ?? [] as choice, index (choice)}
						{@const checkId = `${baseId}-choice-${condition.id}-${index}`}
						<div class="flex items-center gap-2">
							<Checkbox.Root
								id={checkId}
								{disabled}
								checked={Array.isArray(condition.value) && condition.value.includes(choice)}
								onCheckedChange={(checked) => toggleChoice(condition, choice, checked === true)}
							/>
							<Label for={checkId} class="flex min-h-11 min-w-11 flex-1 items-center font-normal @md:min-h-8">{choice}</Label>
						</div>
					{/each}
				</fieldset>
			{:else if shape === 'pair'}
				{@const pair = Array.isArray(condition.value) ? condition.value : ['', '']}
				{#each [0, 1] as part (part)}
					{#if kind === 'date'}
						<DateInput
							class="min-w-0 flex-1"
							ariaLabel={part === 0 ? labels.from : labels.to}
							showHint={false}
							value={pair[part] ?? ''}
							{disabled}
							ariaInvalid={message !== undefined}
							describedBy={message !== undefined ? errorId(condition.id) : undefined}
							onValueChange={(iso) => setPart(condition, part, iso)}
						/>
					{:else}
						<Input
							type="text"
							inputmode="decimal"
							autocomplete="off"
							class="h-11 min-w-0 flex-1 @md:h-8"
							aria-label={part === 0 ? labels.from : labels.to}
							aria-invalid={message !== undefined}
							aria-describedby={message !== undefined ? errorId(condition.id) : undefined}
							{disabled}
							value={pair[part] ?? ''}
							oninput={(event) => setPart(condition, part, event.currentTarget.value)}
						/>
					{/if}
				{/each}
			{:else if shape === 'single'}
				{#if kind === 'date'}
					<DateInput
						class="min-w-0 flex-1"
						ariaLabel={labels.value}
						showHint={false}
						value={typeof condition.value === 'string' ? condition.value : ''}
						{disabled}
						ariaInvalid={message !== undefined}
						describedBy={message !== undefined ? errorId(condition.id) : undefined}
						onValueChange={(iso) => updateNode(condition.id, { value: iso })}
					/>
				{:else}
					<Input
						type="text"
						inputmode={kind === 'number' || kind === 'money' ? 'decimal' : 'text'}
						autocomplete="off"
						class={cn('h-11 min-w-0 flex-1 @md:h-8', (kind === 'number' || kind === 'money') && 'tabular-nums')}
						aria-label={labels.value}
						aria-invalid={message !== undefined}
						aria-describedby={message !== undefined ? errorId(condition.id) : undefined}
						{disabled}
						value={typeof condition.value === 'string' ? condition.value : ''}
						oninput={(event) => updateNode(condition.id, { value: event.currentTarget.value })}
					/>
				{/if}
			{/if}
		</div>
		<div class="flex shrink-0 items-center gap-1">
			<Button
				variant="ghost"
				size="icon"
				class="size-11 @md:size-8"
				aria-label={labels.moveUp(title)}
				title={labels.moveUp(title)}
				disabled={disabled || !canMove(condition.id, -1)}
				onclick={() => move(condition.id, -1)}
			>
				<ChevronUpIcon aria-hidden="true" />
			</Button>
			<Button
				variant="ghost"
				size="icon"
				class="size-11 @md:size-8"
				aria-label={labels.moveDown(title)}
				title={labels.moveDown(title)}
				disabled={disabled || !canMove(condition.id, 1)}
				onclick={() => move(condition.id, 1)}
			>
				<ChevronDownIcon aria-hidden="true" />
			</Button>
			<Button
				variant="ghost"
				size="icon"
				class="size-11 text-muted-foreground @md:size-8"
				aria-label={labels.remove(title)}
				title={labels.remove(title)}
				{disabled}
				onclick={() => remove(condition.id)}
			>
				<XIcon aria-hidden="true" />
			</Button>
		</div>
	</div>
	{#if message !== undefined}
		<p id={errorId(condition.id)} class="mt-1 text-sm text-destructive">{message}</p>
	{/if}
{/snippet}

{#snippet groupView(group: ConditionGroup, depth: number)}
	{@const depthFull = depthOf(value, group.id) >= maxDepth}
	{@const message = errors[group.id]}
	<fieldset data-node-id={group.id} class="grid min-w-0 gap-tight rounded-lg border p-2 @md:p-3">
		<legend class="flex flex-wrap items-center gap-tight px-1 text-sm">
			<span>{labels.matchBefore}</span>
			<NativeSelect.Root
				class="h-11 w-auto @md:h-8"
				{disabled}
				value={group.match}
				aria-label={labels.matchSelect}
				onchange={(event) => {
					pending = null;
					commit(setMatch(value, group.id, event.currentTarget.value as ConditionMatch));
				}}
			>
				<NativeSelect.Option value="all">{labels.matchAll}</NativeSelect.Option>
				<NativeSelect.Option value="any">{labels.matchAny}</NativeSelect.Option>
			</NativeSelect.Root>
			<span>{labels.matchAfter}</span>
		</legend>
		{#if group.children.length === 0}
			<p class="text-sm text-muted-foreground">{labels.emptyGroup}</p>
		{/if}
		<ol class="grid gap-tight">
			{#each group.children as child (child.id)}
				<li class="min-w-0">
					{#if isGroup(child)}
						{@render groupView(child, depth + 1)}
					{:else}
						{@render conditionRow(child)}
					{/if}
				</li>
			{/each}
		</ol>
		<div class="flex flex-wrap items-center gap-tight">
			<Button
				variant="outline"
				size="sm"
				class="min-h-11 @md:min-h-8"
				data-add-condition={group.id}
				disabled={disabled || conditionsFull || fields.length === 0}
				aria-describedby={conditionsFull ? reasonId(group.id) : undefined}
				onclick={() => addConditionTo(group.id)}
			>
				{labels.addCondition}
			</Button>
			<Button
				variant="outline"
				size="sm"
				class="min-h-11 @md:min-h-8"
				disabled={disabled || depthFull}
				aria-describedby={depthFull ? reasonId(group.id) : undefined}
				onclick={() => addGroupTo(group.id)}
			>
				{labels.addGroup}
			</Button>
			{#if depth > 1}
				<Button
					variant="ghost"
					size="icon"
					class="size-11 @md:size-8"
					aria-label={labels.moveUp(groupTitleOf(group.id))}
					title={labels.moveUp(groupTitleOf(group.id))}
					disabled={disabled || !canMove(group.id, -1)}
					onclick={() => move(group.id, -1)}
				>
					<ChevronUpIcon aria-hidden="true" />
				</Button>
				<Button
					variant="ghost"
					size="icon"
					class="size-11 @md:size-8"
					aria-label={labels.moveDown(groupTitleOf(group.id))}
					title={labels.moveDown(groupTitleOf(group.id))}
					disabled={disabled || !canMove(group.id, 1)}
					onclick={() => move(group.id, 1)}
				>
					<ChevronDownIcon aria-hidden="true" />
				</Button>
				<Button
					variant="ghost"
					size="icon"
					class="size-11 text-muted-foreground @md:size-8"
					aria-label={labels.remove(groupTitleOf(group.id))}
					title={labels.remove(groupTitleOf(group.id))}
					{disabled}
					onclick={() => remove(group.id)}
				>
					<XIcon aria-hidden="true" />
				</Button>
			{/if}
		</div>
		{#if conditionsFull}
			<p id={reasonId(group.id)} class="text-sm text-muted-foreground">{labels.conditionLimit(maxConditions)}</p>
		{:else if depthFull}
			<p id={reasonId(group.id)} class="text-sm text-muted-foreground">{labels.depthLimit(maxDepth)}</p>
		{/if}
		{#if message !== undefined}
			<p id={errorId(group.id)} class="text-sm text-destructive">{message}</p>
		{/if}
	</fieldset>
{/snippet}

<div bind:this={container} class={cn('@container grid min-w-0 gap-tight', className)}>
	{@render groupView(value, 1)}
	<div role="status" aria-live="polite" class="text-sm">
		{#if summary !== undefined}
			{@render summary(sentence)}
		{:else}
			{sentence}
		{/if}
	</div>
	{#if incompleteCount > 0}
		<p class="text-sm text-muted-foreground">{labels.incomplete(incompleteCount)}</p>
	{/if}
	{#if pending !== null}
		<p role="status" aria-live="polite" class="flex flex-wrap items-center gap-tight text-sm">
			<span>{labels.removed(pending.title)}</span>
			<Button variant="link" size="sm" class="min-h-11 @md:min-h-8" {disabled} onclick={undo}>{labels.undo}</Button>
		</p>
	{/if}
</div>
