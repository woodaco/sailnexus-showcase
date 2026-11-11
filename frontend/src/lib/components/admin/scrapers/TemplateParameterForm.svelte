<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import * as Select from '$lib/components/ui/select';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Separator } from '$lib/components/ui/separator';
	import * as Collapsible from '$lib/components/ui/collapsible';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import { 
		CheckCircle,
		XOctagon,
		AlertTriangle,
		Eye,
		ChevronDown,
		ChevronRight,
		HelpCircle
	} from '@lucide/svelte';
	import { 
		scraperTemplateStore, 
		ParameterType, 
		type ScraperTemplate, 
		type TemplateParameter 
	} from '$lib/stores/scraperTemplateStore.svelte';

	interface Props {
		template: ScraperTemplate;
		onParameterChange?: (name: string, value: string | number | boolean | string[]) => void;
		onValidate?: () => void;
		readonly?: boolean;
	}

	let { template, onParameterChange, onValidate, readonly = false }: Props = $props();

	const parameterValues = $derived(scraperTemplateStore.parameterValues);
	const validationResult = $derived(scraperTemplateStore.validationResult);
	const isValidating = $derived(scraperTemplateStore.isValidating);

	let showAdvanced = $state(false);
	let expandedGroups = $state<Record<string, boolean>>({});

	// Group parameters by their group property
	const parameterGroups = $derived.by(() => {
		const groups: Record<string, TemplateParameter[]> = {};
		
		template.parameters
			.sort((a, b) => a.displayOrder - b.displayOrder)
			.forEach(param => {
				const group = param.group || 'General';
				if (!groups[group]) {
					groups[group] = [];
				}
				groups[group].push(param);
			});
		
		return groups;
	});

	const basicParameters = $derived(
		template.parameters.filter(p => !p.isAdvanced)
	);

	const advancedParameters = $derived(
		template.parameters.filter(p => p.isAdvanced)
	);

	function handleParameterChange(parameterName: string, value: string | number | boolean | string[]) {
		scraperTemplateStore.updateParameterValue(parameterName, value);
		onParameterChange?.(parameterName, value);
	}

	function getParameterValidation(parameterName: string) {
		return validationResult?.parameterValidations.find(v => v.parameterName === parameterName);
	}

	function getInputType(parameterType: ParameterType): string {
		switch (parameterType) {
			case ParameterType.Integer:
			case ParameterType.Decimal:
				return 'number';
			case ParameterType.Email:
				return 'email';
			case ParameterType.Url:
				return 'url';
			case ParameterType.Date:
				return 'date';
			case ParameterType.Time:
				return 'time';
			case ParameterType.DateTime:
				return 'datetime-local';
			case ParameterType.Color:
				return 'color';
			default:
				return 'text';
		}
	}

	function formatParameterValue(parameter: TemplateParameter, value: unknown): string {
		if (value === undefined || value === null) return '';
		
		switch (parameter.type) {
			case ParameterType.Boolean:
				return value ? 'true' : 'false';
			case ParameterType.List:
				return Array.isArray(value) ? value.join(', ') : value.toString();
			default:
				return value.toString();
		}
	}

	function parseParameterValue(parameter: TemplateParameter, value: string): string | number | boolean | string[] {
		if (!value) return parameter.defaultValue ?? '';
		
		switch (parameter.type) {
			case ParameterType.Integer:
				return parseInt(value, 10);
			case ParameterType.Decimal:
				return parseFloat(value);
			case ParameterType.Boolean:
				return value.toLowerCase() === 'true';
			case ParameterType.List:
				return value.split(',').map(v => v.trim());
			default:
				return value;
		}
	}

	function toggleGroup(groupName: string) {
		expandedGroups[groupName] = !expandedGroups[groupName];
	}

	// Initialize expanded groups
	$effect(() => {
		Object.keys(parameterGroups).forEach(group => {
			if (!(group in expandedGroups)) {
				expandedGroups[group] = true;
			}
		});
	});
</script>

