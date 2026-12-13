<script lang="ts">
	import CapacityMeter, {
		type CapacityEntry,
		type CapacityMeterLabels,
		type CapacityMeterGroups
	} from '#blocks/CapacityMeter.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const english: CapacityMeterLabels = {
		caption: 'Rooms and budget slots',
		used: (used, capacity) => `${used} of ${capacity} used`,
		held: (held) => `${held} held`,
		remaining: (remaining) => `${remaining} left`,
		states: { available: 'Available', 'near-full': 'Near full', full: 'Full', over: 'Over capacity' },
		total: 'Total',
		loading: 'Loading capacity',
		empty: 'No capacity to show.',
		error: 'The capacity could not be loaded.'
	};

	const dutch: CapacityMeterLabels = {
		caption: 'Ruimten en budgetplekken',
		used: (used, capacity) => `${used} van ${capacity} gebruikt`,
		held: (held) => `${held} gereserveerd`,
		remaining: (remaining) => `${remaining} over`,
		states: { available: 'Beschikbaar', 'near-full': 'Bijna vol', full: 'Vol', over: 'Over de limiet' },
		total: 'Totaal',
		loading: 'Capaciteit laden',
		empty: 'Geen capaciteit om te tonen.',
		error: 'De capaciteit kon niet worden geladen.'
	};

	const labels = $derived(locale === 'nl' ? dutch : english);

	// The library product's branch rooms and the expense product's team budget slots, as whole counts.
	const rooms = $derived<CapacityEntry[]>([
		{ id: 'room-reading', label: 'Reading hall', used: 18, held: 1, capacity: 20 },
		{ id: 'room-study-a', label: 'Study room A', used: 4, capacity: 4 },
		{ id: 'room-study-b', label: 'Study room B', used: 5, capacity: 4 },
		{ id: 'room-children', label: "Children's corner", used: 0, capacity: 0 },
		{
			id: 'room-seminar',
			label: stress
				? 'Seminar room for the regional archive and local history programme with the long name used by every partner library'
				: 'Seminar room for the regional archive and local history programme',
			used: 7,
			capacity: 30
		},
		{ id: 'room-quiet', label: 'Quiet room', used: 2, capacity: 12 }
	]);

	const budgetSlots: CapacityEntry[] = [
		{ id: 'budget-travel', label: 'Travel', used: 23, held: 2, capacity: 30 },
		{ id: 'budget-meals', label: 'Meals', used: 31, capacity: 30 },
		{ id: 'budget-lodging', label: 'Lodging', used: 9, held: 1, capacity: 10 },
		{ id: 'budget-mileage', label: 'Mileage', used: 3, capacity: 12 },
		{ id: 'budget-training', label: 'Training', used: 6, held: 3, capacity: 9 },
		{ id: 'budget-equipment', label: 'Equipment', used: 9, capacity: 10 }
	];

	// Awkward fractions: the widths must still sum to the rounded share, and a held part alone draws its own width.
	const fractions: CapacityEntry[] = [
		{ id: 'split', label: 'Used and held, one sixth each', used: 1, held: 1, capacity: 6 },
		{ id: 'thirds', label: 'One third', used: 1, capacity: 3 },
		{ id: 'seven-of-nine', label: 'Seven used, two held', used: 7, held: 2, capacity: 9 },
		{ id: 'held-only', label: 'Held only', held: 3, used: 0, capacity: 4 }
	];

	const grouped = $derived<CapacityEntry[]>([...rooms, ...budgetSlots]);

	const groupHeadings = $derived<Record<string, string>>(
		locale === 'nl'
			? { rooms: 'Vestigingsruimten', budget: 'Teambudgetplekken' }
			: { rooms: 'Branch rooms', budget: 'Team budget slots' }
	);

	const groups = $derived<CapacityMeterGroups>({
		groupOf: (entry) => (entry.id.startsWith('room-') ? 'rooms' : 'budget'),
		heading: (key) => groupHeadings[key] ?? key
	});
</script>

<div class="space-y-6">
	<CapacityMeter entries={grouped} {groups} {labels} summary />
	<CapacityMeter entries={fractions} labels={{ ...labels, caption: 'Awkward fractions' }} density="compact" />
	<CapacityMeter entries={[]} labels={{ ...labels, caption: 'Loading frame' }} state="loading" />
	<CapacityMeter entries={[]} labels={{ ...labels, caption: 'Empty frame' }} state="empty" />
	<CapacityMeter entries={[]} labels={{ ...labels, caption: 'Error frame' }} state="error" />
</div>
