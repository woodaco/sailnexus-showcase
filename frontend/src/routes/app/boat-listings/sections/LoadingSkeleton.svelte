<div class="grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8" data-testid="loading">
	{#each Array(12) as _, i}
		<div
			class="bg-white dark:bg-slate-800 rounded-2xl overflow-hidden border border-ocean-200/30 dark:border-ocean-700/30 shadow-lg animate-pulse"
			style="animation-delay: {i * 50}ms;"
		>
			<div class="aspect-boat bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 relative overflow-hidden">
				<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/20 to-transparent dark:via-white/5 -translate-x-full animate-[shimmer_2s_infinite]"></div>
			</div>
			<div class="p-5 space-y-3">
				<div class="space-y-2">
					<div class="h-6 bg-ocean-100 dark:bg-ocean-800 rounded-lg w-3/4"></div>
					<div class="h-4 bg-ocean-100/50 dark:bg-ocean-800/50 rounded-lg w-1/2"></div>
				</div>
				<div class="grid grid-cols-3 gap-x-3 gap-y-1.5">
					{#each Array(6) as _}
						<div class="flex items-center gap-1">
							<div class="w-3 h-3 bg-ocean-100/50 dark:bg-ocean-800/50 rounded"></div>
							<div class="w-12 h-3 bg-ocean-100/30 dark:bg-ocean-800/30 rounded"></div>
						</div>
					{/each}
				</div>
				<div class="flex gap-3">
					<div class="w-16 h-3 bg-muted/50 rounded"></div>
					<div class="w-14 h-3 bg-muted/50 rounded"></div>
					<div class="w-12 h-3 bg-muted/50 rounded"></div>
				</div>
				<div class="grid grid-cols-2 gap-2">
					<div class="bg-ocean-50 dark:bg-ocean-950/50 rounded-xl p-2 text-center">
						<div class="w-4 h-4 bg-ocean-200 dark:bg-ocean-800 rounded mx-auto mb-0.5"></div>
						<div class="w-8 h-3 bg-ocean-200 dark:bg-ocean-800 rounded mx-auto mb-0.5"></div>
						<div class="w-10 h-2 bg-ocean-200/60 dark:bg-ocean-800/60 rounded mx-auto"></div>
					</div>
					<div class="bg-green-50 dark:bg-green-950/50 rounded-xl p-2 text-center">
						<div class="w-4 h-4 bg-green-200 dark:bg-green-800 rounded mx-auto mb-0.5"></div>
						<div class="w-8 h-3 bg-green-200 dark:bg-green-800 rounded mx-auto mb-0.5"></div>
						<div class="w-10 h-2 bg-green-200/60 dark:bg-green-800/60 rounded mx-auto"></div>
					</div>
					<div class="bg-purple-50 dark:bg-purple-950/50 rounded-xl p-2 text-center">
						<div class="w-4 h-4 bg-purple-200 dark:bg-purple-800 rounded mx-auto mb-0.5"></div>
						<div class="w-8 h-3 bg-purple-200 dark:bg-purple-800 rounded mx-auto mb-0.5"></div>
						<div class="w-10 h-2 bg-purple-200/60 dark:bg-purple-800/60 rounded mx-auto"></div>
					</div>
					<div class="bg-amber-50 dark:bg-amber-950/50 rounded-xl p-2 text-center">
						<div class="w-4 h-4 bg-amber-200 dark:bg-amber-800 rounded mx-auto mb-0.5"></div>
						<div class="w-8 h-3 bg-amber-200 dark:bg-amber-800 rounded mx-auto mb-0.5"></div>
						<div class="w-10 h-2 bg-amber-200/60 dark:bg-amber-800/60 rounded mx-auto"></div>
					</div>
				</div>
				<div class="flex gap-2 pt-1">
					<div class="h-10 bg-ocean-200 dark:bg-ocean-700 rounded-xl flex-1"></div>
					<div class="h-10 bg-ocean-100 dark:bg-ocean-800 rounded-xl flex-1"></div>
				</div>
			</div>
		</div>
	{/each}
</div>
