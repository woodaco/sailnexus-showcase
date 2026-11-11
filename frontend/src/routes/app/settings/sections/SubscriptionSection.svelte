<script lang="ts">
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { Crown, Check, Zap, ArrowRight } from '@lucide/svelte';

	type SubscriptionData = {
		plan?: string;
		status?: string;
		renewsOn?: string;
		features?: string[];
	} | null;

	type Props = {
		loading: boolean;
		data: SubscriptionData;
		onNavigate: (path: string) => void;
	};

	let { loading, data, onNavigate }: Props = $props();
</script>

{#if loading}
	<Card>
		<div class="flex items-center justify-center py-12">
			<LoadingSpinner size="lg" />
		</div>
	</Card>
{:else}
	<Card>
		<div class="flex items-center justify-between mb-6">
			<h2 class="text-xl font-semibold text-neutral-900 dark:text-white" data-testid="subscription-heading">
				Subscription
			</h2>
			{#if data?.plan && data.plan !== 'free' && data.plan !== 'Free'}
				<span
					class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-gradient-to-r from-ocean-500 to-seafoam-500 text-white"
				>
					<Crown class="w-4 h-4 mr-1" />
					Premium Member
				</span>
			{/if}
		</div>

		<div
			class="mb-6 p-6 rounded-lg bg-gradient-to-br from-ocean-50 to-seafoam-50 dark:from-ocean-950 dark:to-seafoam-950 border border-ocean-200 dark:border-ocean-800 hover:shadow-md transition-shadow duration-300"
		>
			<div class="flex items-center justify-between mb-4">
				<div>
					<h3
						class="text-lg font-semibold text-neutral-900 dark:text-white capitalize"
						data-testid="current-plan-name"
					>
						{data?.plan || 'Free'} Plan
					</h3>
					{#if data?.status}
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
							Status:
							<span
								class="capitalize {data.status === 'active'
									? 'text-seafoam-600 dark:text-seafoam-400'
									: 'text-neutral-500'}">{data.status}</span
							>
						</p>
					{/if}
					{#if data?.renewsOn}
						<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
							Renews on: {new Date(data.renewsOn).toLocaleDateString()}
						</p>
					{/if}
				</div>
				{#if data?.plan === 'free' || data?.plan === 'Free' || data?.plan === 'basic' || data?.plan === 'Basic'}
					<Button variant="primary" icon={Zap} iconPosition="left" onclick={() => onNavigate('/pricing')}>
						Upgrade Plan
					</Button>
				{/if}
			</div>
		</div>

		<div>
			<h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-4">Plan Features</h3>
			{#if data?.features && data.features.length > 0}
				<div class="grid gap-3">
					{#each data.features as feature}
						<div
							class="flex items-start space-x-3 p-3 rounded-lg bg-card dark:bg-neutral-800 border border-border dark:border-neutral-700 hover:shadow-md transition-shadow duration-300"
						>
							<div class="flex-shrink-0 mt-0.5">
								<div
									class="w-5 h-5 rounded-full bg-seafoam-100 dark:bg-seafoam-900 flex items-center justify-center"
								>
									<Check class="w-3 h-3 text-seafoam-600 dark:text-seafoam-400" />
								</div>
							</div>
							<p class="text-neutral-700 dark:text-neutral-300 text-sm leading-relaxed">{feature}</p>
						</div>
					{/each}
				</div>
			{:else}
				<p class="text-neutral-500 dark:text-neutral-400 text-sm">No features available</p>
			{/if}
		</div>

		{#if data?.plan === 'free' || data?.plan === 'Free'}
			<div class="mt-6 p-6 rounded-lg bg-gradient-to-r from-ocean-500 to-seafoam-500 text-white">
				<div class="flex items-start justify-between">
					<div>
						<h4 class="text-lg font-semibold mb-2">Unlock Premium Features</h4>
						<p class="text-ocean-50 text-sm mb-4">
							Get unlimited searches, advanced AI recommendations, market intelligence reports, and more.
						</p>
						<Button
							variant="secondary"
							class="bg-white text-ocean-600 hover:bg-ocean-50"
							onclick={() => onNavigate('/pricing')}
						>
							View All Plans
							<ArrowRight class="w-4 h-4 ml-2" />
						</Button>
					</div>
					<Crown class="w-12 h-12 opacity-20" />
				</div>
			</div>
		{/if}

		{#if data?.plan !== 'free' && data?.plan !== 'Free'}
			<div class="mt-6 pt-6 border-t border-border dark:border-neutral-800">
				<h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-4">Manage Subscription</h3>
				<div class="space-y-3">
					<Button
						variant="link"
						class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300"
						onclick={() => onNavigate('/app/billing')}
					>
						Update Payment Method
					</Button>
					<div>
						<Button
							variant="link"
							class="text-red-600 hover:text-red-700 dark:hover:text-red-300"
							onclick={() => onNavigate('/app/billing')}
						>
							Cancel Subscription
						</Button>
						<p class="text-sm text-neutral-500 dark:text-neutral-400 mt-1">
							Your subscription will remain active until the end of the current billing period
						</p>
					</div>
				</div>
			</div>
		{/if}
	</Card>
{/if}
