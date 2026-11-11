<script lang="ts">
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import * as Card from '$lib/components/ui/card';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import {
		Wrench,
		Search,
		MessageSquare,
		Star,
		Building,
		History,
		TrendingUp
	} from '@lucide/svelte';
	import type { ToolCallingConfiguration } from '$lib/types/toolCallingConfiguration';

	let { config = $bindable() }: { config: ToolCallingConfiguration } = $props();
</script>

<ConfigSection id="tool-toggles" title="Tool Toggles" number={2} color="emerald" icon={Wrench}>
	<div class="space-y-4">
		<p class="text-sm text-muted-foreground mb-4">
			Enable or disable individual tools. Disabled tools will not be available to the model.
		</p>

		<div class="grid gap-4">
			<!-- Web Search -->
			<Card.Root class={config.webSearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-blue-500/10">
								<Search class="w-5 h-5 text-blue-600" />
							</div>
							<div>
								<Label class="text-base">Web Search</Label>
								<p class="text-sm text-muted-foreground">
									General web search for boat information
								</p>
							</div>
						</div>
						<Switch bind:checked={config.webSearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<!-- Forums Search -->
			<Card.Root class={config.forumsSearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-green-500/10">
								<MessageSquare class="w-5 h-5 text-green-600" />
							</div>
							<div>
								<Label class="text-base">Sailing Forums Search</Label>
								<p class="text-sm text-muted-foreground">
									Search sailing forums for owner experiences and discussions
								</p>
							</div>
						</div>
						<Switch bind:checked={config.forumsSearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<!-- Reviews Search -->
			<Card.Root class={config.reviewsSearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-yellow-500/10">
								<Star class="w-5 h-5 text-yellow-600" />
							</div>
							<div>
								<Label class="text-base">Boat Reviews Search</Label>
								<p class="text-sm text-muted-foreground">
									Search sailing publications for professional reviews
								</p>
							</div>
						</div>
						<Switch bind:checked={config.reviewsSearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<!-- Manufacturer Search -->
			<Card.Root class={config.manufacturerSearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-purple-500/10">
								<Building class="w-5 h-5 text-purple-600" />
							</div>
							<div>
								<Label class="text-base">Manufacturer Info</Label>
								<p class="text-sm text-muted-foreground">
									Search for official manufacturer specifications
								</p>
							</div>
						</div>
						<Switch bind:checked={config.manufacturerSearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<!-- History Search -->
			<Card.Root class={config.historySearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-orange-500/10">
								<History class="w-5 h-5 text-orange-600" />
							</div>
							<div>
								<Label class="text-base">Boat History</Label>
								<p class="text-sm text-muted-foreground">
									Search for boat history and model lineage
								</p>
							</div>
						</div>
						<Switch bind:checked={config.historySearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>

			<!-- Market Data Search -->
			<Card.Root class={config.marketDataSearchEnabled ? '' : 'opacity-60'}>
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-3">
							<div class="p-2 rounded-lg bg-red-500/10">
								<TrendingUp class="w-5 h-5 text-red-600" />
							</div>
							<div>
								<Label class="text-base">Market Data</Label>
								<p class="text-sm text-muted-foreground">
									Search for current market listings and pricing data
								</p>
							</div>
						</div>
						<Switch bind:checked={config.marketDataSearchEnabled} />
					</div>
				</Card.Content>
			</Card.Root>
		</div>
	</div>
</ConfigSection>
