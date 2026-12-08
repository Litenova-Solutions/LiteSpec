<script lang="ts">
	import registry from '../../../../registry/registry.json';
</script>

<svelte:head>
	<title>LiteSpec Component Registry</title>
</svelte:head>

<main class="mx-auto max-w-7xl p-6 space-y-6">
	<header class="space-y-2 border-b pb-4">
		<h1 class="text-2xl font-semibold tracking-tight">LiteSpec Component Registry</h1>
		<p class="text-sm text-muted-foreground">
			Live showcase and verification harness for copy-in Svelte blocks ({registry.items.length} registered items).
		</p>
	</header>

	<div class="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
		{#each registry.items as item (item.name)}
			<section class="rounded-lg border bg-card p-4 space-y-1.5">
				<h2 class="text-base font-medium">{item.title}</h2>
				<p class="text-xs font-mono text-muted-foreground">{item.name}</p>
				<p class="text-sm text-muted-foreground">{item.description}</p>
			</section>
		{/each}
	</div>
</main>
