<script lang="ts">
	import { type ScraperHealthIssue, getSeverityStyles } from './alertTypes';

	interface Props {
		scraperHealthIssues: ScraperHealthIssue[];
	}

	let { scraperHealthIssues }: Props = $props();
</script>

{#if scraperHealthIssues.length === 0}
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
		<h4 class="text-emerald-300 font-bold mb-1">All Scrapers Healthy</h4>
		<p class="text-emerald-300/60 text-sm">No scraper issues detected</p>
	</div>
{:else}
	<div class="space-y-3">
		{#each scraperHealthIssues as issue}
			{@const styles = getSeverityStyles(issue.severity)}
			<div class="rounded-lg p-3 border {styles.bg} {styles.border}">
				<div class="flex items-start justify-between gap-3">
					<div>
						<div class="flex items-center gap-2 mb-1">
							<span class="px-1.5 py-0.5 text-[10px] font-bold rounded {styles.badge}">
								{issue.severity}
							</span>
							<span class="text-sm font-bold {styles.text}">{issue.issue}</span>
						</div>
						<p class="text-xs font-mono text-cyan-300/80 mb-1">{issue.scraperName}</p>
						<p class="text-xs {styles.text} opacity-70">{issue.details}</p>
					</div>
					<a
						href="/admin/scrapers/{issue.scraperId}"
						class="flex-shrink-0 px-2 py-1 text-xs bg-cyan-600/30 hover:bg-cyan-600/50 text-cyan-300 rounded border border-cyan-400/30 transition-colors"
					>
						View
					</a>
				</div>
			</div>
		{/each}
	</div>
{/if}
