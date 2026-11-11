<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import * as Select from '$lib/components/ui/select';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Separator } from '$lib/components/ui/separator';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Progress } from '$lib/components/ui/progress';
	import { 
		CheckCircle,
		XOctagon,
		ArrowLeft,
		ArrowRight, 
		Wand2, 
		Settings, 
		Play,
		Eye,
		Loader2,
		X
	} from '@lucide/svelte';
	import { 
		scraperTemplateStore, 
		type ScraperTemplate,
		type CreateScraperFromTemplateRequest
	} from '$lib/stores/scraperTemplateStore.svelte';
	import TemplateSelectionModal from './TemplateSelectionModal.svelte';
	import TemplateParameterForm from './TemplateParameterForm.svelte';

	interface Props {
		isOpen: boolean;
		onClose: () => void;
		onSuccess?: (scraperId: number) => void;
	}

	let { isOpen = $bindable(), onClose, onSuccess }: Props = $props();

	// Wizard state
	let currentStep = $state(1);
	const totalSteps = 4;

	// Form state
	let selectedTemplate = $state<ScraperTemplate | null>(null);
	let scraperName = $state('');
	let scraperDescription = $state('');
	let targetUrl = $state('');
	let scheduleCron = $state('');
	let intervalMinutes = $state(60);
	let timeZone = $state('UTC');
	let isActive = $state(true);

	// Modal state
	let showTemplateSelection = $state(false);
	let isCreating = $state(false);
	let creationError = $state<string | null>(null);

	// Store derived state
	const parameterValues = $derived(scraperTemplateStore.parameterValues);
	const validationResult = $derived(scraperTemplateStore.validationResult);
	const isValidating = $derived(scraperTemplateStore.isValidating);

	// Computed
	const canProceed = $derived.by(() => {
		switch (currentStep) {
			case 1:
				return selectedTemplate !== null;
			case 2:
				return scraperName.trim() && scraperDescription.trim() && targetUrl.trim();
			case 3:
				return validationResult?.isValid === true;
			case 4:
				return true;
			default:
				return false;
		}
	});

	const progressPercentage = $derived((currentStep / totalSteps) * 100);

	const requiredParameters = $derived.by(() => {
		return selectedTemplate?.parameters.filter(p => p.isRequired) || [];
	});

	const optionalParameters = $derived.by(() => {
		return selectedTemplate?.parameters.filter(p => !p.isRequired) || [];
	});

	// Functions
	function handleTemplateSelect(template: ScraperTemplate) {
		selectedTemplate = template;
		scraperTemplateStore.selectTemplate(template);
		
		// Auto-populate scraper name if empty
		if (!scraperName.trim()) {
			scraperName = `${template.name} - ${new Date().toLocaleDateString()}`;
		}
		
		showTemplateSelection = false;
		nextStep();
	}

	function nextStep() {
		if (currentStep < totalSteps && canProceed) {
			currentStep++;
			
			// Auto-validate when entering step 3
			if (currentStep === 3 && selectedTemplate) {
				validateTemplate();
			}
		}
	}

	function previousStep() {
		if (currentStep > 1) {
			currentStep--;
		}
	}

	async function validateTemplate() {
		if (!selectedTemplate) return;
		
		try {
			await scraperTemplateStore.validateTemplate();
		} catch (error) {
			logger.error('Validation failed:', error);
		}
	}

	async function createScraper() {
		if (!selectedTemplate || !canProceed) return;
		
		isCreating = true;
		creationError = null;
		
		try {
			const request: CreateScraperFromTemplateRequest = {
				templateId: selectedTemplate.id,
				name: scraperName,
				description: scraperDescription,
				targetUrl: targetUrl,
				scheduleCron: scheduleCron || undefined,
				intervalMinutes: intervalMinutes,
				parameterValues: parameterValues,
				isActive: isActive,
				timeZone: timeZone
			};
			
			const result = await scraperTemplateStore.createScraperFromTemplate(request);
			
			if (result) {
				const scraperId = typeof result === 'number' ? result : ((result as { id?: number; scraperId?: number }).id || (result as { id?: number; scraperId?: number }).scraperId || 0);
				onSuccess?.(scraperId);
				handleClose();
			}
		} catch (error) {
			creationError = error instanceof Error ? error.message : String(error) || 'Failed to create scraper';
		} finally {
			isCreating = false;
		}
	}

	function handleClose() {
		// Reset state
		currentStep = 1;
		selectedTemplate = null;
		scraperName = '';
		scraperDescription = '';
		targetUrl = '';
		scheduleCron = '';
		intervalMinutes = 60;
		timeZone = 'UTC';
		isActive = true;
		creationError = null;
		
		scraperTemplateStore.clearSelection();

		onClose();
	}

	function getStepTitle(step: number): string {
		switch (step) {
			case 1: return 'Choose Template';
			case 2: return 'Basic Configuration';
			case 3: return 'Template Parameters';
			case 4: return 'Review & Create';
			default: return '';
		}
	}

	function getStepDescription(step: number): string {
		switch (step) {
			case 1: return 'Select a scraper template to base your configuration on';
			case 2: return 'Configure the basic settings for your scraper';
			case 3: return 'Set up template-specific parameters';
			case 4: return 'Review your configuration and create the scraper';
			default: return '';
		}
	}
