<script lang="ts">
	import { Info } from '@lucide/svelte';
</script>

<div class="p-3.5 rounded-lg bg-muted/30 border border-border/50">
	<div class="flex items-start gap-2.5">
		<Info class="h-4 w-4 text-muted-foreground flex-shrink-0 mt-0.5" />
		<div class="space-y-2">
			<p class="text-xs font-medium text-foreground">How Model-Type Routing Works</p>
			<div class="text-[11px] text-muted-foreground space-y-1.5 leading-relaxed">
				<p>
					Each model type has its own <strong>routing chain</strong> — an ordered list of servers and cloud
					providers. When a request comes in, the system tries each entry top-to-bottom until one succeeds.
				</p>
				<p>
					<strong>Drag entries</strong> up/down to change priority order.
					Mix local servers and cloud providers freely for maximum flexibility.
					Toggle entries on/off without removing them.
				</p>
				<p>
					Servers <strong>blacklisted</strong> for a model type are skipped at runtime even if present
					in the chain (shown with a warning badge).
				</p>
				<p class="pt-1.5 border-t border-border/30 text-muted-foreground/80">
					If no chain is configured for a type, the system uses the legacy provider routing as fallback.
				</p>
			</div>
		</div>
	</div>
</div>
