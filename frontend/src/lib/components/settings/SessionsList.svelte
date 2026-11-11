<script lang="ts">
	import { onMount } from 'svelte';
	import { apiService, type SessionInfoDto } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { Monitor, Smartphone, LogOut, ShieldCheck } from '@lucide/svelte';

	let sessions = $state<SessionInfoDto[]>([]);
	let isLoading = $state(true);
	let isRevokingAll = $state(false);
	let revokingId = $state<string | null>(null);
	let totalCount = $state(0);

	async function load() {
		isLoading = true;
		try {
			const result = await apiService.getSessions(1, 50);
			if (result.success && result.data) {
				sessions = result.data.items ?? [];
				totalCount = result.data.totalCount ?? sessions.length;
			} else {
				sessions = [];
				totalCount = 0;
				notifications.add({
					type: 'error',
					title: 'Failed to load sessions',
					message: result.error || 'Could not retrieve active sessions.',
					duration: 5000
				});
			}
		} catch (err) {
			logger.error('Failed to load sessions', err);
			notifications.add({
				type: 'error',
				title: 'Failed to load sessions',
				message: 'An unexpected error occurred.',
				duration: 5000
			});
		} finally {
			isLoading = false;
		}
	}

	async function revoke(id: string) {
		revokingId = id;
		try {
			const result = await apiService.revokeSession(id);
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Session revoked',
					message: 'The device has been signed out.',
					duration: 3000
				});
				await load();
			} else {
				notifications.add({
					type: 'error',
					title: 'Revoke failed',
					message: result.error || 'Could not revoke session.',
					duration: 5000
				});
			}
		} catch (err) {
			logger.error('Failed to revoke session', err);
			notifications.add({
				type: 'error',
				title: 'Revoke failed',
				message: 'An unexpected error occurred.',
				duration: 5000
			});
		} finally {
			revokingId = null;
		}
	}

	async function revokeAllOthers() {
		isRevokingAll = true;
		try {
			const result = await apiService.revokeAllSessions();
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Other sessions revoked',
					message: `${result.data?.revokedCount ?? 0} other session(s) signed out.`,
					duration: 3000
				});
				await load();
			} else {
				notifications.add({
					type: 'error',
					title: 'Revoke failed',
					message: result.error || 'Could not revoke sessions.',
					duration: 5000
				});
			}
		} catch (err) {
			logger.error('Failed to revoke all sessions', err);
			notifications.add({
				type: 'error',
				title: 'Revoke failed',
				message: 'An unexpected error occurred.',
				duration: 5000
			});
		} finally {
			isRevokingAll = false;
		}
	}

	function isMobileDevice(s: SessionInfoDto): boolean {
		const lbl = (s.deviceLabel || '').toLowerCase();
		return lbl.includes('iphone') || lbl.includes('ipad') || lbl.includes('android');
	}

	function formatDate(iso: string): string {
		try {
			return new Date(iso).toLocaleString();
		} catch {
			return iso;
		}
	}

	const otherSessionsCount = $derived(sessions.filter((s) => !s.isCurrent).length);

	onMount(() => {
		void load();
	});
</script>

<Card class="mt-6">
	<div class="flex items-start justify-between gap-4 mb-4">
		<div>
			<h3 class="text-lg font-semibold text-neutral-900 dark:text-white">
				Active Sessions
			</h3>
			<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
				Devices currently signed in to your account. Revoke any session you
				don't recognize.
			</p>
		</div>
		<Button
			onclick={revokeAllOthers}
			variant="outline"
			disabled={isRevokingAll || isLoading || otherSessionsCount === 0}
			loading={isRevokingAll}
			loadingText="Revoking..."
			icon={LogOut}
			iconPosition="left"
			data-testid="revoke-all-other-sessions-btn"
		>
			Revoke all other sessions
		</Button>
	</div>

	{#if isLoading}
		<div class="flex justify-center py-8" data-testid="sessions-loading">
			<LoadingSpinner />
		</div>
	{:else if sessions.length === 0}
		<p class="text-sm text-neutral-500 dark:text-neutral-400 py-4" data-testid="sessions-empty">
			No active sessions found.
		</p>
	{:else}
		<ul class="divide-y divide-neutral-200 dark:divide-neutral-700" data-testid="sessions-list">
			{#each sessions as session (session.id)}
				{@const Icon = isMobileDevice(session) ? Smartphone : Monitor}
				<li
					class="py-4 flex items-start gap-4"
					data-testid="session-row"
					data-session-id={session.id}
					data-is-current={session.isCurrent ? 'true' : 'false'}
				>
					<div
						class="flex-none w-10 h-10 rounded-full bg-neutral-100 dark:bg-neutral-800 flex items-center justify-center text-neutral-600 dark:text-neutral-300"
						aria-hidden="true"
					>
						<Icon class="w-5 h-5" />
					</div>
					<div class="flex-1 min-w-0">
						<div class="flex items-center gap-2 flex-wrap">
							<span class="font-medium text-neutral-900 dark:text-white">
								{session.deviceLabel}
							</span>
							{#if session.isCurrent}
								<span
									class="inline-flex items-center gap-1 text-xs px-2 py-0.5 rounded-full bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-200"
									data-testid="session-current-badge"
								>
									<ShieldCheck class="w-3 h-3" />
									This device
								</span>
							{/if}
						</div>
						<div class="text-xs text-neutral-500 dark:text-neutral-400 mt-1 space-y-0.5">
							{#if session.ipAddress}
								<div>IP: <span class="font-mono">{session.ipAddress}</span></div>
							{/if}
							{#if session.location}
								<div>Location: {session.location}</div>
							{/if}
							<div>Signed in: {formatDate(session.createdAt)}</div>
							<div>Last active: {formatDate(session.lastActivity)}</div>
						</div>
					</div>
					<div class="flex-none">
						{#if !session.isCurrent}
							<Button
								onclick={() => revoke(session.id)}
								variant="outline"
								size="sm"
								disabled={revokingId === session.id}
								loading={revokingId === session.id}
								loadingText="Revoking..."
								data-testid="revoke-session-btn"
							>
								Revoke
							</Button>
						{/if}
					</div>
				</li>
			{/each}
		</ul>
		{#if totalCount > sessions.length}
			<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-2">
				Showing {sessions.length} of {totalCount} sessions.
			</p>
		{/if}
	{/if}
</Card>
