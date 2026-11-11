<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';

	interface Props {
		open: boolean;
		currentPlanId: string | undefined;
		periodEnd: string | number | Date | undefined;
		onCancel: () => void;
		onConfirm: () => void;
	}
	let { open = $bindable(), currentPlanId, periodEnd, onCancel, onConfirm }: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md" data-testid="downgrade-dialog">
		<Dialog.Header>
			<Dialog.Title>Downgrade Plan</Dialog.Title>
			<Dialog.Description>
				Are you sure you want to downgrade your plan?
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-4 py-4">
			<div class="bg-yellow-50 dark:bg-yellow-900/20 border border-yellow-200 dark:border-yellow-800 rounded-lg p-4 space-y-2" data-testid="downgrade-warning">
				<p class="font-medium text-sm text-yellow-800 dark:text-yellow-200">Features you will lose:</p>
				<ul class="list-disc list-inside text-sm text-yellow-700 dark:text-yellow-300 space-y-1" data-testid="lost-features">
					{#if currentPlanId === 'enterprise'}
						<li>API access</li>
						<li>Custom integrations</li>
						<li>Custom scrapers</li>
						<li>Priority support</li>
					{:else}
						<li>AI recommendations</li>
						<li>CSV export</li>
						<li>SMS notifications</li>
					{/if}
				</ul>
			</div>

			<div data-testid="effective-date" class="text-sm text-muted-foreground">
				This change will be effective at the end of your current billing period
				({new Date(periodEnd || Date.now()).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })}).
				You keep your current plan's features until then, and nothing is refunded for the rest of this period.
			</div>
		</div>

		<Dialog.Footer class="flex-col sm:flex-row gap-2">
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button variant="destructive" onclick={onConfirm} data-testid="confirm-downgrade">
				Confirm Downgrade
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
