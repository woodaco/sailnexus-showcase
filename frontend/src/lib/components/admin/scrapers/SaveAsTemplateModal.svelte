<script lang="ts">
	/**
	 * Save-as-template wizard coordinator. Owns form state + 3-step flow +
	 * persistence. Each step's UI lives in `./save-as-template/*`.
	 */
	import { Button } from '$lib/components/ui/button';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Save, Loader2, AlertTriangle } from '@lucide/svelte';
	import {
		scraperTemplateStore,
		TemplateDifficultyLevel,
		type ScraperTemplate,
		type TemplateParameter
	} from '$lib/stores/scraperTemplateStore.svelte';
	import type { ScraperConfiguration } from '$lib/types/scraper';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import Step1BasicInfo from './save-as-template/Step1BasicInfo.svelte';
	import Step2TagsFeatures from './save-as-template/Step2TagsFeatures.svelte';
	import Step3Parameters from './save-as-template/Step3Parameters.svelte';
	import { extractParametersFromConfig } from './save-as-template/parameter-extractor';

	interface Props {
		isOpen: boolean;
		scraperConfig: ScraperConfiguration;
		onClose: () => void;
		onSuccess?: (template: ScraperTemplate) => void;
	}

	let { isOpen = $bindable(), scraperConfig, onClose, onSuccess }: Props = $props();

	// Form state
	let templateName = $state('');
	let templateDescription = $state('');
	let scraperType = $state('crawl4ai');
	let difficultyLevel = $state<TemplateDifficultyLevel>(TemplateDifficultyLevel.Intermediate);
	let tags = $state<string[]>([]);
	let newTag = $state('');
	let iconUrl = $state('');
	let previewUrl = $state('');
	let documentationUrl = $state('');
	let version = $state('1.0.0');
	let supportedFeatures = $state<string[]>([]);
	let newFeature = $state('');
	let isActive = $state(true);
	let makePublic = $state(false);

	// Parameter state
	let extractedParameters = $state<TemplateParameter[]>([]);
	let parameterEditMode = $state<Record<string, boolean>>({});

	// UI state
	let isSaving = $state(false);
	let saveError = $state<string | null>(null);
	let currentStep = $state(1);
	const totalSteps = 3;

	$effect(() => {
		if (isOpen && scraperConfig) {
			extractedParameters = extractParametersFromConfig(scraperConfig);
			if (!templateName && scraperConfig.name) {
				templateName = `${scraperConfig.name} Template`;
			}
			if (!templateDescription && scraperConfig.description) {
				templateDescription = scraperConfig.description;
			}
		}
	});

	async function handleSave() {
		if (!templateName.trim()) {
			saveError = 'Template name is required';
			return;
		}

		isSaving = true;
		saveError = null;

		try {
			const configJson = JSON.stringify({
				browserConfig: scraperConfig.browserConfig,
				config: scraperConfig.config,
				discoveryConfig: scraperConfig.discoveryConfig,
				domainConfig: scraperConfig.domainConfig,
				extractionConfig: scraperConfig.extractionConfig,
				dataType: scraperConfig.dataType,
				intelligentScrapingEnabled: scraperConfig.intelligentScrapingEnabled,
				boatSpecsEnabled: scraperConfig.boatSpecsEnabled
			});

			const templateData = {
				name: templateName.trim(),
				description: templateDescription.trim(),
				scraperType: scraperType,
				configurationJson: configJson,
				iconUrl: iconUrl.trim() || undefined,
				tags: tags.join(','),
				difficultyLevel: difficultyLevel,
				isActive: isActive,
				parameters: extractedParameters,
				previewUrl: previewUrl.trim() || undefined,
				documentationUrl: documentationUrl.trim() || undefined,
				version: version.trim() || '1.0.0',
				supportedFeatures: supportedFeatures
			};

			const result = await scraperTemplateStore.createTemplate(templateData);

			if (result) {
				notifications.add({
					type: 'success',
					title: 'Template Saved',
					message: `Template "${templateName}" has been saved successfully`,
					duration: 5000
				});

				onSuccess?.(result as ScraperTemplate);
				handleClose();
			}
		} catch (error) {
			saveError = error instanceof Error ? error.message : 'Failed to save template';
		} finally {
			isSaving = false;
		}
	}

	function handleClose() {
		templateName = '';
		templateDescription = '';
		scraperType = 'crawl4ai';
		difficultyLevel = TemplateDifficultyLevel.Intermediate;
		tags = [];
		newTag = '';
		iconUrl = '';
		previewUrl = '';
		documentationUrl = '';
		version = '1.0.0';
		supportedFeatures = [];
		newFeature = '';
		isActive = true;
		makePublic = false;
		extractedParameters = [];
		parameterEditMode = {};
		saveError = null;
		currentStep = 1;
		onClose();
	}

	function nextStep() {
		if (currentStep < totalSteps) currentStep++;
	}

	function previousStep() {
		if (currentStep > 1) currentStep--;
	}

	const canProceed = $derived.by(() => {
		switch (currentStep) {
			case 1:
				return templateName.trim().length > 0;
			case 2:
			case 3:
				return true;
			default:
				return false;
		}
	});

	const progressPercentage = $derived((currentStep / totalSteps) * 100);
