<script lang="ts">
	import PageFrame from '#blocks/PageFrame.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();
</script>

{#if stress}
	<PageFrame
		title="Project Overview"
		description="The request could not be completed."
		state="error"
		errorMessage="The project list could not be loaded. Check your connection and try again."
		errorTraceId="trace-demo-123"
		onRetry={() => {}}
	>
		<p class="text-sm text-muted-foreground">Error state body.</p>
	</PageFrame>
{:else}
	<PageFrame title="Project Overview" description="Progress and recent activity for this project.">
		{#snippet actions()}
			<Button size="sm">New item</Button>
		{/snippet}
		<div class="space-y-3">
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the real page frame in its ready state. Enable Stress to see the error state with a trace identifier and a
				retry action.
			</p>
			<ul class="list-disc space-y-1 pl-5 text-sm">
				<li>Draft the quarterly plan</li>
				<li>Review the open tasks</li>
				<li>Publish the summary</li>
			</ul>
		</div>
	</PageFrame>
{/if}
