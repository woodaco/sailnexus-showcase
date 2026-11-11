<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import type { ModelTypeMeta } from './modelRoutingTypes';

	interface Props {
		mt: ModelTypeMeta;
		embeddingEnabled: boolean;
		embeddingDimension: number;
		embeddingTimeoutSeconds: number;
		visionEnabled: boolean;
		onTypeSettingsChange: (field: string, value: boolean | number) => void;
	}

	let {
		mt,
		embeddingEnabled,
		embeddingDimension,
		embeddingTimeoutSeconds,
		visionEnabled,
		onTypeSettingsChange
	}: Props = $props();
</script>

{#if mt.key === 'Embedding'}
	<div class="px-3 py-2.5 border-t {mt.border} {mt.bg}">
		<div class="space-y-2.5">
			<div class="flex items-center justify-between">
				<Label class="text-xs">Enable Embeddings</Label>
				<Switch
					checked={embeddingEnabled}
					onCheckedChange={(v) => onTypeSettingsChange('embeddingEnabled', v)}
				/>
			</div>
			<div class="grid grid-cols-2 gap-2">
				<div class="space-y-1">
					<Label class="text-[10px] text-muted-foreground">Dimensions</Label>
					<Input
						type="number"
						class="h-7 text-xs"
						value={embeddingDimension}
						onchange={(e) => onTypeSettingsChange('embeddingDimension', Number((e.currentTarget as HTMLInputElement).value))}
					/>
				</div>
				<div class="space-y-1">
					<Label class="text-[10px] text-muted-foreground">Timeout (s)</Label>
					<Input
						type="number"
						class="h-7 text-xs"
						min={10}
						max={600}
						value={embeddingTimeoutSeconds}
						onchange={(e) => onTypeSettingsChange('embeddingTimeoutSeconds', Number((e.currentTarget as HTMLInputElement).value))}
					/>
				</div>
			</div>
		</div>
	</div>
{:else if mt.key === 'Vision'}
	<div class="px-3 py-2.5 border-t {mt.border} {mt.bg}">
		<div class="flex items-center justify-between">
			<Label class="text-xs">Enable Vision</Label>
			<Switch
				checked={visionEnabled}
				onCheckedChange={(v) => onTypeSettingsChange('visionEnabled', v)}
			/>
		</div>
	</div>
{/if}
