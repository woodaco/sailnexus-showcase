<script lang="ts">
	import { scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
</script>

<div
	class="grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8"
	aria-busy="true"
	aria-label="Loading boat models"
>
	{#each Array(12) as _, i}
		<div class="animate-pulse" in:scale={{ duration: 300, delay: i * 50, easing: cubicOut }}>
			<div class="bg-card rounded-xl overflow-hidden shadow-ocean border border-border/50">
				<div class="aspect-boat bg-gradient-to-br from-muted via-muted/80 to-muted relative overflow-hidden">
					<div
						class="absolute inset-0 bg-gradient-to-r from-transparent via-white/20 to-transparent -translate-x-full animate-[shimmer_2s_infinite] dark:via-white/10"
					></div>
					<div class="absolute top-3 left-3 space-y-2">
						<div class="w-16 h-6 bg-muted-foreground/20 rounded-full"></div>
					</div>
					<div class="absolute bottom-3 right-3">
						<div class="bg-muted-foreground/20 backdrop-blur-sm rounded-lg p-3">
							<div class="w-20 h-5 bg-muted-foreground/30 rounded mb-1"></div>
							<div class="w-12 h-3 bg-muted-foreground/20 rounded"></div>
						</div>
					</div>
				</div>

				<div class="p-4 space-y-3">
					<div class="space-y-2">
						<div class="w-3/4 h-5 bg-muted rounded"></div>
						<div class="flex items-center gap-2">
							<div class="w-1/2 h-4 bg-muted rounded"></div>
							<div class="w-16 h-4 bg-ocean-100 dark:bg-ocean-900 rounded-full"></div>
						</div>
					</div>

					<div class="grid grid-cols-3 gap-x-3 gap-y-2">
						{#each Array(6) as _}
							<div class="flex items-center gap-1.5">
								<div class="w-3.5 h-3.5 bg-ocean-200 dark:bg-ocean-800 rounded"></div>
								<div>
									<div class="w-10 h-3.5 bg-muted rounded mb-0.5"></div>
									<div class="w-6 h-2 bg-muted/60 rounded"></div>
								</div>
							</div>
						{/each}
					</div>

					<div class="flex gap-3">
						<div class="w-16 h-3 bg-muted/50 rounded"></div>
						<div class="w-14 h-3 bg-muted/50 rounded"></div>
						<div class="w-12 h-3 bg-muted/50 rounded"></div>
					</div>

					<div class="flex gap-2">
						<div class="w-20 h-5 bg-green-100 dark:bg-green-900/50 rounded-full"></div>
						<div class="w-24 h-5 bg-blue-100 dark:bg-blue-900/50 rounded-full"></div>
					</div>

					<div class="grid grid-cols-2 gap-2">
						<div class="bg-purple-50 dark:bg-purple-950/50 rounded-xl p-2 text-center">
							<div class="w-4 h-4 bg-purple-200 dark:bg-purple-800 rounded mx-auto mb-0.5"></div>
							<div class="w-8 h-3 bg-purple-200 dark:bg-purple-800 rounded mx-auto mb-0.5"></div>
							<div class="w-10 h-2 bg-purple-200/60 dark:bg-purple-800/60 rounded mx-auto"></div>
						</div>
						<div class="bg-ocean-50 dark:bg-ocean-950/50 rounded-xl p-2 text-center">
							<div class="w-4 h-4 bg-ocean-200 dark:bg-ocean-800 rounded mx-auto mb-0.5"></div>
							<div class="w-8 h-3 bg-ocean-200 dark:bg-ocean-800 rounded mx-auto mb-0.5"></div>
							<div class="w-10 h-2 bg-ocean-200/60 dark:bg-ocean-800/60 rounded mx-auto"></div>
						</div>
						<div class="bg-amber-50 dark:bg-amber-950/50 rounded-xl p-2 text-center">
							<div class="w-4 h-4 bg-amber-200 dark:bg-amber-800 rounded mx-auto mb-0.5"></div>
							<div class="w-8 h-3 bg-amber-200 dark:bg-amber-800 rounded mx-auto mb-0.5"></div>
							<div class="w-10 h-2 bg-amber-200/60 dark:bg-amber-800/60 rounded mx-auto"></div>
						</div>
						<div class="bg-green-50 dark:bg-green-950/50 rounded-xl p-2 text-center">
							<div class="w-4 h-4 bg-green-200 dark:bg-green-800 rounded mx-auto mb-0.5"></div>
							<div class="w-8 h-3 bg-green-200 dark:bg-green-800 rounded mx-auto mb-0.5"></div>
							<div class="w-10 h-2 bg-green-200/60 dark:bg-green-800/60 rounded mx-auto"></div>
						</div>
					</div>
				</div>
			</div>
		</div>
	{/each}
</div>
