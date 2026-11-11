<script lang="ts">
	import { onMount } from 'svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Plus, FolderSearch } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import ModelCatalogBrowser from './ModelCatalogBrowser.svelte';
	import ModelDownloadCard from './ModelDownloadCard.svelte';
	import ModelCustomImportDialog from './ModelCustomImportDialog.svelte';

	let customOpen = $state(false);

	onMount(() => {
		managedLlmStore.registerEventHandlers();
		managedLlmStore.refreshAll();
		return onPoll('medium', () => {
			managedLlmStore.loadModelFiles();
			managedLlmStore.loadCatalog();
		});
	});

	const modelFiles = $derived(managedLlmStore.modelFiles);
</script>

<div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
	<Card>
		<CardHeader>
			<CardTitle>Catalog</CardTitle>
			<CardDescription>Curated open-weight models ready to download.</CardDescription>
		</CardHeader>
		<CardContent>
			<ModelCatalogBrowser />
		</CardContent>
	</Card>

	<Card>
		<CardHeader>
			<div class="flex items-start justify-between">
				<div>
					<CardTitle>Downloaded models</CardTitle>
					<CardDescription>Your local GGUF library. Each file can back many instances.</CardDescription>
				</div>
				<div class="flex gap-2">
					<Button variant="outline" size="sm" onclick={() => managedLlmStore.refreshModelFilesFromDisk()}>
						<FolderSearch class="h-4 w-4 mr-1" /> Scan disk
					</Button>
					<Button size="sm" onclick={() => customOpen = true}>
						<Plus class="h-4 w-4 mr-1" /> Custom URL
					</Button>
				</div>
			</div>
		</CardHeader>
		<CardContent>
			{#if modelFiles.length === 0}
				<div class="text-sm text-muted-foreground py-8 text-center">
					No downloaded models yet. Pick one from the catalog or import a custom URL.
				</div>
			{:else}
				<div class="grid gap-2 max-h-[65vh] overflow-y-auto pr-1">
					{#each modelFiles as file (file.id)}
						<ModelDownloadCard {file} />
					{/each}
				</div>
			{/if}
		</CardContent>
	</Card>
</div>

{#if customOpen}
	<ModelCustomImportDialog bind:open={customOpen} />
{/if}
