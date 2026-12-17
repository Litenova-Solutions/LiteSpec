<script lang="ts">
	import PermissionMatrix, {
		type Grants,
		type LockedCells,
		type MatrixCapability,
		type MatrixRole,
		type PermissionMatrixLabels
	} from '#blocks/PermissionMatrix.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');

	// The expense roles of the product, from the employee to the auditor.
	const roles = $derived<MatrixRole[]>(
		nl
			? [
					{ id: 'employee', label: 'Medewerker' },
					{ id: 'manager', label: 'Manager' },
					{ id: 'senior', label: 'Senior manager' },
					{ id: 'finance', label: 'Financi\u00ebn' },
					{ id: 'financeAdmin', label: 'Financi\u00eble beheerder' },
					{ id: 'auditor', label: 'Auditor' }
				]
			: [
					{ id: 'employee', label: 'Employee' },
					{ id: 'manager', label: 'Manager' },
					{ id: 'senior', label: 'Senior manager' },
					{ id: 'finance', label: 'Finance' },
					{ id: 'financeAdmin', label: 'Finance admin' },
					{ id: 'auditor', label: 'Auditor' }
				]
	);

	// The thirty capabilities in five groups: id, group index, English and Dutch label.
	const capabilityRows: [string, number, string, string][] = [
		['request', 0, 'Request an expense', 'Declaratie indienen'],
		['editDraft', 0, 'Edit a draft expense', 'Concept-declaratie wijzigen'],
		['attachReceipt', 0, 'Attach a receipt', 'Bon toevoegen'],
		['cancel', 0, 'Cancel an own expense', 'Eigen declaratie annuleren'],
		['viewOwn', 0, 'View own expenses', 'Eigen declaraties bekijken'],
		['viewTeam', 0, 'View the expenses of the team', 'Declaraties van het team bekijken'],
		['approveTeam', 1, 'Approve team expenses up to the threshold', 'Declaraties van het team goedkeuren tot de grens'],
		['approveAbove', 1, 'Approve expenses above the threshold', 'Declaraties boven de grens goedkeuren'],
		['reject', 1, 'Reject an expense with a reason', 'Declaratie afwijzen met een reden'],
		['returnForEdit', 1, 'Return an expense for correction', 'Declaratie terugsturen voor correctie'],
		['reassign', 1, 'Reassign an approval to another approver', 'Goedkeuring overdragen aan een andere goedkeurder'],
		['approveOwn', 1, 'Approve an own expense', 'Eigen declaratie goedkeuren'],
		['delegate', 1, 'Delegate approvals while away', 'Goedkeuringen delegeren bij afwezigheid'],
		['reimburse', 2, 'Mark an expense reimbursed', 'Declaratie als uitbetaald markeren'],
		['holdPayment', 2, 'Hold a payment', 'Uitbetaling vasthouden'],
		['releaseHold', 2, 'Release a held payment', 'Vastgehouden uitbetaling vrijgeven'],
		['batchPay', 2, 'Create a payment batch', 'Betaalbatch maken'],
		['reverse', 2, 'Reverse a reimbursement', 'Uitbetaling ongedaan maken'],
		['reconcile', 2, 'Reconcile payments with the bank statement', 'Uitbetalingen afstemmen op het bankafschrift'],
		['export', 3, 'Export expenses to CSV', 'Declaraties exporteren naar CSV'],
		['exportLedger', 3, 'Export to the ledger', 'Exporteren naar het grootboek'],
		['viewReports', 3, 'View the spend reports', 'Uitgavenrapporten bekijken'],
		['auditLog', 3, 'View the audit log', 'Auditlogboek bekijken'],
		['changeThreshold', 4, 'Change the approval threshold', 'Goedkeuringsgrens wijzigen'],
		['manageCategories', 4, 'Manage expense categories', 'Declaratiecategorie\u00ebn beheren'],
		['manageRoles', 4, 'Assign roles to people', 'Rollen aan personen toekennen'],
		['manageVat', 4, 'Manage VAT rates', 'btw-tarieven beheren'],
		['manageUsers', 4, 'Invite and deactivate users', 'Gebruikers uitnodigen en deactiveren'],
		['manageIntegrations', 4, 'Connect the accounting integration', 'Boekhoudkoppeling instellen'],
		['approvalLimits', 4, 'Set the per-team approval limits, with a separate limit for each cost centre and currency', 'Goedkeuringslimieten per team instellen, met een eigen limiet per kostenplaats en valuta']
	];
	const groupNames = $derived(
		nl
			? ['Declaraties', 'Goedkeuring', 'Uitbetaling', 'Rapportage', 'Instellingen']
			: ['Expenses', 'Approval', 'Payment', 'Reporting', 'Settings']
	);

	const capabilities = $derived<MatrixCapability[]>(
		capabilityRows.map(([id, group, en, dutch]) => ({
			id,
			group: groupNames[group],
			label:
				stress && id === 'request'
					? nl
						? 'Declaratie indienen, met de bon en de kostenplaats al gekoppeld voordat de declaratie het concept verlaat'
						: 'Request an expense, with the receipt and the cost centre attached before the request leaves the draft'
					: nl
						? dutch
						: en
		}))
	);

	// The roles that hold each capability. The last capability has the longest label and is held by the senior manager only.
	const initialGrants: Grants = {
		request: ['employee', 'manager', 'senior', 'finance', 'financeAdmin'],
		editDraft: ['employee', 'manager', 'senior'],
		attachReceipt: ['employee', 'manager', 'senior', 'finance'],
		cancel: ['employee', 'manager', 'senior'],
		viewOwn: ['employee', 'manager', 'senior', 'finance', 'financeAdmin', 'auditor'],
		viewTeam: ['manager', 'senior', 'finance', 'financeAdmin', 'auditor'],
		approveTeam: ['manager', 'senior'],
		approveAbove: ['senior'],
		reject: ['manager', 'senior'],
		returnForEdit: ['manager', 'senior'],
		reassign: ['senior'],
		delegate: ['manager', 'senior'],
		reimburse: ['finance', 'financeAdmin'],
		holdPayment: ['finance'],
		releaseHold: ['finance', 'financeAdmin'],
		batchPay: ['finance'],
		reverse: ['financeAdmin'],
		reconcile: ['financeAdmin'],
		export: ['finance', 'financeAdmin', 'auditor'],
		exportLedger: ['financeAdmin'],
		viewReports: ['manager', 'senior', 'finance', 'financeAdmin', 'auditor'],
		auditLog: ['financeAdmin', 'auditor'],
		changeThreshold: ['financeAdmin'],
		manageCategories: ['financeAdmin'],
		manageRoles: ['financeAdmin'],
		manageVat: ['financeAdmin'],
		manageUsers: ['financeAdmin'],
		manageIntegrations: ['financeAdmin'],
		approvalLimits: ['senior']
	};

	// Cells fixed by policy. Each is drawn granted and cannot change; the reason is read by assistive technology.
	const locked = $derived<LockedCells>(
		nl
			? {
					request: { employee: 'Elke medewerker mag volgens het beleid een declaratie indienen.' },
					viewOwn: { employee: 'Eigen declaraties zijn volgens het beleid altijd zichtbaar.' },
					auditLog: { auditor: 'Leestoegang tot het auditlogboek is volgens het beleid vast voor auditors.' }
				}
			: {
					request: { employee: 'Every employee may request an expense, by policy.' },
					viewOwn: { employee: 'Own expenses are always visible, by policy.' },
					auditLog: { auditor: 'Read access to the audit log is fixed for auditors, by policy.' }
				}
	);

	let readyGrants = $state<Grants>({ ...initialGrants });
	let readOnlyGrants = $state<Grants>({ ...initialGrants });
	let disabledGrants = $state<Grants>({ ...initialGrants });
	let lastChange = $state('');

	// Labels by locale. Every visible word of the matrix comes from here.
	const labels = $derived<PermissionMatrixLabels>(
		nl
			? {
					caption: 'Rechten per rol',
					capability: 'Recht',
					cellName: (role, capability) => `${role}, ${capability}`,
					rowName: (capability) => `Alle rollen voor ${capability}`,
					columnName: (role) => `Alle rechten voor ${role}`,
					granted: 'Toegekend',
					notGranted: 'Niet toegekend',
					roleSelect: 'Rol',
					changes: (count) => (count === 1 ? '1 wijziging niet opgeslagen' : `${count} wijzigingen niet opgeslagen`),
					noChanges: 'Geen wijzigingen',
					empty: 'Nog geen rollen of rechten.'
				}
			: {
					caption: 'Permissions by role',
					capability: 'Capability',
					cellName: (role, capability) => `${role}, ${capability}`,
					rowName: (capability) => `All roles for ${capability}`,
					columnName: (role) => `All capabilities for ${role}`,
					granted: 'Granted',
					notGranted: 'Not granted',
					roleSelect: 'Role',
					changes: (count) => (count === 1 ? '1 change not saved' : `${count} changes not saved`),
					noChanges: 'No changes',
					empty: 'No roles or capabilities yet.'
				}
	);
</script>

<div class="grid gap-6">
	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Bewerkbaar' : 'Editable'}</h3>
		<PermissionMatrix
			{roles}
			{capabilities}
			bind:grants={readyGrants}
			{locked}
			{labels}
			onChange={() => (lastChange = nl ? 'Rechten gewijzigd.' : 'Permissions changed.')}
		/>
		{#if lastChange !== ''}
			<p class="text-sm" aria-live="polite">{lastChange}</p>
		{/if}
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Alleen lezen' : 'Read only'}</h3>
		<PermissionMatrix {roles} {capabilities} bind:grants={readOnlyGrants} {locked} {labels} readOnly />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Uitgeschakeld' : 'Disabled'}</h3>
		<PermissionMatrix {roles} {capabilities} bind:grants={disabledGrants} {locked} {labels} disabled />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Leeg' : 'Empty'}</h3>
		<PermissionMatrix {roles} capabilities={[]} {labels} />
	</section>
</div>
