<script lang="ts">
	import { Hourglass, Zap, Calendar, CheckCircle, AlertTriangle } from '@lucide/svelte';
	import type { SystemJobsSummaryDto } from './jobUtils';

	interface Props {
		summary: SystemJobsSummaryDto;
	}

	let { summary }: Props = $props();

	const cardClass =
		'bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-4';
</script>

<div class="grid grid-cols-1 md:grid-cols-5 gap-4 mb-6">
	<div class={cardClass}>
		<div class="flex items-center gap-2 mb-2">
			<Hourglass class="w-4 h-4 text-blue-400" />
			<span class="text-sm text-gray-500 dark:text-gray-400">Enqueued</span>
		</div>
		<p class="text-2xl font-bold text-gray-900 dark:text-white">{summary.enqueued}</p>
	</div>

	<div class={cardClass}>
		<div class="flex items-center gap-2 mb-2">
			<Zap class="w-4 h-4 text-yellow-400" />
			<span class="text-sm text-gray-500 dark:text-gray-400">Processing</span>
		</div>
		<p class="text-2xl font-bold text-gray-900 dark:text-white">{summary.processing}</p>
	</div>

	<div class={cardClass}>
		<div class="flex items-center gap-2 mb-2">
			<Calendar class="w-4 h-4 text-purple-400" />
			<span class="text-sm text-gray-500 dark:text-gray-400">Scheduled</span>
		</div>
		<p class="text-2xl font-bold text-gray-900 dark:text-white">{summary.scheduled}</p>
	</div>

	<div class={cardClass}>
		<div class="flex items-center gap-2 mb-2">
			<CheckCircle class="w-4 h-4 text-green-400" />
			<span class="text-sm text-gray-500 dark:text-gray-400">Succeeded</span>
		</div>
		<p class="text-2xl font-bold text-gray-900 dark:text-white">{summary.succeeded}</p>
	</div>

	<div class={cardClass}>
		<div class="flex items-center gap-2 mb-2">
			<AlertTriangle class="w-4 h-4 text-red-400" />
			<span class="text-sm text-gray-500 dark:text-gray-400">Failed</span>
		</div>
		<p class="text-2xl font-bold text-gray-900 dark:text-white">{summary.failed}</p>
	</div>
</div>
