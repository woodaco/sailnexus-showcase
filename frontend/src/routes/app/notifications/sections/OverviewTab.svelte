<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Plus, AlertTriangle, Smartphone, Mail, Clock } from '@lucide/svelte';

	type PriceAlert = {
		name?: string;
		kindLabel?: string;
		matchCount: number;
		isActive: boolean;
		pausedUntil?: string | null;
		lastMatchedAt?: string | null;
		createdAt: string;
	};

	type Props = {
		priceAlerts: PriceAlert[];
		btnPressFx: string;
		formatNextCheck: (alert: PriceAlert, isPaused: boolean) => string;
		onManageAlerts: () => void;
		onAddDevice: () => void;
	};

	let {
		priceAlerts,
		btnPressFx,
		formatNextCheck,
		onManageAlerts,
		onAddDevice
	}: Props = $props();
</script>

<div class="mt-6">
	<div class="grid gap-6 md:grid-cols-2 lg:grid-cols-3" data-testid="notifications-overview-stats">
		<Card.Root class="hover:shadow-md transition-shadow duration-300" data-testid="notifications-quick-actions">
			<Card.Header>
				<Card.Title class="flex items-center space-x-2">
					<Plus class="h-5 w-5" />
					<span>Quick Actions</span>
				</Card.Title>
				<Card.Description>Create new alerts and manage settings</Card.Description>
			</Card.Header>
			<Card.Content class="space-y-3">
				<Button.Root class={`w-full ${btnPressFx}`} onclick={onManageAlerts}>
					<AlertTriangle class="h-4 w-4 mr-2" />
					Manage Price Alerts
				</Button.Root>
				<Button.Root variant="outline" class={`w-full ${btnPressFx}`} onclick={onAddDevice}>
					<Smartphone class="h-4 w-4 mr-2" />
					Add Device
				</Button.Root>
			</Card.Content>
		</Card.Root>

		<Card.Root>
			<Card.Header>
				<Card.Title>Recent Price Alerts</Card.Title>
				<Card.Description>Your most recent price alert activity</Card.Description>
			</Card.Header>
			<Card.Content>
				{#if !priceAlerts || !Array.isArray(priceAlerts) || priceAlerts.length === 0}
					<div class="text-center py-8 text-muted-foreground">
						<AlertTriangle class="h-12 w-12 mx-auto mb-2 opacity-50" />
						<p>No price alerts created yet</p>
						<p class="text-sm">Create your first alert to get started</p>
					</div>
				{:else}
					<div class="space-y-3">
						{#each priceAlerts.slice(0, 3) as alert}
							{@const isPaused = !!(alert.pausedUntil && new Date(alert.pausedUntil).getTime() > Date.now())}
							{@const nextCheckLabel = formatNextCheck(alert, isPaused)}
							<div
								class="flex items-center justify-between p-3 border rounded-lg hover:bg-muted/50 hover:shadow-sm transition-all duration-200"
							>
								<div>
									<p class="font-medium">{alert.name || alert.kindLabel || 'Alert'}</p>
									<p class="text-sm text-muted-foreground">
										{alert.kindLabel}
										{#if alert.matchCount > 0} • {alert.matchCount} matches{/if}
									</p>
									<p
										class="text-xs text-muted-foreground mt-0.5 flex items-center gap-1"
										title="Estimated time of the next scheduled alert evaluation. Alerts are evaluated on a periodic backend sweep — actual timing may vary."
									>
										<Clock class="h-3 w-3" />
										<span>Next check: {nextCheckLabel}</span>
									</p>
								</div>
								<Badge variant={isPaused ? 'secondary' : undefined}>
									{isPaused ? 'Paused' : 'Active'}
								</Badge>
							</div>
						{/each}
					</div>
				{/if}
			</Card.Content>
		</Card.Root>

		<Card.Root>
			<Card.Header>
				<Card.Title>Notification Status</Card.Title>
				<Card.Description>Current system health and connectivity</Card.Description>
			</Card.Header>
			<Card.Content class="space-y-4">
				<div class="flex items-center justify-between">
					<span class="flex items-center space-x-2">
						<Mail class="h-4 w-4" />
						<span>Email Service</span>
					</span>
					<Badge variant="secondary">Configured</Badge>
				</div>
				<div class="flex items-center justify-between">
					<span class="flex items-center space-x-2">
						<Smartphone class="h-4 w-4" />
						<span>Push Service</span>
					</span>
					<Badge variant="secondary">Configured</Badge>
				</div>
			</Card.Content>
		</Card.Root>
	</div>
</div>
