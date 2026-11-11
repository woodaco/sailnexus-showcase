<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import { Server, CheckCircle, Activity, TrendingUp } from '@lucide/svelte';
	import { formatProxyNumber } from './proxyProviderHelpers';

	interface Props {
		total: number;
		enabled: number;
		totalRequests: number;
		avgSuccessRate: number;
	}
	let { total, enabled, totalRequests, avgSuccessRate }: Props = $props();
</script>

<div class="grid grid-cols-4 gap-4 mb-6">
	<Card.Root>
		<Card.Content class="pt-6">
			<div class="flex items-center justify-between">
				<div>
					<p class="text-sm text-muted-foreground">Total Providers</p>
					<p class="text-2xl font-bold">{total}</p>
				</div>
				<Server class="w-8 h-8 text-muted-foreground" />
			</div>
		</Card.Content>
	</Card.Root>
	<Card.Root>
		<Card.Content class="pt-6">
			<div class="flex items-center justify-between">
				<div>
					<p class="text-sm text-muted-foreground">Enabled</p>
					<p class="text-2xl font-bold text-green-600">{enabled}</p>
				</div>
				<CheckCircle class="w-8 h-8 text-green-600" />
			</div>
		</Card.Content>
	</Card.Root>
	<Card.Root>
		<Card.Content class="pt-6">
			<div class="flex items-center justify-between">
				<div>
					<p class="text-sm text-muted-foreground">Total Requests</p>
					<p class="text-2xl font-bold">{formatProxyNumber(totalRequests)}</p>
				</div>
				<Activity class="w-8 h-8 text-muted-foreground" />
			</div>
		</Card.Content>
	</Card.Root>
	<Card.Root>
		<Card.Content class="pt-6">
			<div class="flex items-center justify-between">
				<div>
					<p class="text-sm text-muted-foreground">Avg Success Rate</p>
					<p class="text-2xl font-bold">{avgSuccessRate.toFixed(1)}%</p>
				</div>
				<TrendingUp class="w-8 h-8 text-muted-foreground" />
			</div>
		</Card.Content>
	</Card.Root>
</div>
