<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { AlertTriangle, Move } from '@lucide/svelte';
</script>

<Card class="bg-gradient-to-r from-slate-800/80 to-slate-700/80 border border-purple-500/30">
	<CardContent class="p-4">
		<div class="flex items-center justify-between">
			<div class="flex items-center space-x-6">
				<h4 class="text-sm font-bold text-purple-300">Status Legend:</h4>
				<div class="flex items-center space-x-4 text-xs">
					<div class="flex items-center space-x-1">
						<div class="w-3 h-3 bg-blue-600 rounded"></div>
						<span class="text-blue-300">Scheduled</span>
					</div>
					<div class="flex items-center space-x-1">
						<div class="w-3 h-3 bg-green-600 rounded"></div>
						<span class="text-green-300">Running</span>
					</div>
					<div class="flex items-center space-x-1">
						<div class="w-3 h-3 bg-emerald-600 rounded"></div>
						<span class="text-emerald-300">Completed</span>
					</div>
					<div class="flex items-center space-x-1">
						<div class="w-3 h-3 bg-red-600 rounded"></div>
						<span class="text-red-300">Failed</span>
					</div>
					<div class="flex items-center space-x-1">
						<div class="w-3 h-3 bg-orange-600 rounded"></div>
						<span class="text-orange-300">Paused</span>
					</div>
				</div>
			</div>

			<div class="flex items-center space-x-4 text-xs">
				<div class="flex items-center space-x-1">
					<AlertTriangle class="w-3 h-3 text-red-400" />
					<span class="text-red-300">Conflict</span>
				</div>
				<div class="flex items-center space-x-1">
					<span class="text-yellow-300">⚡</span>
					<span class="text-yellow-300">High Priority</span>
				</div>
				<div class="flex items-center space-x-1">
					<Move class="w-3 h-3 text-cyan-400" />
					<span class="text-cyan-300">Drag to Reschedule</span>
				</div>
			</div>
		</div>
	</CardContent>
</Card>
