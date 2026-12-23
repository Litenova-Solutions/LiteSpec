<script lang="ts" module>
	import type { Grants, LockedCells, MatrixCapability, MatrixRole } from './permission-matrix-helpers.js';

	export type { Grants, LockedCells, MatrixCapability, MatrixRole };

	// Words the item draws. The consumer supplies them localized; the functions take the names of the role or capability.
	export type PermissionMatrixLabels = {
		// Visible caption of the matrix. The scroll region is named by it.
		caption: string;
		// Header of the capability column.
		capability: string;
		// Accessible name of one cell: the role and the capability.
		cellName: (role: string, capability: string) => string;
		// Accessible name of the tri-state box of a capability's row.
		rowName: (capability: string) => string;
		// Accessible name of the tri-state box of a role's column.
		columnName: (role: string) => string;
		// Text of a read-only cell.
		granted: string;
		notGranted: string;
		// Accessible name of the role selector that replaces the grid at phone width.
		roleSelect: string;
		// Summary of the unsaved changes against the grants the matrix was first drawn with.
		changes: (count: number) => string;
		noChanges: string;
		empty: string;
	};
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import { Checkbox } from '#lib/components/ui/checkbox/index.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { cn } from '#lib/utils.js';
	import {
		columnState,
		diffGrants,
		groupCapabilities,
		isGranted,
		isLocked,
		rowState,
		setColumn,
		setRow,
		toggleGrant
	} from './permission-matrix-helpers.js';

	let {
		roles,
		capabilities,
		grants = $bindable({}),
		locked = undefined,
		readOnly = false,
		labels,
		disabled = false,
		onChange = undefined,
		class: className = ''
	}: {
		// The roles, in the order of the columns.
		roles: readonly MatrixRole[];
		// The capabilities, in the order of the rows. A capability with a group is listed under the group's heading.
		capabilities: readonly MatrixCapability[];
		// The roles that hold each capability, bindable.
		grants?: Grants;
		// The cells that cannot change, each with the reason it is fixed. A locked cell draws its grant and is disabled.
		locked?: LockedCells | undefined;
		readOnly?: boolean;
		labels: PermissionMatrixLabels;
		disabled?: boolean;
		// Called with the new grants after each change.
		onChange?: ((grants: Grants) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const baseId = $props.id();
	const captionId = $derived(`${baseId}-caption`);
	const roleIds = $derived(roles.map((role) => role.id));
	const capabilityIds = $derived(capabilities.map((capability) => capability.id));
	const groups = $derived(groupCapabilities(capabilities));

	// The grants the matrix was first drawn with, or as the route last saved them. The summary counts the cells that differ from it.
	let saved = $state<Grants>(untrack(() => ({ ...grants })));
	const changes = $derived(diffGrants(saved, grants));

	// The role the phone list shows. It falls back to the first role when the role list changes.
	let phoneRoleId = $state(untrack(() => roles[0]?.id ?? ''));
	const phoneRole = $derived(roles.find((role) => role.id === phoneRoleId) ?? roles[0]);

	function apply(next: Grants): void {
		if (next === grants) return;
		grants = next;
		onChange?.(next);
	}

	function toggle(capabilityId: string, roleId: string): void {
		apply(toggleGrant(grants, capabilityId, roleId, locked));
	}

	function toggleColumn(roleId: string): void {
		apply(setColumn(grants, roleId, capabilityIds, columnState(grants, roleId, capabilityIds) !== 'all', locked));
	}

	function toggleRow(capabilityId: string): void {
		apply(setRow(grants, capabilityId, roleIds, rowState(grants, capabilityId, roleIds) !== 'all', locked));
	}

	function lockIdOf(capabilityId: string, roleId: string): string {
		return `${baseId}-lock-${capabilityId}-${roleId}`.replace(/[^A-Za-z0-9_-]/g, '-');
	}
</script>

{#snippet cell(capability: MatrixCapability, role: MatrixRole)}
	{@const reason = locked?.[capability.id]?.[role.id]}
	{#if readOnly}
		{isGranted(grants, capability.id, role.id) ? labels.granted : labels.notGranted}
	{:else}
		<Checkbox
			checked={isGranted(grants, capability.id, role.id)}
			disabled={disabled || isLocked(locked, capability.id, role.id)}
			aria-label={labels.cellName(role.label, capability.label)}
			aria-describedby={reason !== undefined ? lockIdOf(capability.id, role.id) : undefined}
			onCheckedChange={() => toggle(capability.id, role.id)}
			class="min-h-11 min-w-11"
		/>
		{#if reason !== undefined}
			<span id={lockIdOf(capability.id, role.id)} class="sr-only">{reason}</span>
		{/if}
	{/if}
{/snippet}

<div class={cn('@container grid min-w-0 gap-tight', className)}>
	{#if roles.length === 0 || capabilities.length === 0}
		<p class="text-sm text-muted-foreground">{labels.empty}</p>
	{:else}
		<!-- Wide: the grid. A role with its capabilities in a row each, the capability column stays at the start while the grid scrolls. -->
		<div class="hidden @md:block min-w-0">
			<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
			<div role="region" tabindex="0" aria-labelledby={captionId} class="relative min-w-0 scroll-ps-56 overflow-x-auto overflow-y-hidden">
				<table class="w-max min-w-full border-collapse text-sm">
					<caption id={captionId} class="pb-2 text-start font-medium">{labels.caption}</caption>
					<thead>
						<tr>
							<th scope="col" class="sticky start-0 z-10 min-w-56 border-b bg-background px-2 py-1.5 text-start font-medium text-muted-foreground">
								{labels.capability}
							</th>
							{#each roles as role (role.id)}
								{@const state = columnState(grants, role.id, capabilityIds)}
								<th scope="col" class="min-w-28 border-b px-2 py-1.5 text-center font-medium">
									<div class="flex flex-col items-center gap-1">
										<span>{role.label}</span>
										{#if !readOnly}
											<Checkbox
												checked={state === 'all'}
												indeterminate={state === 'some'}
												{disabled}
												aria-label={labels.columnName(role.label)}
												onCheckedChange={() => toggleColumn(role.id)}
												class="min-h-11 min-w-11"
											/>
										{/if}
									</div>
								</th>
							{/each}
						</tr>
					</thead>
					<tbody>
						{#each groups as group (group.group)}
							{#if group.group !== ''}
								<tr>
									<th scope="row" colspan={roles.length + 1} class="bg-muted px-2 py-1.5 text-start font-medium">{group.group}</th>
								</tr>
							{/if}
							{#each group.capabilities as capability (capability.id)}
								{@const state = rowState(grants, capability.id, roleIds)}
								<tr>
									<th scope="row" class="sticky start-0 z-10 min-w-56 border-b bg-background px-2 py-1.5 text-start font-normal">
										<span class="flex items-center gap-2">
											{#if !readOnly}
												<Checkbox
													checked={state === 'all'}
													indeterminate={state === 'some'}
													{disabled}
													aria-label={labels.rowName(capability.label)}
													onCheckedChange={() => toggleRow(capability.id)}
													class="min-h-11 min-w-11 shrink-0"
												/>
											{/if}
											<span class="min-w-0 break-words">{capability.label}</span>
										</span>
									</th>
									{#each roles as role (role.id)}
										<td class="border-b px-2 py-1.5 text-center align-middle">
											<span class="inline-flex items-center justify-center">
												{@render cell(capability, role)}
											</span>
										</td>
									{/each}
								</tr>
							{/each}
						{/each}
					</tbody>
				</table>
			</div>
		</div>

		<!-- Narrow: one role at a time, its capabilities as a list of checkboxes. Both views read the same grants. -->
		{#if phoneRole !== undefined}
			<div class="grid min-w-0 gap-tight @md:hidden">
				<NativeSelect.Root
					class="w-full"
					aria-label={labels.roleSelect}
					{disabled}
					value={phoneRole.id}
					onchange={(event) => (phoneRoleId = event.currentTarget.value)}
				>
					{#each roles as role (role.id)}
						<NativeSelect.Option value={role.id}>{role.label}</NativeSelect.Option>
					{/each}
				</NativeSelect.Root>
				{#each groups as group (group.group)}
					<div class="grid gap-1">
						{#if group.group !== ''}
							<p class="font-medium">{group.group}</p>
						{/if}
						{#each group.capabilities as capability (capability.id)}
							{@const reason = locked?.[capability.id]?.[phoneRole.id]}
							<div class="flex min-h-11 items-center justify-between gap-tight">
								{#if readOnly}
									<span class="min-w-0 break-words">{capability.label}</span>
									<span class="shrink-0 text-muted-foreground">{isGranted(grants, capability.id, phoneRole.id) ? labels.granted : labels.notGranted}</span>
								{:else}
									<label class="flex min-w-0 items-center gap-2">
										<Checkbox
											checked={isGranted(grants, capability.id, phoneRole.id)}
											disabled={disabled || reason !== undefined}
											aria-label={labels.cellName(phoneRole.label, capability.label)}
											aria-describedby={reason !== undefined ? lockIdOf(capability.id, phoneRole.id) : undefined}
											onCheckedChange={() => toggle(capability.id, phoneRole.id)}
											class="min-h-11 min-w-11 shrink-0"
										/>
										<span class="min-w-0 break-words">{capability.label}</span>
									</label>
									{#if reason !== undefined}
										<span id={lockIdOf(capability.id, phoneRole.id)} class="sr-only">{reason}</span>
									{/if}
								{/if}
							</div>
						{/each}
					</div>
				{/each}
			</div>
		{/if}
	{/if}

	{#if !readOnly}
		<p role="status" class="text-sm">{changes.length === 0 ? labels.noChanges : labels.changes(changes.length)}</p>
	{/if}
</div>
