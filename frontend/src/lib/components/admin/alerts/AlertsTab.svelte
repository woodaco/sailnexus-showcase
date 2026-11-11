<script lang="ts">
	import {
		type ActiveAlert,
		getSeverityStyles,
		getAlertIcon,
		formatAlertTime,
		getSourceLabel
	} from './alertTypes';

	interface Props {
		allAlerts: ActiveAlert[];
		displayAlerts: ActiveAlert[];
		showOnlyCritical: boolean;
		dismissing: Record<number, boolean>;
		onToggleCritical: () => void;
		onDismiss: (id: number) => void;
	}

	let {
		allAlerts,
		displayAlerts,
		showOnlyCritical,
		dismissing,
		onToggleCritical,
		onDismiss
	}: Props = $props();
</script>

{#if allAlerts.length > 0}
	<div class="flex items-center justify-between mb-4">
		<button
			type="button"
			onclick={onToggleCritical}
			class="px-3 py-1 text-xs font-medium rounded border transition-colors {showOnlyCritical
				? 'bg-red-600/30 text-red-300 border-red-400/50'
				: 'bg-slate-700/50 text-slate-300 border-slate-500/30 hover:bg-slate-600/50'}"
		>
			{showOnlyCritical ? 'Showing Critical Only' : 'Show Critical Only'}
		</button>
		<span class="text-xs text-cyan-300/50">{displayAlerts.length} alerts</span>
	</div>
{/if}

{#if displayAlerts.length === 0}
	<div class="text-center py-8">
		<div
			class="w-16 h-16 mx-auto mb-4 bg-emerald-500/20 rounded-full flex items-center justify-center border border-emerald-400/30"
		>
			<svg class="w-8 h-8 text-emerald-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path
					stroke-linecap="round"
					stroke-linejoin="round"
					stroke-width="2"
					d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z"
				/>
			</svg>
		</div>
		<h4 class="text-emerald-300 font-bold mb-1">System Status: All Clear</h4>
		<p class="text-emerald-300/60 text-sm">All systems operating normally</p>
	</div>
{:else}
	<div class="space-y-3">
		{#each displayAlerts as alert (alert.alertId)}
			{@const styles = getSeverityStyles(alert.severity)}
			<div
				class="rounded-lg p-3 border-l-4 {styles.bg} {styles.border} hover:scale-[1.01] transition-transform"
			>
				<div class="flex items-start gap-3">
					<div
						class="flex-shrink-0 w-8 h-8 rounded-full flex items-center justify-center border border-current/30 {styles.icon}"
					>
						<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path
								stroke-linecap="round"
								stroke-linejoin="round"
								stroke-width="2"
								d={getAlertIcon(alert.severity)}
							/>
						</svg>
					</div>

					<div class="flex-1 min-w-0">
						<div class="flex items-center gap-2 mb-1">
							<span class="px-1.5 py-0.5 text-[10px] font-bold rounded {styles.badge}">
								{alert.severity.toUpperCase()}
							</span>
							<span class="px-1.5 py-0.5 text-[10px] bg-slate-600/50 text-slate-300 rounded">
								{getSourceLabel(alert.source)}
							</span>
							<span class="text-[10px] {styles.text} opacity-60">
								{formatAlertTime(alert.triggeredAt)}
							</span>
						</div>
						<h4 class="font-bold text-sm {styles.text} mb-0.5">{alert.alertName}</h4>
						<p class="text-xs {styles.text} opacity-80 mb-1">
							{#if alert.scraperName !== 'System'}
								<span class="font-mono">{alert.scraperName}</span> -
							{/if}
							{alert.message}
						</p>
					</div>

					{#if alert.alertId > 0}
						<button
							type="button"
							aria-label="Dismiss alert"
							onclick={() => onDismiss(alert.alertId)}
							disabled={dismissing[alert.alertId]}
							class="flex-shrink-0 w-7 h-7 rounded-full border border-current/30 hover:border-current/60 flex items-center justify-center {styles.icon} disabled:opacity-50 transition-colors"
						>
							{#if dismissing[alert.alertId]}
								<div
									class="w-3 h-3 border-2 border-current border-t-transparent rounded-full animate-spin"
								></div>
							{:else}
								<svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
									<path
										stroke-linecap="round"
										stroke-linejoin="round"
										stroke-width="2"
										d="M5 13l4 4L19 7"
									/>
								</svg>
							{/if}
						</button>
					{/if}
				</div>
			</div>
		{/each}
	</div>
{/if}
