<script lang="ts">
	import { Button } from '$lib/components/ui';
	import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '$lib/components/ui/select';
	import { Save } from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';
	import type { ScraperTemplate } from '$lib/stores/scraperTemplateStore.svelte';
	import SaveAsTemplateModal from '../SaveAsTemplateModal.svelte';
	import LoadFromTemplateDropdown from '../LoadFromTemplateDropdown.svelte';

	let {
		config,
		onLoadFromTemplate,
		onApplyPreset,
		onPlayClickSound,
		onSyncArrays,
		onTemplateSaved
	}: {
		config: ScraperConfiguration;
		onLoadFromTemplate: (template: ScraperTemplate) => void;
		onApplyPreset: (preset: string) => void;
		onPlayClickSound: () => void;
		onSyncArrays: () => void;
		onTemplateSaved: (template: ScraperTemplate) => void;
	} = $props();

	let showSaveAsTemplateModal = $state(false);
</script>

<div class="flex items-center space-x-2 flex-wrap gap-2">
	<!-- Load from Template Dropdown -->
	<LoadFromTemplateDropdown
		onSelect={onLoadFromTemplate}
		buttonVariant="outline"
		buttonSize="default"
		showLabel={true}
	/>

	<!-- Save as Template Button -->
	<Button
		variant="outline"
		onclick={() => {
			onPlayClickSound();
			onSyncArrays();
			showSaveAsTemplateModal = true;
		}}
		class="border-purple-400/50 hover:border-purple-400 hover:bg-purple-50 dark:hover:bg-purple-950"
	>
		<Save class="w-4 h-4 mr-2" />
		Save as Template
	</Button>

	<Select type="single" onValueChange={(value: string | string[]) => Array.isArray(value) ? onApplyPreset(value[0]) : onApplyPreset(value)}>
		<SelectTrigger class="w-32 border-purple-400/50 hover:border-purple-400">
			<SelectValue placeholder="Presets" />
		</SelectTrigger>
		<SelectContent>
			<SelectItem value="boat_specs">Boat Specs</SelectItem>
		</SelectContent>
	</Select>
</div>

<!-- Save as Template Modal -->
<SaveAsTemplateModal
	bind:isOpen={showSaveAsTemplateModal}
	scraperConfig={config}
	onClose={() => showSaveAsTemplateModal = false}
	onSuccess={onTemplateSaved}
/>
