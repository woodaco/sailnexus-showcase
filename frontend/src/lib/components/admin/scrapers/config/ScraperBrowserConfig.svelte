<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '$lib/components/ui/select';
	import { Globe, Activity } from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';

	let {
		config
	}: {
		config: ScraperConfiguration;
	} = $props();
</script>

<div class="space-y-6">
	<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
		<!-- Browser Settings -->
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Globe class="w-5 h-5" />
				<span>Browser Configuration</span>
			</h3>

			<div class="space-y-4">
				<div class="flex items-center justify-between">
					<Label for="headless" class="text-sm flex items-center space-x-2">
						<span>Headless Mode</span>
					</Label>
					<Switch
						id="headless"
						bind:checked={config.browserConfig!.headless}
						class="data-[state=checked]:bg-ocean-500"
					/>
				</div>

				<div class="flex items-center justify-between">
					<Label for="javascript" class="text-sm flex items-center space-x-2">
						<span>JavaScript Enabled</span>
					</Label>
					<Switch
						id="javascript"
						bind:checked={config.browserConfig!.java_script_enabled}
						class="data-[state=checked]:bg-ocean-500"
					/>
				</div>

				<div>
					<Label class="text-sm font-medium">User Agent</Label>
					<Textarea
						bind:value={config.browserConfig!.user_agent}
						rows={2}
						class="border-ocean-600/50 focus:border-ocean-400 mt-2 resize-none text-xs"
					/>
				</div>
			</div>
		</div>

		<!-- Page Interaction -->
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Activity class="w-5 h-5" />
				<span>Page Interaction</span>
			</h3>

			<div class="space-y-4">
				<div>
					<Label class="text-sm font-medium">Wait Until</Label>
					<Select type="single" value={config.config!.wait_until} onValueChange={(v: string) => config.config!.wait_until = v}>
						<SelectTrigger class="border-ocean-600/50 focus:border-ocean-400 mt-2">
							<SelectValue placeholder="Select wait condition" />
						</SelectTrigger>
						<SelectContent>
							<SelectItem value="networkidle">Network Idle</SelectItem>
							<SelectItem value="load">Load Complete</SelectItem>
							<SelectItem value="domcontentloaded">DOM Content Loaded</SelectItem>
						</SelectContent>
					</Select>
				</div>

				<div>
					<Label class="text-sm font-medium">Page Timeout (ms)</Label>
					<Input
						type="number"
						bind:value={config.config!.page_timeout}
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
					/>
				</div>

				<div class="space-y-2">
					<div class="flex items-center justify-between">
						<Label class="text-sm">Simulate User</Label>
						<Switch bind:checked={config.config!.simulate_user} class="data-[state=checked]:bg-ocean-500" />
					</div>

					<div class="flex items-center justify-between">
						<Label class="text-sm">Magic Mode</Label>
						<Switch bind:checked={config.config!.magic} class="data-[state=checked]:bg-ocean-500" />
					</div>

					<div class="flex items-center justify-between">
						<Label class="text-sm">Screenshots</Label>
						<Switch bind:checked={config.config!.screenshot} class="data-[state=checked]:bg-ocean-500" />
					</div>

					<div class="flex items-center justify-between">
						<Label class="text-sm">Exclude External Links</Label>
						<Switch bind:checked={config.config!.exclude_external_links} class="data-[state=checked]:bg-ocean-500" />
					</div>
				</div>
			</div>
		</div>
	</div>
</div>
