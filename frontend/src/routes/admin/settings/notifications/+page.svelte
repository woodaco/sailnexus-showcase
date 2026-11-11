<script lang="ts">
	import { onMount } from 'svelte';
	import {
		Bell,
		BellOff,
		ExternalLink,
		Mail,
		MessageSquare,
		RefreshCw,
		Send
	} from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError
	} from '$lib/components/admin/shell';
	import {
		getNotificationsStatus,
		sendTestEmail,
		sendTestSms,
		type ChannelStatus,
		type NotificationsStatus
	} from '$lib/services/adminNotificationsService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('NotificationsAdminPage');

	let status = $state<NotificationsStatus | null>(null);
	let loading = $state(true);
	let loadError = $state<string | null>(null);
	let testingEmail = $state(false);
	let testingSms = $state(false);
	let emailTo = $state('');
	let smsTo = $state('');

	async function load() {
		loading = true;
		loadError = null;
		try {
			status = await getNotificationsStatus();
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load status';
			log.error('load status failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(load);

	async function onTestEmail() {
		testingEmail = true;
		try {
			const result = await sendTestEmail(emailTo.trim() || undefined);
			if (result.success) {
				toastStore.success('Email queued', result.message);
			} else {
				toastStore.error('Email rejected', result.message);
			}
		} catch (err) {
			toastStore.error('Test email failed', err instanceof Error ? err.message : 'Unknown error');
		} finally {
			testingEmail = false;
		}
	}

	async function onTestSms() {
		testingSms = true;
		try {
			const result = await sendTestSms(smsTo.trim() || undefined);
			if (result.success) {
				toastStore.success('SMS queued', result.message);
			} else {
				toastStore.error('SMS rejected', result.message);
			}
		} catch (err) {
			toastStore.error('Test SMS failed', err instanceof Error ? err.message : 'Unknown error');
		} finally {
			testingSms = false;
		}
	}

	function tone(c: ChannelStatus): string {
		return c.configured
			? 'border-emerald-400/40 bg-emerald-500/10'
			: 'border-rose-400/40 bg-rose-500/10';
	}
</script>

<svelte:head>
	<title>Notifications — Admin</title>
</svelte:head>

<AdminPage
	title="Notifications"
	description="Channel status + test-send for email, SMS, and web push. Reaches the same IEmailService / ISmsService that handles user-facing notifications, so a green test here proves the wiring end-to-end."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Settings' },
		{ label: 'Notifications' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
			data-testid="notifications-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Reload
		</button>
	{/snippet}

	{#if loading && !status}
		<AdminLoading label="Inspecting channels…" />
	{:else if loadError}
		<AdminError title="Couldn't load channel status" message={loadError} onRetry={load} />
	{:else if status}
		<div class="flex flex-col gap-6" data-testid="notifications-page">
			<AdminSection title="Email" description="Transactional email — password reset, security alerts, verifications.">
				<div class="rounded-md border p-3 {tone(status.email)}">
					<div class="flex items-center gap-2">
						<Mail class="h-4 w-4 text-cyan-200" />
						<span class="font-medium text-cyan-100">{status.email.provider}</span>
						<span
							class="rounded border px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider {status
								.email.configured
								? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200'
								: 'border-rose-400/40 bg-rose-400/10 text-rose-200'}"
						>
							{status.email.configured ? 'configured' : 'not configured'}
						</span>
					</div>
					{#if status.email.detail}
						<p class="mt-1 text-xs text-cyan-300/70">{status.email.detail}</p>
					{/if}

					<div class="mt-3 flex flex-wrap items-end gap-2">
						<label class="flex-1 min-w-[200px] text-xs text-cyan-200">
							Send test to
							<input
								type="email"
								placeholder="(defaults to your admin email)"
								bind:value={emailTo}
								class="mt-1 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-50 placeholder-cyan-300/30 focus:border-cyan-400/60 focus:outline-none"
								data-testid="test-email-input"
							/>
						</label>
						<button
							type="button"
							class="inline-flex items-center gap-2 rounded-md border border-emerald-400/40 bg-emerald-500/20 px-3 py-1.5 text-sm font-medium text-emerald-100 hover:bg-emerald-500/30 disabled:opacity-40"
							onclick={onTestEmail}
							disabled={!status.email.configured || testingEmail}
							data-testid="test-email-button"
						>
							<Send class="h-3.5 w-3.5" />
							{testingEmail ? 'Sending…' : 'Send test email'}
						</button>
					</div>
				</div>
			</AdminSection>

			<AdminSection title="SMS" description="Twilio-backed SMS for 2FA codes and security alerts.">
				<div class="rounded-md border p-3 {tone(status.sms)}">
					<div class="flex items-center gap-2">
						<MessageSquare class="h-4 w-4 text-cyan-200" />
						<span class="font-medium text-cyan-100">{status.sms.provider}</span>
						<span
							class="rounded border px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider {status
								.sms.configured
								? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200'
								: 'border-rose-400/40 bg-rose-400/10 text-rose-200'}"
						>
							{status.sms.configured ? 'configured' : 'not configured'}
						</span>
					</div>
					{#if status.sms.detail}
						<p class="mt-1 text-xs text-cyan-300/70">{status.sms.detail}</p>
					{/if}

					<div class="mt-3 flex flex-wrap items-end gap-2">
						<label class="flex-1 min-w-[200px] text-xs text-cyan-200">
							Send test to
							<input
								type="tel"
								placeholder="(defaults to your admin phone)"
								bind:value={smsTo}
								class="mt-1 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-50 placeholder-cyan-300/30 focus:border-cyan-400/60 focus:outline-none"
								data-testid="test-sms-input"
							/>
						</label>
						<button
							type="button"
							class="inline-flex items-center gap-2 rounded-md border border-emerald-400/40 bg-emerald-500/20 px-3 py-1.5 text-sm font-medium text-emerald-100 hover:bg-emerald-500/30 disabled:opacity-40"
							onclick={onTestSms}
							disabled={!status.sms.configured || testingSms}
							data-testid="test-sms-button"
						>
							<Send class="h-3.5 w-3.5" />
							{testingSms ? 'Sending…' : 'Send test SMS'}
						</button>
					</div>
				</div>
			</AdminSection>

			<AdminSection title="Web push" description="Browser push notifications via VAPID. Subscription + template management lives on the dedicated push admin page.">
				<div class="rounded-md border p-3 {tone(status.webPush)}">
					<div class="flex items-center gap-2">
						{#if status.webPush.configured}
							<Bell class="h-4 w-4 text-cyan-200" />
						{:else}
							<BellOff class="h-4 w-4 text-cyan-200" />
						{/if}
						<span class="font-medium text-cyan-100">{status.webPush.provider}</span>
						<span
							class="rounded border px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider {status
								.webPush.configured
								? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200'
								: 'border-rose-400/40 bg-rose-400/10 text-rose-200'}"
						>
							{status.webPush.configured ? 'configured' : 'not configured'}
						</span>
					</div>

					<a
						href="/admin/push"
						class="mt-3 inline-flex items-center gap-1 text-xs text-cyan-300 hover:text-cyan-100"
						data-testid="webpush-admin-link"
					>
						Open web push admin <ExternalLink class="h-3 w-3" />
					</a>
				</div>
			</AdminSection>
		</div>
	{/if}
</AdminPage>
