<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { intervalShort } from '$lib/utils/billingInterval';

	/**
	 * S03 (FIND-083): an existing subscriber changes plan on their CURRENT Stripe
	 * subscription (PUT /api/subscription/update) — never through a second Checkout,
	 * which would start a second subscription billing beside the first.
	 */
	interface Props {
		open: boolean;
		currentPlanName: string;
		newPlanName: string;
		newPlanPrice: number | undefined;
		/** S05 (FIND-082): interval `newPlanPrice` is billed on (default month). */
		newPlanInterval?: string;
		isSubmitting: boolean;
		onCancel: () => void;
		onConfirm: () => void;
	}
	let {
		open = $bindable(),
		currentPlanName,
		newPlanName,
		newPlanPrice,
		newPlanInterval = 'month',
		isSubmitting,
		onCancel,
		onConfirm
	}: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md" data-testid="upgrade-dialog">
		<Dialog.Header>
			<Dialog.Title>Change to {newPlanName}</Dialog.Title>
			<Dialog.Description>
				You already have the {currentPlanName} plan. Your current subscription is switched to
				{newPlanName}{newPlanPrice !== undefined ? ` ($${newPlanPrice}/${intervalShort(newPlanInterval)})` : ''} — no new checkout
				and no second subscription.
			</Dialog.Description>
		</Dialog.Header>

		<div class="py-4 text-sm text-muted-foreground" data-testid="upgrade-proration-note">
			The change applies to your existing subscription and the prorated difference for the
			rest of this billing period is added to your next invoice.
		</div>

		<Dialog.Footer class="flex-col sm:flex-row gap-2">
			<Button variant="outline" onclick={onCancel} disabled={isSubmitting}>Cancel</Button>
			<Button onclick={onConfirm} disabled={isSubmitting} data-testid="confirm-upgrade">
				{isSubmitting ? 'Changing plan…' : `Switch to ${newPlanName}`}
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