</script>

<Dialog.Root
	open={isOpen}
	onOpenChange={(open: boolean) => {
		if (!open) handleClose();
	}}
>
	<Dialog.Content class="max-w-4xl max-h-[90vh] overflow-hidden flex flex-col">
		<Dialog.Header class="border-b pb-4">
			<Dialog.Title class="text-2xl font-bold flex items-center gap-3">
				<div class="p-2 bg-gradient-to-br from-purple-500 to-pink-600 rounded-lg">
					<Save class="h-6 w-6 text-white" />
				</div>
				Save as Template
			</Dialog.Title>
			<p class="text-muted-foreground">
				Create a reusable template from your current scraper configuration
			</p>
		</Dialog.Header>

		<div class="px-6 py-4 border-b bg-muted/30">
			<div class="flex justify-between text-sm mb-2">
				<span class="font-medium">Step {currentStep} of {totalSteps}</span>
				<span class="text-muted-foreground">{Math.round(progressPercentage)}%</span>
			</div>
			<div class="h-2 bg-muted rounded-full overflow-hidden">
				<div
					class="h-full bg-gradient-to-r from-purple-500 to-pink-500 transition-all duration-300"
					style="width: {progressPercentage}%"
				></div>
			</div>
			<div class="flex justify-between mt-2 text-xs text-muted-foreground">
				<span class={currentStep >= 1 ? 'text-purple-600 font-medium' : ''}>Basic Info</span>
				<span class={currentStep >= 2 ? 'text-purple-600 font-medium' : ''}>Categories</span>
				<span class={currentStep >= 3 ? 'text-purple-600 font-medium' : ''}>Parameters</span>
			</div>
		</div>

		<div class="flex-1 overflow-y-auto p-6">
			{#if saveError}
				<Alert class="mb-4 border-red-200 bg-red-50">
					<AlertTriangle class="h-4 w-4 text-red-600" />
					<AlertDescription class="text-red-800">{saveError}</AlertDescription>
				</Alert>
			{/if}

			{#if currentStep === 1}
				<Step1BasicInfo
					bind:templateName
					bind:templateDescription
					bind:scraperType
					bind:difficultyLevel
					bind:iconUrl
					bind:previewUrl
					bind:documentationUrl
					bind:version
					bind:isActive
				/>
			{:else if currentStep === 2}
				<Step2TagsFeatures bind:tags bind:newTag bind:supportedFeatures bind:newFeature />
			{:else if currentStep === 3}
				<Step3Parameters bind:extractedParameters bind:parameterEditMode />
			{/if}
		</div>

		<Dialog.Footer class="border-t pt-4 flex justify-between">
			<div class="flex gap-2">
				<Button variant="outline" onclick={handleClose}>Cancel</Button>
				{#if currentStep > 1}
					<Button variant="outline" onclick={previousStep}>Previous</Button>
				{/if}
			</div>

			<div class="flex gap-2">
				{#if currentStep < totalSteps}
					<Button onclick={nextStep} disabled={!canProceed}>Next</Button>
				{:else}
					<Button
						onclick={handleSave}
						disabled={isSaving || !canProceed}
						class="bg-gradient-to-r from-purple-500 to-pink-600 hover:from-purple-600 hover:to-pink-700"
					>
						{#if isSaving}
							<Loader2 class="h-4 w-4 mr-2 animate-spin" />
							Saving...
						{:else}
							<Save class="h-4 w-4 mr-2" />
							Save Template
						{/if}
					</Button>
				{/if}
			</div>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
