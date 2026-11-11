<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { PieChart } from '@lucide/svelte';
	import { formatCurrency } from '$lib/types/llmUsage';

	interface ModelRow {
		providerId: string | number;
		modelId: string;
		providerName: string;
		totalCost: number;
		cost24h: number;
		requests24h: number;
		estMonthly: number;
	}

	interface Props {
		modelRows: ModelRow[];
		rangeDays: number;
	}

	let { modelRows, rangeDays }: Props = $props();
</script>

<Card>
	<CardHeader>
		<CardTitle class="text-lg flex items-center gap-2">
			<PieChart class="h-5 w-5" />
			Cost by Model
		</CardTitle>
		<CardDescription>
			Per-model breakdown, sorted by cost (highest first). Est. Monthly projects the selected range to a 30-day window.
		</CardDescription>
	</CardHeader>
	<CardContent>
		<div class="overflow-x-auto">
			<table class="w-full text-sm">
				<thead>
					<tr class="border-b">
						<th class="text-left py-2 px-3 font-medium">Model</th>
						<th class="text-left py-2 px-3 font-medium">Provider</th>
						<th class="text-right py-2 px-3 font-medium">Requests (24h)</th>
						<th class="text-right py-2 px-3 font-medium">Cost (24h)</th>
						<th class="text-right py-2 px-3 font-medium">Cost ({rangeDays}d)</th>
						<th class="text-right py-2 px-3 font-medium">Est. Monthly</th>
					</tr>
				</thead>
				<tbody>
					{#each modelRows.slice(0, 10) as model (model.providerId + '::' + model.modelId)}
						<tr class="border-b hover:bg-muted/30">
							<td class="py-2 px-3 font-mono text-xs">{model.modelId}</td>
							<td class="py-2 px-3">{model.providerName}</td>
							<td class="py-2 px-3 text-right">{model.requests24h.toLocaleString()}</td>
							<td class="py-2 px-3 text-right">{formatCurrency(model.cost24h, 4)}</td>
							<td class="py-2 px-3 text-right">{formatCurrency(model.totalCost, 4)}</td>
							<td class="py-2 px-3 text-right font-medium">{formatCurrency(model.estMonthly, 2)}</td>
						</tr>
					{/each}
				</tbody>
			</table>
			{#if modelRows.length > 10}
				<p class="text-center text-sm text-muted-foreground mt-4">
					Showing top 10 of {modelRows.length} models
				</p>
			{/if}
		</div>
	</CardContent>
</Card>
