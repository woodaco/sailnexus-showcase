<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import * as Switch from '$lib/components/ui/switch';
	import * as Select from '$lib/components/ui/select';
	import * as Input from '$lib/components/ui/input';
	import * as Label from '$lib/components/ui/label';
	import * as Separator from '$lib/components/ui/separator';
	import { Mail, Smartphone, Clock, Save, Bell } from '@lucide/svelte';
	import type { NotificationSettings } from '$lib/stores/notificationStore.svelte';

	type Props = {
		localSettings: NotificationSettings | null;
		isLoading: boolean;
		btnPressFx: string;
		frequencyOptions: { value: string; label: string }[];
		timeZones: { value: string; label: string }[];
		onSave: () => void;
	};

	let {
		localSettings = $bindable(),
		isLoading,
		btnPressFx,
		frequencyOptions,
		timeZones,
		onSave
	}: Props = $props();
</script>

<div class="mt-6">
	{#if !localSettings}
		<div class="flex items-center justify-center h-48">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
		</div>
	{:else}
		<div class="grid gap-6">
			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center space-x-2">
						<Bell class="h-5 w-5" />
						<span>Notification Categories</span>
					</Card.Title>
					<Card.Description>
						Choose which kinds of alerts you receive. Turning one off stops those
						notifications from being sent across every channel.
					</Card.Description>
				</Card.Header>
				<Card.Content class="space-y-4">
					<div class="flex items-center justify-between">
						<div>
							<Label.Root for="cat-price">Price Alerts</Label.Root>
							<p class="text-sm text-muted-foreground">
								Price drops on watched boats and high-value deals.
							</p>
						</div>
						<Switch.Root id="cat-price" bind:checked={localSettings.priceAlerts} />
					</div>
					<div class="flex items-center justify-between">
						<div>
							<Label.Root for="cat-new">New Listings</Label.Root>
							<p class="text-sm text-muted-foreground">
								Saved-search matches and boats similar to your favorites.
							</p>
						</div>
						<Switch.Root id="cat-new" bind:checked={localSettings.newListings} />
					</div>
					<div class="flex items-center justify-between">
						<div>
							<Label.Root for="cat-market">Market Updates</Label.Root>
							<p class="text-sm text-muted-foreground">
								Market trend and segment-movement alerts.
							</p>
						</div>
						<Switch.Root id="cat-market" bind:checked={localSettings.marketUpdates} />
					</div>
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center space-x-2">
						<Mail class="h-5 w-5" />
						<span>Email Notifications</span>
					</Card.Title>
					<Card.Description>Configure email notification preferences to avoid spam</Card.Description>
				</Card.Header>
				<Card.Content class="space-y-4">
					<div class="flex items-center justify-between">
						<Label.Root for="email-enabled">Enable Email Notifications</Label.Root>
						<Switch.Root id="email-enabled" bind:checked={localSettings.emailPreferences.enabled} />
					</div>

					{#if localSettings.emailPreferences?.enabled}
						<Separator.Root />

						<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
							<div class="space-y-2">
								<Label.Root for="email-frequency">Email Frequency</Label.Root>
								<Select.Root bind:value={localSettings.emailFrequency} name="email-frequency" type="single">
									<Select.Trigger>
										<span class="data-[placeholder]:text-muted-foreground">
											{localSettings.emailFrequency || 'Select frequency'}
										</span>
									</Select.Trigger>
									<Select.Content>
										{#each frequencyOptions as option}
											<Select.Item value={option.value}>{option.label}</Select.Item>
										{/each}
									</Select.Content>
								</Select.Root>
							</div>
						</div>
						{/if}
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center space-x-2">
						<Smartphone class="h-5 w-5" />
						<span>Push Notifications</span>
					</Card.Title>
					<Card.Description>Real-time notifications on your devices</Card.Description>
				</Card.Header>
				<Card.Content class="space-y-4">
					<div class="flex items-center justify-between">
						<Label.Root for="push-enabled">Enable Push Notifications</Label.Root>
						<Switch.Root id="push-enabled" bind:checked={localSettings.pushPreferences.enabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Header>
					<Card.Title class="flex items-center space-x-2">
						<Clock class="h-5 w-5" />
						<span>Quiet Hours</span>
					</Card.Title>
					<Card.Description>Set times when you don't want to receive notifications</Card.Description>
				</Card.Header>
				<Card.Content class="space-y-4">
					<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
						<div class="space-y-2">
							<Label.Root for="quiet-start">Start Time</Label.Root>
							<Input.Root id="quiet-start" type="time" bind:value={localSettings.quietHoursStart} />
						</div>

						<div class="space-y-2">
							<Label.Root for="quiet-end">End Time</Label.Root>
							<Input.Root id="quiet-end" type="time" bind:value={localSettings.quietHoursEnd} />
						</div>

						<div class="space-y-2">
							<Label.Root for="timezone">Time Zone</Label.Root>
							<Select.Root bind:value={localSettings.timeZone} name="timezone" type="single">
								<Select.Trigger>
									<span class="data-[placeholder]:text-muted-foreground">
										{localSettings.timeZone || 'Select timezone'}
									</span>
								</Select.Trigger>
								<Select.Content>
									{#each timeZones as tz}
										<Select.Item value={tz.value}>{tz.label}</Select.Item>
									{/each}
								</Select.Content>
							</Select.Root>
						</div>
					</div>
				</Card.Content>
			</Card.Root>

			<div class="flex justify-end">
				<Button.Root
					onclick={onSave}
					disabled={isLoading}
					class={`min-w-32 ${btnPressFx}`}
					data-testid="notifications-save-settings"
				>
					{#if isLoading}
						<div class="animate-spin rounded-full h-4 w-4 border-b-2 border-white mr-2"></div>
					{:else}
						<Save class="h-4 w-4 mr-2" />
					{/if}
					Save Settings
				</Button.Root>
			</div>
		</div>
	{/if}
</div>
