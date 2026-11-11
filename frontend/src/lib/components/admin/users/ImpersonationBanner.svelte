<script lang="ts">
	import { authStore } from '$lib/stores/authStore.svelte';
	import { goto } from '$app/navigation';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { ShieldAlert, LogOut } from '@lucide/svelte';

	let stopping = $state(false);

	async function handleStop() {
		stopping = true;
		try {
			const result = await authStore.endImpersonation();
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Impersonation ended',
					message: 'You are now back to your admin session.',
					duration: 3000
				});
				await goto('/admin/users');
			} else {
				notifications.add({
					type: 'error',
					title: 'Could not stop impersonation',
					message: result.error ?? 'Please log in again.',
					duration: 5000
				});
				await goto('/login');
			}
		} finally {
			stopping = false;
		}
	}
</script>

{#if authStore.isImpersonating}
	<div
		role="alert"
		aria-live="assertive"
		class="sticky top-0 z-50 w-full bg-amber-600 text-white shadow-md"
		data-testid="impersonation-banner"
	>
		<div class="mx-auto flex max-w-7xl items-center justify-between gap-3 px-4 py-2">
			<div class="flex items-center gap-2 text-sm font-medium">
				<ShieldAlert class="h-4 w-4 shrink-0" aria-hidden="true" />
				<span>
					Impersonating
					<span class="font-semibold" data-testid="impersonated-email">
						{authStore.impersonatedEmail ?? authStore.impersonatedUserId ?? 'user'}
					</span>
				</span>
			</div>
			<button
				type="button"
				onclick={handleStop}
				disabled={stopping}
				class="inline-flex items-center gap-1 rounded-md bg-white px-3 py-1 text-sm font-medium text-amber-800 hover:bg-amber-50 disabled:opacity-60"
				data-testid="stop-impersonation"
			>
				<LogOut class="h-3 w-3" aria-hidden="true" />
				{stopping ? 'Stopping…' : 'Stop impersonating'}
			</button>
		</div>
	</div>
{/if}
