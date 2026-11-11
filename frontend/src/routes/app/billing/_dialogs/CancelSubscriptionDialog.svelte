<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Alert from '$lib/components/ui/alert';
	import { Button } from '$lib/components/ui/button';
	import { AlertCircle } from '@lucide/svelte';

	interface Props {
		open: boolean;
		cancelReason: string;
		isCanceling: boolean;
		onAcceptOffer: () => void;
		onConfirm: () => void;
	}
	let {
		open = $bindable(),
		cancelReason = $bindable(),
		isCanceling,
		onAcceptOffer,
		onConfirm
	}: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md" data-testid="cancellation-dialog">
		<Dialog.Header>
			<Dialog.Title>Cancel Subscription</Dialog.Title>
			<Dialog.Description>
				Are you sure you want to cancel your subscription? You'll continue to have access until the end of your current billing period.
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-4 py-4">
			<div data-testid="cancellation-losses-list">
				<Alert.Root variant="destructive">
					<AlertCircle class="h-4 w-4" />
					<Alert.Title>What you'll lose</Alert.Title>
					<Alert.Description>
						<ul class="list-disc list-inside mt-2 text-sm">
							<li>Access to premium features</li>
							<li>Price alerts beyond free tier limit</li>
							<li>Custom scrapers</li>
							<li>Priority support</li>
						</ul>
					</Alert.Description>
				</Alert.Root>
			</div>

			<div class="bg-primary/5 border border-primary/20 rounded-lg p-4 space-y-2" data-testid="retention-offer">
				<p class="font-medium text-sm">Before you go - here's a special offer!</p>
				<p class="text-sm text-muted-foreground">
					Stay with us and get 30% off your next 3 months, or enjoy 1 free month on us.
				</p>
				<Button size="sm" variant="outline" onclick={onAcceptOffer} data-testid="accept-offer">
					Accept Offer & Stay
				</Button>
			</div>

			<div class="space-y-2">
				<label for="cancel-reason" class="text-sm font-medium">
					Why are you canceling? (optional)
				</label>
				<textarea
					id="cancel-reason"
					bind:value={cancelReason}
					placeholder="Let us know how we can improve..."
					class="w-full min-h-[100px] px-3 py-2 text-sm border rounded-md bg-background resize-none focus:outline-none focus:ring-2 focus:ring-ring"
					name="reason"
				></textarea>
			</div>
		</div>

		<Dialog.Footer class="flex-col sm:flex-row gap-2">
			<Button variant="outline" onclick={() => (open = false)} disabled={isCanceling} data-testid="keep-subscription">
				Keep My Subscription
			</Button>
			<Button variant="destructive" onclick={onConfirm} disabled={isCanceling} data-testid="confirm-cancel">
				{#if isCanceling}
					<div class="w-4 h-4 border-2 border-current border-t-transparent rounded-full animate-spin mr-2"></div>
				{/if}
				Cancel Subscription
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
