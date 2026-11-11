<script lang="ts">
	import { Check, Loader2 } from '@lucide/svelte';
	import apiService from '$lib/services/apiService';
	import type { AlertSubscription } from '$lib/services/apiService';

	interface Props {
		alert: AlertSubscription;
		onUpdate?: (alert: AlertSubscription) => void;
	}

	let { alert, onUpdate }: Props = $props();

	// The new alert system stores notification preferences as a JSON blob in
	// `preferencesOverrideJson`. The matcher merges this on top of per-Kind and
	// global preferences at dispatch time. We surface a single active/paused
	// toggle here — channel/frequency editing requires a richer per-Kind UI.
	let isActive = $derived(!alert.pausedUntil || new Date(alert.pausedUntil).getTime() < Date.now());
	let saving = $state(false);
	let saved = $state(false);

	async function toggle() {
		saving = true;
		saved = false;
		try {
			const response = isActive
				? await apiService.pauseAlertSubscription(alert.id)
				: await apiService.resumeAlertSubscription(alert.id);
			if (response.success && response.data) {
				onUpdate?.(response.data);
				saved = true;
				setTimeout(() => (saved = false), 2000);
			}
		} finally {
			saving = false;
		}
	}
</script>

<div
	class="border-t border-neutral-200 dark:border-neutral-700 pt-4 mt-4 space-y-4"
	data-testid="inline-config"
>
	<div>
		<label class="flex items-center justify-between gap-3 cursor-pointer">
			<span class="text-sm font-medium text-neutral-700 dark:text-neutral-300">
				{isActive ? 'Active — receiving notifications' : 'Paused — no notifications'}
			</span>
			<button
				type="button"
				role="switch"
				aria-checked={isActive}
				aria-label={isActive ? 'Pause alert' : 'Resume alert'}
				onclick={toggle}
				disabled={saving}
				class="relative inline-flex h-5 w-10 shrink-0 rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none focus:ring-2 focus:ring-ocean-500 focus:ring-offset-2 dark:focus:ring-offset-neutral-900 {isActive ? 'bg-ocean-600' : 'bg-neutral-300 dark:bg-neutral-600'}"
				data-testid="active-toggle"
			>
				<span
					class="pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow ring-0 transition duration-200 ease-in-out {isActive ? 'translate-x-5' : 'translate-x-0'}"
				></span>
			</button>
		</label>
	</div>

	<div class="flex items-center justify-end h-5">
		{#if saving}
			<span class="flex items-center gap-1 text-xs text-neutral-500 dark:text-neutral-400">
				<Loader2 class="w-3 h-3 animate-spin" />
				Saving...
			</span>
		{:else if saved}
			<span class="flex items-center gap-1 text-xs text-green-600 dark:text-green-400">
				<Check class="w-3 h-3" />
				Saved
			</span>
		{/if}
	</div>
</div>
