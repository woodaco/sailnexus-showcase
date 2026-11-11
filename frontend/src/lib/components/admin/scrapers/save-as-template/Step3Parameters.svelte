<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Card, CardContent } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { AlertTriangle, X } from '@lucide/svelte';
	import type { TemplateParameter } from '$lib/stores/scraperTemplateStore.svelte';

	interface Props {
		extractedParameters: TemplateParameter[];
		parameterEditMode: Record<string, boolean>;
	}

	let {
		extractedParameters = $bindable(),
		parameterEditMode = $bindable()
	}: Props = $props();

	function updateParameter(paramId: number, updates: Partial<TemplateParameter>) {
		extractedParameters = extractedParameters.map((p) =>
			p.id === paramId ? { ...p, ...updates } : p
		);
	}

	function removeParameter(paramId: number) {
		extractedParameters = extractedParameters.filter((p) => p.id !== paramId);
	}

	function toggleParameterEdit(paramName: string) {
		parameterEditMode = {
			...parameterEditMode,
			[paramName]: !parameterEditMode[paramName]
		};
	}
</script>

<div class="space-y-4">
	<div class="flex items-center justify-between">
		<div>
			<h3 class="text-lg font-semibold">Template Parameters</h3>
			<p class="text-sm text-muted-foreground">
				Configure which settings users can customize when using this template
			</p>
		</div>
		<Badge variant="outline">{extractedParameters.length} parameters</Badge>
	</div>

	{#if extractedParameters.length === 0}
		<Alert>
			<AlertTriangle class="h-4 w-4" />
			<AlertDescription>
				No configurable parameters were extracted from the scraper configuration. Users will use
				the template with default settings.
			</AlertDescription>
		</Alert>
	{:else}
		<div class="space-y-3 max-h-[400px] overflow-y-auto">
			{#each extractedParameters as param (param.id)}
				<Card class="border-l-4 {param.isRequired ? 'border-l-red-500' : 'border-l-blue-500'}">
					<CardContent class="p-4">
						<div class="flex items-start justify-between">
							<div class="flex-1">
								<div class="flex items-center gap-2">
									<span class="font-medium">{param.displayName}</span>
									{#if param.isRequired}
										<Badge variant="destructive" class="text-xs">Required</Badge>
									{/if}
									{#if param.isAdvanced}
										<Badge variant="secondary" class="text-xs">Advanced</Badge>
									{/if}
									{#if param.group}
										<Badge variant="outline" class="text-xs">{param.group}</Badge>
									{/if}
								</div>
								<p class="text-sm text-muted-foreground mt-1">{param.description}</p>
								<div class="flex items-center gap-4 mt-2 text-xs text-muted-foreground">
									<span>Type: {param.type}</span>
									{#if param.defaultValue}
										<span>Default: {param.defaultValue}</span>
									{/if}
								</div>
							</div>
							<div class="flex items-center gap-2">
								<Button
									variant="ghost"
									size="sm"
									onclick={() => toggleParameterEdit(param.name)}
								>
									{parameterEditMode[param.name] ? 'Done' : 'Edit'}
								</Button>
								<Button
									variant="ghost"
									size="sm"
									class="text-red-500 hover:text-red-700"
									onclick={() => removeParameter(param.id)}
								>
									<X class="h-4 w-4" />
								</Button>
							</div>
						</div>

						{#if parameterEditMode[param.name]}
							<div class="mt-4 pt-4 border-t space-y-3">
								<div class="grid grid-cols-2 gap-4">
									<div class="space-y-1">
										<Label class="text-xs">Display Name</Label>
										<Input
											value={param.displayName}
											oninput={(e: Event) =>
												updateParameter(param.id, {
													displayName: (e.target as HTMLInputElement).value
												})}
										/>
									</div>
									<div class="space-y-1">
										<Label class="text-xs">Default Value</Label>
										<Input
											value={param.defaultValue || ''}
											oninput={(e: Event) =>
												updateParameter(param.id, {
													defaultValue: (e.target as HTMLInputElement).value
												})}
										/>
									</div>
								</div>
								<div class="space-y-1">
									<Label class="text-xs">Help Text</Label>
									<Input
										value={param.helpText || ''}
										oninput={(e: Event) =>
											updateParameter(param.id, {
												helpText: (e.target as HTMLInputElement).value
											})}
									/>
								</div>
								<div class="flex items-center gap-4">
									<label class="flex items-center gap-2 text-sm">
										<input
											type="checkbox"
											checked={param.isRequired}
											onchange={(e: Event) =>
												updateParameter(param.id, {
													isRequired: (e.target as HTMLInputElement).checked
												})}
										/>
										Required
									</label>
									<label class="flex items-center gap-2 text-sm">
										<input
											type="checkbox"
											checked={param.isAdvanced}
											onchange={(e: Event) =>
												updateParameter(param.id, {
													isAdvanced: (e.target as HTMLInputElement).checked
												})}
										/>
										Advanced
									</label>
								</div>
							</div>
						{/if}
					</CardContent>
				</Card>
			{/each}
		</div>
	{/if}
</div>
