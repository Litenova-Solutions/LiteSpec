<script lang="ts">
	import CheckInPanel, { type CheckInPanelLabels } from '#blocks/CheckInPanel.svelte';
	import {
		dropEntry,
		enqueueEntry,
		type CheckInOutcome,
		type PendingEntry
	} from '#blocks/check-in-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { page } from '$app/state';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// The desk of a library: members check in by card code. The fake detector stands in for the camera:
	// its first frame reads one code, so a scan drives the panel without a camera.
	class FakeBarcodeDetector {
		constructor(_options?: { formats?: string[] }) {}
		async detect(): Promise<{ rawValue: string }[]> {
			return [{ rawValue: 'lb 1042\n' }];
		}
	}

	// The URL switch scan=none draws the desk without a barcode detector, so the Scan button is absent. The switch scan=custom draws it with a custom scanner instead: no detector, and the panel reads the code the scanner resolves.
	const customScan = page.url.searchParams.get('scan') === 'custom';
	const scanEnv = $derived<{ BarcodeDetector?: unknown }>(
		page.url.searchParams.get('scan') === 'none' || customScan ? {} : { BarcodeDetector: FakeBarcodeDetector }
	);

	async function scanWithCustomDecoder(): Promise<string | null> {
		await new Promise((resolve) => setTimeout(resolve, 300));
		return 'LB1042';
	}

	const english = {
		caption: 'Door check-in',
		field: 'Member card code or name',
		placeholder: 'Type or paste a code',
		submit: 'Check in',
		scan: 'Scan a code',
		scanTitle: 'Scan the member card',
		scanHint: 'Hold the code in the frame. The scan stops at the first code it reads.',
		scanClose: 'Close scanner',
		cameraDenied: 'The camera is not available. Type the code instead.',
		recent: 'Recent checks',
		noRecent: 'No checks yet today.',
		words: {
			admitted: 'Admitted',
			'already-admitted': 'Already admitted',
			'not-found': 'Not found',
			refused: 'Refused',
			failed: 'Check failed',
			queued: 'Queued',
			'offline-admitted': 'Admitted offline',
			'offline-duplicate': 'Already on the manifest',
			'id-check-required': 'ID check required',
			'wrong-gate': 'Wrong gate'
		},
		admitted: (name: string, detail?: string) => (detail === undefined ? `${name}.` : `${name}, ${detail}.`),
		alreadyAdmitted: (at: string, by?: string) =>
			`Checked in at ${clockOf(at, 'en')}${by === undefined ? '' : ` by ${by}`}.`,
		notFound: (code: string) => `No member card has the code ${code}. Check the code and type it again.`,
		refused: (reason: string) => `Not admitted: ${reason}`,
		failed: 'The check could not be completed. Try again.',
		queued: (code: string) => `${code} is saved on this device and is sent when the desk is online. Not admitted yet.`,
		offlineAdmitted: (code: string) => `${code} is on the verified offline manifest and waits for sync. Not sent to the server yet.`,
		offlineDuplicate: (code: string) => `${code} is already on the verified offline manifest. It is not checked in twice.`,
		customOutcome: (_id: string, detail: string | undefined) => detail ?? 'See the desk.',
		sync: {
			online: 'Online',
			offline: 'Offline',
			syncing: 'Syncing',
			failed: 'Sync failed',
			pending: (count: number) => `${count} pending`,
			retry: 'Retry'
		}
	};

	const dutch = {
		caption: 'Controle bij de deur',
		field: 'Pasjescode of naam van het lid',
		placeholder: 'Typ of plak een code',
		submit: 'Inchecken',
		scan: 'Een code scannen',
		scanTitle: 'Scan het lidmaatschapspasje',
		scanHint: 'Houd de code in beeld. De scan stopt bij de eerste code die wordt gelezen.',
		scanClose: 'Scanner sluiten',
		cameraDenied: 'De camera is niet beschikbaar. Typ de code in.',
		recent: 'Recente controles',
		noRecent: 'Nog geen controles vandaag.',
		words: {
			admitted: 'Toegelaten',
			'already-admitted': 'Al toegelaten',
			'not-found': 'Niet gevonden',
			refused: 'Geweigerd',
			failed: 'Controle mislukt',
			queued: 'In de wachtrij',
			'offline-admitted': 'Offline toegelaten',
			'offline-duplicate': 'Al op het manifest',
			'id-check-required': 'Identiteitscontrole nodig',
			'wrong-gate': 'Verkeerde ingang'
		},
		admitted: (name: string, detail?: string) => (detail === undefined ? `${name}.` : `${name}, ${detail}.`),
		alreadyAdmitted: (at: string, by?: string) =>
			`Ingecheckt om ${clockOf(at, 'nl')}${by === undefined ? '' : ` door ${by}`}.`,
		notFound: (code: string) => `Geen lidpas heeft de code ${code}. Controleer de code en typ hem opnieuw.`,
		refused: (reason: string) => `Niet toegelaten: ${reason}`,
		failed: 'De controle kon niet worden afgerond. Probeer het opnieuw.',
		queued: (code: string) => `${code} is op dit apparaat bewaard en wordt verstuurd zodra de balie online is. Nog niet toegelaten.`,
		offlineAdmitted: (code: string) => `${code} staat op het geverifieerde offline manifest en wacht op synchronisatie. Nog niet naar de server verstuurd.`,
		offlineDuplicate: (code: string) => `${code} staat al op het geverifieerde offline manifest. De code wordt niet twee keer ingecheckt.`,
		customOutcome: (_id: string, detail: string | undefined) => detail ?? 'Raadpleeg de balie.',
		sync: {
			online: 'Online',
			offline: 'Offline',
			syncing: 'Synchroniseren',
			failed: 'Synchroniseren mislukt',
			pending: (count: number) => `${count} wachtend`,
			retry: 'Opnieuw proberen'
		}
	};

	function clockOf(at: string, lang: string): string {
		return new Date(at).toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit' });
	}

	const labels = $derived<CheckInPanelLabels>(locale === 'nl' ? dutch : english);

	const reasons = $derived(
		locale === 'nl'
			? { expired: 'het pasje is verlopen op 30-11-2026', idCheck: 'Toon een identiteitsbewijs aan de balie.' }
			: { expired: 'the card expired on 2026-11-30', idCheck: 'Show photo ID at the desk.' }
	);

	// Members of the library by card code. The long reason is the stress case.
	async function lookupMember(code: string): Promise<CheckInOutcome> {
		await new Promise((resolve) => setTimeout(resolve, 350));
		switch (code) {
			case 'LB1042':
				return { kind: 'admitted', name: 'Ava Brandt', detail: stress ? 'reading hall, the shared study room booked for the regional archive programme' : 'reading hall' };
			case 'LB2210':
				return { kind: 'already-admitted', at: '2026-12-13T08:55:00Z', by: 'Desk 2' };
			case 'LB3307':
				return { kind: 'refused', reason: reasons.expired, code: 'card-expired' };
			case 'LB7000':
				return { kind: 'custom', id: 'id-check-required', tone: 'decision', detail: reasons.idCheck };
			case 'LB8000':
				return { kind: 'custom', id: 'wrong-gate', detail: reasons.idCheck };
			case 'LB5000':
				throw new Error('the desk lost the connection');
			default:
				return { kind: 'not-found' };
		}
	}

	let online = $state(true);
	let syncing = $state(false);
	let failedIds = $state<string[]>([]);
	let queue = $state<readonly PendingEntry[]>([]);
	let offlineMode = $state<'queue' | 'manifest'>('queue');

	// The verified local manifest of the demo: one admitted code and one code already held.
	function manifestVerdict(code: string): 'offline-admitted' | 'offline-duplicate' | null {
		if (code === 'LB1042') return 'offline-admitted';
		if (code === 'LB2210') return 'offline-duplicate';
		return null;
	}

	// Sends the queued checks. An entry the lookup fails on stays queued and is marked failed for the retry.
	async function runSync(): Promise<void> {
		syncing = true;
		const failed: string[] = [];
		for (const entry of [...queue]) {
			try {
				const outcome = await lookupMember(entry.code);
				if (outcome.kind === 'failed') failed.push(entry.id);
				else queue = dropEntry(queue, entry.id);
			} catch {
				failed.push(entry.id);
			}
		}
		failedIds = failed;
		syncing = false;
	}

	function enqueue(entry: PendingEntry): void {
		queue = enqueueEntry(queue, entry);
	}
</script>

<div class="space-y-3">
	<div class="flex flex-wrap items-center gap-2 px-4 pt-4">
		<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={() => (online = !online)}>
			{online ? 'Go offline' : 'Go online'}
		</Button>
		<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={() => (offlineMode = offlineMode === 'queue' ? 'manifest' : 'queue')}>
			{offlineMode === 'queue' ? (locale === 'nl' ? 'Manifestmodus' : 'Manifest mode') : locale === 'nl' ? 'Wachtrijmodus' : 'Queue mode'}
		</Button>
		<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={runSync}>
			{locale === 'nl' ? 'Nu synchroniseren' : 'Sync now'}
		</Button>
	</div>
	<CheckInPanel
		{labels}
		{online}
		pending={queue}
		onEnqueue={enqueue}
		onRetry={runSync}
		{syncing}
		{failedIds}
		{scanEnv}
		scanSupported={customScan ? true : undefined}
		onScan={customScan ? scanWithCustomDecoder : undefined}
		{offlineMode}
		offlineVerdict={manifestVerdict}
		lookup={lookupMember}
	/>
</div>
