<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Server, CheckCircle, Activity, Zap } from '@lucide/svelte';

	interface Props {
		totalServers: number;
		healthyServers: number;
		enabledServers: number;
		totalRequests: number;
	}

	let { totalServers, healthyServers, enabledServers, totalRequests }: Props = $props();
</script>

<div class="grid grid-cols-4 gap-4">
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
					<Server class="h-5 w-5 text-blue-600 dark:text-blue-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Total Servers</p>
					<p class="text-2xl font-bold">{totalServers}</p>
				</div>
			</div>
		</CardContent>
	</Card>
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
					<CheckCircle class="h-5 w-5 text-green-600 dark:text-green-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Healthy</p>
					<p class="text-2xl font-bold">{healthyServers} / {totalServers}</p>
				</div>
			</div>
		</CardContent>
	</Card>
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
					<Activity class="h-5 w-5 text-purple-600 dark:text-purple-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Enabled</p>
					<p class="text-2xl font-bold">{enabledServers} / {totalServers}</p>
				</div>
			</div>
		</CardContent>
	</Card>
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-orange-100 dark:bg-orange-900/30 rounded-lg">
					<Zap class="h-5 w-5 text-orange-600 dark:text-orange-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Total Requests</p>
					<p class="text-2xl font-bold">{totalRequests.toLocaleString()}</p>
				</div>
			</div>
		</CardContent>
	</Card>
</div>