<Tooltip.Provider>
	<div class="space-y-6">
		<!-- Template Header -->
		<Card>
			<CardHeader>
				<div class="flex items-start justify-between">
					<div>
						<CardTitle class="flex items-center gap-2">
							{template.name}
							<Badge variant="outline">{template.scraperType}</Badge>
						</CardTitle>
						<CardDescription class="mt-1">{template.description}</CardDescription>
					</div>
					<div class="flex flex-col items-end gap-2">
						<Badge variant="secondary">{template.difficultyLevel}</Badge>
						{#if template.version}
							<Badge variant="outline">v{template.version}</Badge>
						{/if}
					</div>
				</div>

				{#if template.supportedFeatures.length > 0}
					<div class="mt-4">
						<p class="text-sm font-medium text-gray-600 mb-2">Supported Features:</p>
						<div class="flex flex-wrap gap-1">
							{#each template.supportedFeatures as feature}
								<Badge variant="outline" class="text-xs">{feature}</Badge>
							{/each}
						</div>
					</div>
				{/if}
			</CardHeader>
		</Card>

		<!-- Validation Summary -->
		{#if validationResult}
			<div class="space-y-2">
				{#if validationResult.isValid}
					<Alert class="border-green-200 bg-green-50">
						<CheckCircle class="h-4 w-4 text-green-600" />
						<AlertDescription class="text-green-800">
							All parameters are valid. Ready to create scraper.
						</AlertDescription>
					</Alert>
				{:else}
					<Alert class="border-red-200 bg-red-50">
						<XOctagon class="h-4 w-4 text-red-600" />
						<AlertDescription class="text-red-800">
							{validationResult.errors.length} error(s) found. Please fix the issues below.
						</AlertDescription>
					</Alert>
				{/if}

				{#if validationResult.warnings.length > 0}
					<Alert class="border-yellow-200 bg-yellow-50">
						<AlertTriangle class="h-4 w-4 text-yellow-600" />
						<AlertDescription class="text-yellow-800">
							{validationResult.warnings.length} warning(s): {validationResult.warnings.join(', ')}
						</AlertDescription>
					</Alert>
				{/if}
			</div>
		{/if}

		<!-- Parameter Groups -->
		{#each Object.entries(parameterGroups) as [groupName, parameters]}
			<Card>
				<Collapsible.Root bind:open={expandedGroups[groupName]}>
					<Collapsible.Trigger class="w-full">
						<CardHeader class="cursor-pointer hover:bg-gray-50 transition-colors">
							<div class="flex items-center justify-between">
								<div>
									<CardTitle class="text-lg">{groupName}</CardTitle>
									<CardDescription>
										{parameters.filter((p) => p.isRequired).length} required, 
										{parameters.filter((p) => !p.isRequired).length} optional
									</CardDescription>
								</div>
								<div class="flex items-center gap-2">
									{#if expandedGroups[groupName]}
										<ChevronDown class="h-4 w-4" />
									{:else}
										<ChevronRight class="h-4 w-4" />
									{/if}
								</div>
							</div>
						</CardHeader>
					</Collapsible.Trigger>

					<Collapsible.Content>
						<CardContent class="pt-0">
							<div class="grid gap-6">
								{#each parameters as parameter (parameter.id)}
									{@const validation = getParameterValidation(parameter.name)}
									{@const hasError = validation && !validation.isValid}
									{@const hasWarning = validation && validation.warning}
									{@const currentValue = parameterValues[parameter.name]}

									<div class="space-y-2">
										<div class="flex items-center gap-2">
											<Label 
												for={parameter.name}
												class="text-sm font-medium {hasError ? 'text-red-600' : ''}"
											>
												{parameter.displayName || parameter.name}
												{#if parameter.isRequired}
													<span class="text-red-500">*</span>
												{/if}
											</Label>

											{#if parameter.helpText}
												<Tooltip.Root>
													<Tooltip.Trigger>
														<Button 
															variant="ghost" 
															size="sm" 
															class="h-4 w-4 p-0"
														>
															<HelpCircle class="h-3 w-3 text-gray-400" />
														</Button>
													</Tooltip.Trigger>
													<Tooltip.Content>
														<p class="max-w-xs">{parameter.helpText}</p>
													</Tooltip.Content>
												</Tooltip.Root>
											{/if}

											<!-- Validation Status -->
											{#if validation}
												{#if validation.isValid}
													<CheckCircle class="h-4 w-4 text-green-500" />
												{:else}
													<XOctagon class="h-4 w-4 text-red-500" />
												{/if}
											{/if}
										</div>

										{#if parameter.description}
											<p class="text-xs text-gray-600">{parameter.description}</p>
										{/if}

										<!-- Parameter Input -->
										<div class="space-y-1">
											{#if parameter.type === ParameterType.Boolean}
												<div class="flex items-center space-x-2">
													<Switch
														id={parameter.name}
														checked={currentValue === true || currentValue === 'true'}
														disabled={readonly}
														onCheckedChange={(checked: boolean) => handleParameterChange(parameter.name, checked)}
													/>
													<Label for={parameter.name} class="text-sm">
														{currentValue === true || currentValue === 'true' ? 'Enabled' : 'Disabled'}
													</Label>
												</div>
											{:else if parameter.allowedValues.length > 0}
												<Select.Root
													value={currentValue as string | undefined}
													onValueChange={(value: string) => handleParameterChange(parameter.name, value)}
													disabled={readonly}
													type="single"
												>
													<Select.Trigger 
														id={parameter.name}
														class={hasError ? 'border-red-300 focus:border-red-500' : ''}
													>
														<span>{currentValue || parameter.defaultValue || parameter.placeholderText || 'Select...'}</span>
													</Select.Trigger>
													<Select.Content>
														{#each parameter.allowedValues as value}
															<Select.Item value={value}>{value}</Select.Item>
														{/each}
													</Select.Content>
												</Select.Root>
											{:else if parameter.type === ParameterType.CssSelector || parameter.type === ParameterType.XPath || parameter.type === ParameterType.Regex}
												<Textarea
													id={parameter.name}
													value={formatParameterValue(parameter, currentValue)}
													placeholder={parameter.placeholderText || `Enter ${parameter.type}...`}
													disabled={readonly}
													class="font-mono text-sm {hasError ? 'border-red-300 focus:border-red-500' : ''}"
													rows={3}
													oninput={(e: Event) => {
														const value = parseParameterValue(parameter, (e.currentTarget as HTMLInputElement).value);
														handleParameterChange(parameter.name, value);
													}}
												/>
											{:else}
												<Input
													id={parameter.name}
													type={getInputType(parameter.type)}
													value={formatParameterValue(parameter, currentValue)}
													placeholder={parameter.placeholderText || parameter.defaultValue || ''}
													disabled={readonly}
													min={parameter.minValue}
													max={parameter.maxValue}
													class={hasError ? 'border-red-300 focus:border-red-500' : ''}
													oninput={(e: Event) => {
														const value = parseParameterValue(parameter, (e.currentTarget as HTMLInputElement).value);
														handleParameterChange(parameter.name, value);
													}}
												/>
											{/if}

											<!-- Validation Messages -->
											{#if hasError && validation?.error}
												<p class="text-xs text-red-600 flex items-center gap-1">
													<XOctagon class="h-3 w-3" />
													{validation.error}
												</p>
											{/if}

											{#if hasWarning && validation?.warning}
												<p class="text-xs text-yellow-600 flex items-center gap-1">
													<AlertTriangle class="h-3 w-3" />
													{validation.warning}
												</p>
											{/if}

											<!-- Parameter Constraints -->
											{#if parameter.validationRegex && !hasError}
												<p class="text-xs text-gray-500">
													Must match pattern: <code class="font-mono">{parameter.validationRegex}</code>
												</p>
											{/if}

											{#if (parameter.minValue !== undefined || parameter.maxValue !== undefined) && !hasError}
												<p class="text-xs text-gray-500">
													{#if parameter.minValue !== undefined && parameter.maxValue !== undefined}
														Range: {parameter.minValue} - {parameter.maxValue}
													{:else if parameter.minValue !== undefined}
														Minimum: {parameter.minValue}
													{:else if parameter.maxValue !== undefined}
														Maximum: {parameter.maxValue}
													{/if}
												</p>
											{/if}
										</div>
									</div>
								{/each}
							</div>
						</CardContent>
					</Collapsible.Content>
				</Collapsible.Root>
			</Card>
		{/each}

		<!-- Actions -->
		{#if !readonly}
			<div class="flex gap-4">
				<Button 
					onclick={onValidate}
					disabled={isValidating}
					variant="outline"
					class="flex-1"
				>
					{#if isValidating}
						<div class="animate-spin rounded-full h-4 w-4 border-b-2 border-blue-600 mr-2"></div>
						Validating...
					{:else}
						<CheckCircle class="h-4 w-4 mr-2" />
						Validate Parameters
					{/if}
				</Button>

				{#if validationResult?.generatedConfiguration}
					<Tooltip.Root>
						<Tooltip.Trigger>
							<Button 
								variant="ghost" 
								size="sm"
								onclick={() => {
									// Show configuration preview modal
									// Configuration preview would be shown in a modal
								}}
							>
								<Eye class="h-4 w-4" />
							</Button>
						</Tooltip.Trigger>
						<Tooltip.Content>
							<p>Preview generated configuration</p>
						</Tooltip.Content>
					</Tooltip.Root>
				{/if}
			</div>
		{/if}

		<!-- Generated Configuration Preview -->
		{#if validationResult?.generatedConfiguration && !readonly}
			<Card>
				<CardHeader>
					<CardTitle class="text-lg">Generated Configuration</CardTitle>
					<CardDescription>
						This is the JSON configuration that will be used for the scraper
					</CardDescription>
				</CardHeader>
				<CardContent>
					<pre class="bg-gray-100 p-4 rounded-lg text-sm overflow-x-auto font-mono">
{JSON.stringify(JSON.parse(validationResult.generatedConfiguration), null, 2)}
					</pre>
				</CardContent>
			</Card>
		{/if}
	</div>
</Tooltip.Provider>