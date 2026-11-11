<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { intervalShort } from '$lib/utils/billingInterval';

	interface PlanOption {
		id: string;
		name: string;
		price: number;
		/** S05 (FIND-082): interval `price` is billed on (default month). */
		interval?: string;
		features: string[];
	}

	interface Props {
		open: boolean;
		plans: PlanOption[];
		currentPlanId: string | undefined;
		onSelectPlan: (planId: string) => void;
	}
	let { open = $bindable(), plans, currentPlanId, onSelectPlan }: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md" data-testid="change-plan-dialog">
		<Dialog.Header>
			<Dialog.Title>Change Plan</Dialog.Title>
			<Dialog.Description>
				Select a new plan for your subscription.
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-3 py-4" data-testid="plan-selection" role="radiogroup" aria-label="Select a plan">
			{#each plans as planOption}
				<button
					type="button"
					class="w-full text-left p-4 rounded-lg border transition-colors
						{currentPlanId === planOption.id ? 'border-primary bg-primary/5' : 'border-input hover:border-primary/50'}"
					data-plan={planOption.id}
					data-testid="plan-option-{planOption.id}"
					onclick={() => onSelectPlan(planOption.id)}
				>
					<div class="flex justify-between items-center">
						<div>
							<span class="font-medium">{planOption.name}</span>
							{#if currentPlanId === planOption.id}
								<Badge variant="outline" class="ml-2 text-xs">Current</Badge>
							{/if}
						</div>
						<span class="text-sm font-medium" data-testid="plan-option-price-{planOption.id}">${planOption.price}/{intervalShort(planOption.interval)}</span>
					</div>
					<p class="text-xs text-muted-foreground mt-1">{planOption.features.slice(0, 2).join(', ')}</p>
				</button>
			{/each}
		</div>

		<Dialog.Footer>
			<Button variant="outline" onclick={() => (open = false)}>Cancel</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
