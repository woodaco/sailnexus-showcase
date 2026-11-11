<script lang="ts">
	import Card from '$lib/components/ui/Card.svelte';
	import Toggle from '$lib/components/ui/Toggle.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import DeviceManager from '$lib/components/notifications/DeviceManager.svelte';
	import WebPushSubscriber from '$lib/components/notifications/WebPushSubscriber.svelte';

	type NotificationSettings = {
		priceAlerts: boolean;
		newListings: boolean;
		marketUpdates: boolean;
		weeklyDigest: boolean;
		emailFrequency: 'immediate' | 'daily' | 'weekly';
	};

	type Props = {
		emailNotificationsEnabled: boolean;
		pushNotificationsEnabled: boolean;
		notifications: NotificationSettings;
		emailFrequencies: { value: string; label: string }[];
	};

	let {
		emailNotificationsEnabled = $bindable(),
		pushNotificationsEnabled = $bindable(),
		notifications = $bindable(),
		emailFrequencies
	}: Props = $props();
</script>

<div data-testid="notifications-section">
	<Card>
		<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Notification Preferences</h2>

		<div class="space-y-6">
			<div>
				<h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-4">Notification Channels</h3>

				<div class="space-y-4">
					<Toggle
						label="Email Notifications"
						description="Receive notifications via email"
						bind:checked={emailNotificationsEnabled}
						data-testid="toggle-email-notifications"
					/>

					<Toggle
						label="Push Notifications"
						description="Receive push notifications on your devices"
						bind:checked={pushNotificationsEnabled}
						data-testid="toggle-push-notifications"
					/>
				</div>

				<div class="mt-4 p-4 rounded-lg border border-neutral-200 dark:border-neutral-700">
					<WebPushSubscriber />
				</div>
			</div>

			<div>
				<h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-4">Email Notification Types</h3>

				<div class="space-y-4" data-testid="notification-toggles">
					<Toggle
						label="Price Drop Alerts"
						description="Get notified when boats you're watching drop in price"
						bind:checked={notifications.priceAlerts}
						data-testid="toggle-price-alerts"
					/>

					<Toggle
						label="New Listings"
						description="Receive alerts for new boats matching your saved searches"
						bind:checked={notifications.newListings}
						data-testid="toggle-new-listings"
					/>

					<Toggle
						label="Market Updates"
						description="Monthly insights about the sailboat market"
						bind:checked={notifications.marketUpdates}
						data-testid="toggle-market-updates"
					/>

					<Toggle
						label="Weekly Digest"
						description="Summary of new listings and price changes"
						bind:checked={notifications.weeklyDigest}
						data-testid="toggle-weekly-digest"
					/>
				</div>
			</div>

			<Select
				label="Email Frequency"
				bind:value={notifications.emailFrequency}
				options={emailFrequencies}
				fullWidth
				onchange={(value) => (notifications.emailFrequency = value as 'immediate' | 'daily' | 'weekly')}
				data-testid="email-frequency"
			/>
		</div>
	</Card>

	<Card class="mt-6">
		<DeviceManager />
	</Card>
</div>
