<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import HoldTimer, { type HoldTimerLabels } from '#blocks/HoldTimer.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// The demo runs on its own clock. The buttons below move it, so every phase is reached without waiting.
	const START = Date.parse('2026-12-13T10:00:00Z');
	let demoNow = $state(START);
	const now = () => demoNow;

	let warningExpiry = $state('2026-12-13T10:00:45Z');
	let runningExpiry = $state('2026-12-13T10:05:00Z');
	let expiredCount = $state(0);
	let refused = $state(false);

	const english = {
		remaining: (clock: string) => `${clock} left`,
		warning: (clock: string) => `Time is running out: ${clock}`,
		expired: 'The hold has expired.',
		extend: 'Extend the hold',
		extending: 'Extending the hold',
		cannotExtend: 'This hold cannot be extended.',
		advance: 'Advance 30 s',
		end: 'Advance to the end',
		expiries: 'Expiry reports',
		refusal: 'The hold cannot be extended: another member has it on reserve.'
	};

	const dutch = {
		remaining: (clock: string) => `${clock} over`,
		warning: (clock: string) => `De reservering loopt af: ${clock}`,
		expired: 'De reservering is verlopen.',
		extend: 'Reservering verlengen',
		extending: 'Bezig met verlengen',
		cannotExtend: 'Deze reservering kan niet worden verlengd.',
		advance: 'Verder 30 s',
		end: 'Naar het einde',
		expiries: 'Meldingen van verlopen',
		refusal: 'De reservering kan niet worden verlengd: een ander lid heeft deze gereserveerd.'
	};

	const text = $derived(locale === 'nl' ? dutch : english);

	function labelsFor(title: string): HoldTimerLabels {
		return { title, remaining: text.remaining, warning: text.warning, expired: text.expired, extend: text.extend, extending: text.extending, cannotExtend: text.cannotExtend };
	}

	const longTitle = 'Copy of the regional archive atlas held at the Central branch reading room for the local history programme';

	function delay(ms: number): Promise<void> {
		return new Promise((resolve) => setTimeout(resolve, ms));
	}

	async function extendWarning() {
		await delay(600);
		warningExpiry = new Date(Date.parse(warningExpiry) + 300_000).toISOString();
	}

	async function refuseExtension() {
		await delay(400);
		refused = true;
	}
</script>

<div class="space-y-6">
	<div class="flex flex-wrap gap-2">
		<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => (demoNow += 30_000)}>{text.advance}</Button>
		<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => (demoNow = Date.parse(warningExpiry))}>{text.end}</Button>
	</div>

	<HoldTimer expiresAt={runningExpiry} labels={labelsFor('Copy on hold at the Central branch')} {now} />
	<HoldTimer
		expiresAt={warningExpiry}
		labels={labelsFor('Copy on hold at the Riverside branch')}
		{now}
		onExtend={extendWarning}
	/>
	<HoldTimer
		expiresAt="2026-12-13T10:00:50Z"
		labels={labelsFor('Copy on hold at the Harbour branch')}
		{now}
		onExtend={refuseExtension}
		extendError={refused ? text.refusal : undefined}
	/>
	<HoldTimer
		expiresAt="2026-12-13T11:02:05+00:00"
		labels={labelsFor('Atlas on hold for a workshop')}
		{now}
	/>
	<HoldTimer
		expiresAt="2026-12-13T10:00:00Z"
		labels={labelsFor('Seat held at the reading room')}
		{now}
		onExpire={() => (expiredCount += 1)}
	/>
	<HoldTimer
		expiresAt="2026-12-13T10:03:00Z"
		labels={labelsFor(stress ? longTitle : 'Copy on hold at the Eastside branch')}
		{now}
		warnAtSeconds={150}
	/>

	<p class="text-sm text-muted-foreground">{text.expiries}: {expiredCount}</p>
</div>