</script>

<Dialog.Root open={isOpen} onOpenChange={(open: boolean) => {
	if (!open) handleClose();
}}>
	<Dialog.Content class="max-w-6xl max-h-[90vh] overflow-hidden flex flex-col bg-gradient-to-br from-white to-ocean-50/30 dark:from-neutral-900 dark:to-ocean-950/30 border-2 border-ocean-200 dark:border-ocean-800 shadow-2xl">
		<Dialog.Header class="border-b-2 border-ocean-200 dark:border-ocean-800 bg-gradient-to-r from-ocean-50 to-aqua-50 dark:from-ocean-950 dark:to-aqua-950 p-6">
			<Dialog.Title class="text-3xl font-bold flex items-center gap-3">
				<div class="relative">
					<div class="absolute inset-0 bg-ocean-500 rounded-xl blur-lg opacity-30"></div>
					<div class="relative p-3 bg-gradient-to-br from-ocean-500 to-aqua-600 rounded-xl shadow-lg">
						<Wand2 class="h-8 w-8 text-white" />
					</div>
				</div>
				<span class="bg-gradient-to-r from-ocean-700 to-aqua-700 bg-clip-text text-transparent">
					Create Scraper from Template
				</span>
			</Dialog.Title>
			<p class="text-muted-foreground mt-2 text-lg">Build powerful scrapers using pre-configured templates</p>
		</Dialog.Header>

		<!-- Progress Bar -->
		<div class="space-y-3 p-6 border-b border-ocean-100 dark:border-ocean-800">
			<div class="flex justify-between text-sm font-medium">
				<span class="text-ocean-700 dark:text-ocean-300">Step {currentStep} of {totalSteps}</span>
				<span class="text-ocean-600 dark:text-ocean-400">{Math.round(progressPercentage)}% Complete</span>
			</div>
			<div class="relative">
				<Progress value={progressPercentage} class="h-3 bg-ocean-100 dark:bg-ocean-900" />
				<div class="absolute inset-0 bg-gradient-to-r from-ocean-500 to-aqua-500 rounded-full opacity-70" 
					 style="width: {progressPercentage}%; transition: width 0.3s ease-in-out;"></div>
			</div>
			<div class="flex justify-between text-xs text-muted-foreground">
				<span class={currentStep >= 1 ? 'text-ocean-600 font-medium' : ''}>Template</span>
				<span class={currentStep >= 2 ? 'text-ocean-600 font-medium' : ''}>Config</span>
				<span class={currentStep >= 3 ? 'text-ocean-600 font-medium' : ''}>Parameters</span>
				<span class={currentStep >= 4 ? 'text-ocean-600 font-medium' : ''}>Review</span>
			</div>
		</div>

		<!-- Step Header -->
		<div class="text-center py-6 border-b border-ocean-100 dark:border-ocean-800 bg-gradient-to-r from-muted/20 to-muted/40">
			<h3 class="text-2xl font-bold bg-gradient-to-r from-ocean-700 to-aqua-700 bg-clip-text text-transparent">{getStepTitle(currentStep)}</h3>
			<p class="text-muted-foreground mt-2 text-lg">{getStepDescription(currentStep)}</p>
		</div>

		<!-- Content Area -->
		<div class="flex-1 overflow-hidden">
			{#if currentStep === 1}
				<!-- Step 1: Template Selection -->
				<div class="p-8 text-center space-y-8">
					{#if selectedTemplate}
						<Card class="max-w-lg mx-auto border-2 border-green-200 dark:border-green-800 bg-gradient-to-br from-green-50 to-emerald-50 dark:from-green-950 dark:to-emerald-950 shadow-lg">
							<CardHeader class="pb-3">
								<CardTitle class="flex items-center gap-3 justify-center text-xl">
									<div class="relative">
										<CheckCircle class="h-6 w-6 text-green-600" />
										<div class="absolute inset-0 bg-green-400 rounded-full opacity-20 animate-pulse"></div>
									</div>
									<span class="text-green-700 dark:text-green-300">Template Selected</span>
								</CardTitle>
							</CardHeader>
							<CardContent>
								<div class="space-y-4">
									<div class="text-center">
										<h4 class="text-xl font-bold bg-gradient-to-r from-ocean-700 to-aqua-700 bg-clip-text text-transparent">{selectedTemplate.name}</h4>
										<p class="text-sm text-muted-foreground mt-2">{selectedTemplate.description}</p>
									</div>
									
									<div class="flex flex-wrap gap-2 justify-center">
										<Badge variant="outline" class="bg-gradient-to-r from-ocean-50 to-aqua-50 border-ocean-200 text-ocean-700 font-medium">{selectedTemplate.scraperType}</Badge>
										<Badge variant="secondary" class="bg-gradient-to-r from-purple-50 to-pink-50 border-purple-200 text-purple-700 font-medium">{selectedTemplate.difficultyLevel}</Badge>
										{#if selectedTemplate.isBuiltIn}
											<Badge variant="outline" class="bg-gradient-to-r from-yellow-50 to-amber-50 border-yellow-200 text-yellow-700 font-medium">Built-in</Badge>
										{/if}
									</div>
									
									<div class="bg-gradient-to-r from-muted/20 to-muted/40 rounded-lg p-3">
										<p class="text-sm font-medium text-ocean-700 dark:text-ocean-300">
											{requiredParameters.length} required, {optionalParameters.length} optional parameters
										</p>
									</div>
									
									<Button variant="outline" size="sm" onclick={() => showTemplateSelection = true} class="mt-4">
										<Eye class="h-4 w-4 mr-2" />
										Change Template
									</Button>
								</div>
							</CardContent>
						</Card>
					{:else}
						<div class="space-y-8">
							<div class="max-w-lg mx-auto">
								<div class="relative mb-6">
									<div class="absolute inset-0 bg-ocean-100 dark:bg-ocean-900 rounded-full opacity-20 animate-ping"></div>
									<Settings class="h-24 w-24 text-ocean-400 mx-auto relative z-10" />
								</div>
								<h3 class="text-2xl font-bold bg-gradient-to-r from-ocean-700 to-aqua-700 bg-clip-text text-transparent mb-3">Choose Your Template</h3>
								<p class="text-muted-foreground mb-8 text-lg leading-relaxed max-w-md mx-auto">
									Select a pre-configured template to quickly set up your scraper with proven configurations and best practices.
								</p>
								
								<Button 
									size="lg" 
									class="w-full max-w-sm bg-gradient-to-r from-ocean-600 to-aqua-600 hover:from-ocean-700 hover:to-aqua-700 shadow-lg hover:shadow-xl transition-all text-lg py-3"
									onclick={() => showTemplateSelection = true}
								>
									<Wand2 class="h-5 w-5 mr-2" />
									Browse Templates
								</Button>
							</div>
						</div>
					{/if}
				</div>

			{:else if currentStep === 2}
				<!-- Step 2: Basic Configuration -->
				<div class="p-6 max-w-2xl mx-auto space-y-6">
					<div class="grid gap-6">
						<div class="space-y-2">
							<Label for="scraper-name">Scraper Name *</Label>
							<Input
								id="scraper-name"
								bind:value={scraperName}
								placeholder="Enter a descriptive name for your scraper"
								required
							/>
						</div>

						<div class="space-y-2">
							<Label for="scraper-description">Description *</Label>
							<Textarea
								id="scraper-description"
								bind:value={scraperDescription}
								placeholder="Describe what this scraper does and its purpose"
								rows={3}
								required
							/>
						</div>

						<div class="space-y-2">
							<Label for="target-url">Target URL *</Label>
							<Input
								id="target-url"
								type="url"
								bind:value={targetUrl}
								placeholder="https://example.com/listings"
								required
							/>
							<p class="text-xs text-gray-500">
								The main URL where scraping will begin
							</p>
						</div>

						<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
							<div class="space-y-2">
								<Label for="interval-minutes">Interval (minutes)</Label>
								<Input
									id="interval-minutes"
									type="number"
									bind:value={intervalMinutes}
									min="1"
									max="10080"
									placeholder="60"
								/>
							</div>

							<div class="space-y-2">
								<Label for="timezone">Time Zone</Label>
								<Select.Root value={timeZone} onValueChange={(value: string) => timeZone = value} type="single">
									<Select.Trigger>
										<span>{timeZone}</span>
									</Select.Trigger>
									<Select.Content>
										<Select.Item value="UTC">UTC</Select.Item>
										<Select.Item value="America/New_York">Eastern Time</Select.Item>
										<Select.Item value="America/Chicago">Central Time</Select.Item>
										<Select.Item value="America/Denver">Mountain Time</Select.Item>
										<Select.Item value="America/Los_Angeles">Pacific Time</Select.Item>
									</Select.Content>
								</Select.Root>
							</div>
						</div>

						<div class="space-y-2">
							<Label for="schedule-cron">Cron Schedule (Optional)</Label>
							<Input
								id="schedule-cron"
								bind:value={scheduleCron}
								placeholder="0 */6 * * * (every 6 hours)"
							/>
							<p class="text-xs text-gray-500">
								Leave empty to use interval-based scheduling
							</p>
						</div>
					</div>
				</div>

			{:else if currentStep === 3}
				<!-- Step 3: Template Parameters -->
				<div class="p-6 overflow-y-auto max-h-[60vh]">
					{#if selectedTemplate}
						<TemplateParameterForm 
							template={selectedTemplate}
							onParameterChange={(name: string, value: string | number | boolean | string[]) => {
								scraperTemplateStore.updateParameterValue(name, value);
							}}
							onValidate={validateTemplate}
						/>
					{/if}
				</div>

			{:else if currentStep === 4}
				<!-- Step 4: Review & Create -->
				<div class="p-6 space-y-6 overflow-y-auto max-h-[60vh]">
					<!-- Summary -->
					<Card>
						<CardHeader>
							<CardTitle>Configuration Summary</CardTitle>
						</CardHeader>
						<CardContent class="space-y-4">
							<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
								<div>
									<h4 class="font-medium text-foreground">Basic Details</h4>
									<div class="mt-2 space-y-1 text-sm">
										<div><span class="text-gray-600">Name:</span> {scraperName}</div>
										<div><span class="text-gray-600">Type:</span> {selectedTemplate?.scraperType}</div>
										<div><span class="text-gray-600">Target:</span> {targetUrl}</div>
										<div><span class="text-gray-600">Schedule:</span> 
											{scheduleCron || `Every ${intervalMinutes} minutes`}
										</div>
									</div>
								</div>
								
								<div>
									<h4 class="font-medium text-foreground">Template Info</h4>
									<div class="mt-2 space-y-1 text-sm">
										<div><span class="text-gray-600">Template:</span> {selectedTemplate?.name}</div>
										<div><span class="text-gray-600">Difficulty:</span> {selectedTemplate?.difficultyLevel}</div>
										<div><span class="text-gray-600">Parameters:</span> 
											{Object.keys(parameterValues).length} configured
										</div>
									</div>
								</div>
							</div>
						</CardContent>
					</Card>

					<!-- Parameter Values -->
					{#if Object.keys(parameterValues).length > 0}
						<Card>
							<CardHeader>
								<CardTitle>Configured Parameters</CardTitle>
							</CardHeader>
							<CardContent>
								<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
									{#each Object.entries(parameterValues) as [key, value]}
										<div class="flex justify-between text-sm">
											<span class="text-gray-600">{key}:</span>
											<span class="font-medium">{value}</span>
										</div>
									{/each}
								</div>
							</CardContent>
						</Card>
					{/if}

					<!-- Validation Status -->
					{#if validationResult}
						<Alert class={validationResult.isValid ? 'border-green-200 bg-green-50' : 'border-red-200 bg-red-50'}>
							{#if validationResult.isValid}
								<CheckCircle class="h-4 w-4 text-green-600" />
							{:else}
								<XOctagon class="h-4 w-4 text-red-600" />
							{/if}
							<AlertDescription class={validationResult.isValid ? 'text-green-800' : 'text-red-800'}>
								{#if validationResult.isValid}
									Configuration is valid and ready to create scraper.
								{:else}
									Configuration has {validationResult.errors.length} error(s). Please fix them before proceeding.
								{/if}
							</AlertDescription>
						</Alert>
					{/if}

					<!-- Creation Error -->
					{#if creationError}
						<Alert class="border-red-200 bg-red-50">
							<XOctagon class="h-4 w-4 text-red-600" />
							<AlertDescription class="text-red-800">
								{creationError}
							</AlertDescription>
						</Alert>
					{/if}
				</div>
			{/if}
		</div>

		<!-- Footer -->
		<Dialog.Footer class="flex justify-between border-t-2 border-ocean-200 dark:border-ocean-800 bg-gradient-to-r from-ocean-50 to-aqua-50 dark:from-ocean-950 dark:to-aqua-950 p-6">
			<div class="flex gap-3">
				<Button variant="outline" onclick={handleClose} class="border-red-300 text-red-700 hover:bg-red-50 dark:hover:bg-red-950">
					<X class="h-4 w-4 mr-2" />
					Cancel
				</Button>
				{#if currentStep > 1}
					<Button variant="outline" onclick={previousStep} class="border-ocean-300 text-ocean-700 hover:bg-ocean-100 dark:hover:bg-ocean-900">
						<ArrowLeft class="h-4 w-4 mr-2" />
						Previous
					</Button>
				{/if}
			</div>

			<div class="flex gap-3">
				{#if currentStep === 1 && selectedTemplate}
					<Button onclick={() => showTemplateSelection = true} variant="outline" class="border-purple-300 text-purple-700 hover:bg-purple-50">
						<Eye class="h-4 w-4 mr-2" />
						Change Template
					</Button>
				{/if}

				{#if currentStep < totalSteps}
					<Button onclick={nextStep} disabled={!canProceed} class="bg-gradient-to-r from-ocean-600 to-aqua-600 hover:from-ocean-700 hover:to-aqua-700 shadow-lg disabled:opacity-50 disabled:cursor-not-allowed">
						Next Step
						<ArrowRight class="h-4 w-4 ml-2" />
					</Button>
				{:else}
					<Button 
						onclick={createScraper} 
						disabled={!canProceed || isCreating}
						class="min-w-40 bg-gradient-to-r from-green-600 to-emerald-600 hover:from-green-700 hover:to-emerald-700 shadow-lg disabled:opacity-50 disabled:cursor-not-allowed"
					>
						{#if isCreating}
							<Loader2 class="h-4 w-4 mr-2 animate-spin" />
							Creating Scraper...
						{:else}
							<Play class="h-4 w-4 mr-2" />
							Create Scraper
						{/if}
					</Button>
				{/if}
			</div>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>

<!-- Template Selection Modal -->
<TemplateSelectionModal
	bind:isOpen={showTemplateSelection}
	onSelect={handleTemplateSelect}
	onClose={() => showTemplateSelection = false}
/>