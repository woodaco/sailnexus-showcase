<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { untrack, onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { Button } from '$lib/components/ui';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Label } from '$lib/components/ui/label';
	import { Progress } from '$lib/components/ui/progress';
	import { Separator } from '$lib/components/ui/separator';
	import { Tabs, TabsList, TabsTrigger, TabsContent } from '$lib/components/ui/tabs';
	import {
		Zap, Target, Brain, Globe, Activity, Star,
		Compass, Anchor, Settings
	} from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';
	import type { ScraperTemplate } from '$lib/stores/scraperTemplateStore.svelte';

	// Sub-components
	import ScraperVisualization from './config/ScraperVisualization.svelte';
	import ScraperBasicSettings from './config/ScraperBasicSettings.svelte';
	import ScraperBrowserConfig from './config/ScraperBrowserConfig.svelte';
	import ScraperExtractionConfig from './config/ScraperExtractionConfig.svelte';
	import ScraperAdvancedConfig from './config/ScraperAdvancedConfig.svelte';
	import ScraperTemplateManager from './config/ScraperTemplateManager.svelte';
	import ScraperJsonEditor from './config/ScraperJsonEditor.svelte';

	// LLM server URL is resolved per-request by the Python router from the
	// LlmServer registry. Any base_url we set on a scraper config is
	// ignored downstream — we keep the empty string for UI-display purposes.
	const LLM_BASE_URL = '';

	let {
		existingConfig = null,
		onSave = () => {},
		onCancel = () => {},
		commandCenter = null
	}: {
		existingConfig?: ScraperConfiguration | null;
		onSave?: (config: ScraperConfiguration) => void | Promise<void>;
		onCancel?: () => void;
		commandCenter?: {
			serviceStatus?: { pythonScraper?: string };
			scrapers?: Array<{ id: number; status: string }>;
		} | null;
	} = $props();

	// Snapshot the prop so references below are non-reactive
	const initial = untrack(() => existingConfig != null ? JSON.parse(JSON.stringify(existingConfig)) as ScraperConfiguration : null);

	// State Management - Complete Crawl4AI Configuration
	let config = $state<ScraperConfiguration>({
		id: initial?.id || 0,
		name: initial?.name || '',
		description: initial?.description || '',
		targetUrl: initial?.targetUrl || '',
		isActive: initial?.isActive ?? true,
		scheduleCron: initial?.scheduleCron || '',
		intervalMinutes: initial?.intervalMinutes || 60,
		lastRun: initial?.lastRun,
		nextRun: initial?.nextRun,
		status: initial?.status || 'Idle',
		lastError: initial?.lastError,
		successfulRuns: initial?.successfulRuns || 0,
		failedRuns: initial?.failedRuns || 0,
		totalItemsScraped: initial?.totalItemsScraped || 0,
		intelligentScrapingEnabled: initial?.intelligentScrapingEnabled ?? true,
		dataType: initial?.dataType || 'boat_discovery',
		autoCreateBoatModels: initial?.autoCreateBoatModels ?? true,
		scraperTemplateId: initial?.scraperTemplateId,
		timeZone: initial?.timeZone,
		createdAt: initial?.createdAt || new Date().toISOString(),
		updatedAt: initial?.updatedAt || new Date().toISOString(),
		createdBy: initial?.createdBy || '',
		updatedBy: initial?.updatedBy,
		llmGeneratedTemplateId: initial?.llmGeneratedTemplateId,
		boatSpecsEnabled: initial?.boatSpecsEnabled ?? false,
		specsTargetSites: initial?.specsTargetSites,
		boatSpecsDataType: initial?.boatSpecsDataType,

		browserConfig: {
			headless: initial?.browserConfig?.headless ?? true,
			java_script_enabled: initial?.browserConfig?.java_script_enabled ?? true,
			user_agent: initial?.browserConfig?.user_agent || 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36'
		},

		config: {
			wait_until: initial?.config?.wait_until || 'networkidle',
			page_timeout: initial?.config?.page_timeout || 45000,
			simulate_user: initial?.config?.simulate_user ?? true,
			magic: initial?.config?.magic ?? true,
			screenshot: initial?.config?.screenshot ?? false,
			exclude_external_links: initial?.config?.exclude_external_links ?? true,
			excluded_tags: initial?.config?.excluded_tags || ['nav', 'footer', 'aside', 'script', 'style'],
			extraction_strategy: {
				provider: initial?.config?.extraction_strategy?.provider || 'local/granite3.3:8b',
				model: initial?.config?.extraction_strategy?.model || 'granite3.3:8b',
				base_url: initial?.config?.extraction_strategy?.base_url || LLM_BASE_URL,
				instruction: initial?.config?.extraction_strategy?.instruction || 'Extract boat listings with all details according to the provided schema.',
				temperature: initial?.config?.extraction_strategy?.temperature || 0.1
			}
		},

		discoveryConfig: {
			url_patterns: initial?.discoveryConfig?.url_patterns || ['*boat*', '*sailboat*', '*yacht*'],
			exclude_patterns: initial?.discoveryConfig?.exclude_patterns || ['/search*', '/filter*'],
			keywords: initial?.discoveryConfig?.keywords || ['sailboat', 'yacht', 'boat', 'sailing', 'marine'],
			content_query: initial?.discoveryConfig?.content_query || 'sailboat yacht boat listing specifications',
			max_depth: initial?.discoveryConfig?.max_depth || 2,
			max_pages: initial?.discoveryConfig?.max_pages || 50,
			max_listings_to_process: initial?.discoveryConfig?.max_listings_to_process || 20,
			score_threshold: initial?.discoveryConfig?.score_threshold || 0.3,
			relevance_threshold: initial?.discoveryConfig?.relevance_threshold || 0.4,
			fallback_patterns: initial?.discoveryConfig?.fallback_patterns || [],
			strategy: initial?.discoveryConfig?.strategy || 'best_first',
			include_external: initial?.discoveryConfig?.include_external ?? false,
			scorer_weight: initial?.discoveryConfig?.scorer_weight || 1.0,
			page_timeout: initial?.discoveryConfig?.page_timeout || 30000,
			simulate_user: initial?.discoveryConfig?.simulate_user ?? true,
			magic: initial?.discoveryConfig?.magic ?? true,
			word_count_threshold: initial?.discoveryConfig?.word_count_threshold || 100,
			bypass_cache: initial?.discoveryConfig?.bypass_cache ?? false,
			use_sitemap_fallback: initial?.discoveryConfig?.use_sitemap_fallback ?? true,
			use_adaptive_fallback: initial?.discoveryConfig?.use_adaptive_fallback ?? true,
			min_results_threshold: initial?.discoveryConfig?.min_results_threshold || 5,
			adaptive_query: initial?.discoveryConfig?.adaptive_query || 'sailboat yacht boat specifications listing for sale',
			adaptive_strategy: initial?.discoveryConfig?.adaptive_strategy || 'embedding',
			adaptive_max_pages: initial?.discoveryConfig?.adaptive_max_pages || 100,
			adaptive_confidence: initial?.discoveryConfig?.adaptive_confidence || 0.8,
			adaptive_top_k: initial?.discoveryConfig?.adaptive_top_k || 10,
			verbose: initial?.discoveryConfig?.verbose ?? false
		},

		domainConfig: {
			name: initial?.domainConfig?.name || 'Boat Specifications Site',
			target_data_types: initial?.domainConfig?.target_data_types || ['boat_discovery', 'boat_specifications'],
			target_domains: initial?.domainConfig?.target_domains || ['sailboatdata.com', 'yachtworld.com'],
			url_patterns: initial?.domainConfig?.url_patterns || ['/boat/', '/sailboat/', '/specifications'],
			keywords: initial?.domainConfig?.keywords || ['specifications', 'details', 'technical', 'performance'],
			enhanced_data_type: initial?.domainConfig?.enhanced_data_type || 'boat_specifications'
		},

		extractionConfig: {
			data_array_key: initial?.extractionConfig?.data_array_key || 'boats',
			data_type_mappings: initial?.extractionConfig?.data_type_mappings || {
				'boat_discovery': 'boats',
				'boat_specifications': 'specifications',
				'boat_listings': 'listings'
			},
			url_fields: initial?.extractionConfig?.url_fields || ['detail_url', 'url', 'link', 'href'],
			css_selectors: initial?.extractionConfig?.css_selectors || {
				'title': 'h1, .title, .boat-name',
				'price': '.price, .asking-price, [data-price]',
				'make': '.make, .manufacturer, .builder',
				'model': '.model, .boat-model'
			},
			xpath_selectors: initial?.extractionConfig?.xpath_selectors || {},
			content_areas: initial?.extractionConfig?.content_areas || ['.main-content', '.listing-details'],
			exclude_areas: initial?.extractionConfig?.exclude_areas || ['.navigation', '.footer', '.sidebar']
		},

		boatSpecsSchema: initial?.boatSpecsSchema,
		scraperRuns: initial?.scraperRuns || []
	});

	let loading = $state(false);
	let errors = $state<Record<string, string>>({});
	let isValidating = $state(false);
	let validationComplete = $state(false);
	let scraperHealthStatus = $state<{ isHealthy?: boolean; status?: string; message?: string } | null>(null);
	let pythonServiceConnected = $state(false);
	let liveProgressData = $state<{ stage: string; itemsScraped: number; currentUrl?: string; runId: number } | null>(null);

	// Tab Management
	let activeTab = $state('mission');
	let showJsonPreview = $state(false);
	let tabProgress = $state({
		mission: 0,
		discovery: 0,
		extraction: 0,
		domain: 0,
		browser: 0,
		advanced: 0
	});

	// Dynamic input arrays
	let urlPatterns = $state([...config.discoveryConfig!.url_patterns]);
	let excludePatterns = $state([...config.discoveryConfig!.exclude_patterns]);
	let keywords = $state([...config.discoveryConfig!.keywords]);
	let targetDomains = $state([...config.domainConfig!.target_domains]);
	let cssSelectors = $state(Object.entries(config.extractionConfig!.css_selectors));
	let xpathSelectors = $state(Object.entries(config.extractionConfig!.xpath_selectors));

	// Slider values
	let scoreThreshold = $state([config.discoveryConfig!.score_threshold]);
	let relevanceThreshold = $state([config.discoveryConfig!.relevance_threshold]);
	let temperatureValue = $state([config.config!.extraction_strategy.temperature]);

	// String representations of arrays
	let urlFieldsString = $state(config.extractionConfig!.url_fields.join(', '));
	let excludedTagsString = $state(config.config!.excluded_tags.join(', '));

	// Visualization component reference
	let visualization: ScraperVisualization;

	// Sync arrays back to config object
	function syncArraysToConfig() {
		config.discoveryConfig!.url_patterns = [...urlPatterns];
		config.discoveryConfig!.exclude_patterns = [...excludePatterns];
		config.discoveryConfig!.keywords = [...keywords];
		config.domainConfig!.target_domains = [...targetDomains];
		config.extractionConfig!.css_selectors = Object.fromEntries(cssSelectors);
		config.extractionConfig!.xpath_selectors = Object.fromEntries(xpathSelectors);
		config.discoveryConfig!.score_threshold = scoreThreshold[0];
		config.discoveryConfig!.relevance_threshold = relevanceThreshold[0];
		config.config!.extraction_strategy.temperature = temperatureValue[0];
		config.extractionConfig!.url_fields = urlFieldsString.split(',').map(s => s.trim()).filter(s => s);
		config.config!.excluded_tags = excludedTagsString.split(',').map(s => s.trim()).filter(s => s);
	}

	// Dynamic Array Management
	function addToArray(arrayName: 'urlPatterns' | 'excludePatterns' | 'keywords' | 'targetDomains' | 'cssSelectors' | 'xpathSelectors') {
		switch (arrayName) {
			case 'urlPatterns': urlPatterns = [...urlPatterns, '']; break;
			case 'excludePatterns': excludePatterns = [...excludePatterns, '']; break;
			case 'keywords': keywords = [...keywords, '']; break;
			case 'targetDomains': targetDomains = [...targetDomains, '']; break;
			case 'cssSelectors': cssSelectors = [...cssSelectors, ['', '']]; break;
			case 'xpathSelectors': xpathSelectors = [...xpathSelectors, ['', '']]; break;
		}
		syncArraysToConfig();
	}

	function removeFromArray(arrayName: 'urlPatterns' | 'excludePatterns' | 'keywords' | 'targetDomains' | 'cssSelectors' | 'xpathSelectors', index: number) {
		switch (arrayName) {
			case 'urlPatterns': urlPatterns = urlPatterns.filter((_, i) => i !== index); break;
			case 'excludePatterns': excludePatterns = excludePatterns.filter((_, i) => i !== index); break;
			case 'keywords': keywords = keywords.filter((_, i) => i !== index); break;
			case 'targetDomains': targetDomains = targetDomains.filter((_, i) => i !== index); break;
			case 'cssSelectors': cssSelectors = cssSelectors.filter((_, i) => i !== index); break;
			case 'xpathSelectors': xpathSelectors = xpathSelectors.filter((_, i) => i !== index); break;
		}
		syncArraysToConfig();
	}

	// Configuration Presets
	const boatSpecsPreset = {
		name: 'SailboatData Scraper',
		description: 'Comprehensive boat specifications scraper for sailboatdata.com',
		targetUrl: 'https://sailboatdata.com',
		dataType: 'boat_specifications',
		discoveryConfig: {
			url_patterns: ['*sailboat*', '*boat*', '/specifications*'],
			exclude_patterns: ['/search*', '/filter*', '/login*'],
			keywords: ['sailboat', 'yacht', 'specifications', 'technical', 'performance'],
			content_query: 'sailboat yacht boat specifications technical details performance',
			max_depth: 3, max_pages: 100, max_listings_to_process: 50,
			score_threshold: 0.4, relevance_threshold: 0.5,
			fallback_patterns: [] as string[], strategy: 'best_first', include_external: false,
			scorer_weight: 1.0, page_timeout: 30000, simulate_user: true, magic: true,
			word_count_threshold: 100, bypass_cache: false, use_sitemap_fallback: true,
			use_adaptive_fallback: true, min_results_threshold: 5,
			adaptive_query: 'sailboat yacht boat specifications technical details performance',
			adaptive_strategy: 'embedding', adaptive_max_pages: 100,
			adaptive_confidence: 0.8, adaptive_top_k: 10, verbose: false
		},
		domainConfig: {
			name: 'SailboatData Specifications',
			target_data_types: ['boat_discovery', 'boat_specifications'],
			target_domains: ['sailboatdata.com'],
			url_patterns: ['/sailboat/', '/specifications'],
			keywords: ['specifications', 'details', 'technical', 'performance', 'dimensions'],
			enhanced_data_type: 'boat_specifications'
		},
		extractionConfig: {
			data_array_key: 'boats',
			css_selectors: {
				'title': 'h1, .boat-name, .title',
				'make': '.manufacturer, .builder, .make',
				'model': '.model, .boat-model',
				'year': '.year, .build-year',
				'length': '.loa, .length-overall, .length',
				'beam': '.beam, .width',
				'draft': '.draft, .depth'
			}
		}
	};

	function applyPreset(preset: string) {
		if (preset === 'boat_specs') {
			config.name = boatSpecsPreset.name;
			config.description = boatSpecsPreset.description;
			config.targetUrl = boatSpecsPreset.targetUrl;
			config.dataType = boatSpecsPreset.dataType;
			config.discoveryConfig = { ...config.discoveryConfig!, ...boatSpecsPreset.discoveryConfig };
			config.domainConfig = { ...config.domainConfig!, ...boatSpecsPreset.domainConfig };
			config.extractionConfig = { ...config.extractionConfig!, ...boatSpecsPreset.extractionConfig };

			urlPatterns = [...boatSpecsPreset.discoveryConfig.url_patterns];
			excludePatterns = [...boatSpecsPreset.discoveryConfig.exclude_patterns];
			keywords = [...boatSpecsPreset.discoveryConfig.keywords];
			targetDomains = [...boatSpecsPreset.domainConfig.target_domains];
			cssSelectors = Object.entries(boatSpecsPreset.extractionConfig.css_selectors);
			scoreThreshold = [boatSpecsPreset.discoveryConfig.score_threshold];
			relevanceThreshold = [boatSpecsPreset.discoveryConfig.relevance_threshold];
			urlFieldsString = config.extractionConfig!.url_fields.join(', ');
			excludedTagsString = config.config!.excluded_tags.join(', ');
		}
	}

	// Template loading
	function handleLoadFromTemplate(template: ScraperTemplate) {
		try {
			const templateConfig = JSON.parse(template.configurationJson);

			if (templateConfig.browserConfig) {
				config.browserConfig = { ...config.browserConfig!, ...templateConfig.browserConfig };
			}
			if (templateConfig.config) {
				config.config = { ...config.config!, ...templateConfig.config };
			}
			if (templateConfig.discoveryConfig) {
				config.discoveryConfig = { ...config.discoveryConfig!, ...templateConfig.discoveryConfig };
				urlPatterns = [...(templateConfig.discoveryConfig.url_patterns || [])];
				excludePatterns = [...(templateConfig.discoveryConfig.exclude_patterns || [])];
				keywords = [...(templateConfig.discoveryConfig.keywords || [])];
				scoreThreshold = [templateConfig.discoveryConfig.score_threshold || 0.3];
				relevanceThreshold = [templateConfig.discoveryConfig.relevance_threshold || 0.4];
			}
			if (templateConfig.domainConfig) {
				config.domainConfig = { ...config.domainConfig!, ...templateConfig.domainConfig };
				targetDomains = [...(templateConfig.domainConfig.target_domains || [])];
			}
			if (templateConfig.extractionConfig) {
				config.extractionConfig = { ...config.extractionConfig!, ...templateConfig.extractionConfig };
				cssSelectors = Object.entries(templateConfig.extractionConfig.css_selectors || {});
				xpathSelectors = Object.entries(templateConfig.extractionConfig.xpath_selectors || {});
				urlFieldsString = (templateConfig.extractionConfig.url_fields || []).join(', ');
			}
			if (templateConfig.dataType) config.dataType = templateConfig.dataType;
			if (templateConfig.intelligentScrapingEnabled !== undefined) {
				config.intelligentScrapingEnabled = templateConfig.intelligentScrapingEnabled;
			}
			if (config.config?.extraction_strategy?.temperature) {
				temperatureValue = [config.config.extraction_strategy.temperature];
			}
			if (config.config?.excluded_tags) {
				excludedTagsString = config.config.excluded_tags.join(', ');
			}
			if (!config.name || config.name.trim() === '') {
				config.name = `${template.name} - ${new Date().toLocaleDateString()}`;
			}
			if (!config.description || config.description.trim() === '') {
				config.description = `Based on template: ${template.name}`;
			}
			config.scraperTemplateId = template.id;
		} catch (error) {
			logger.error('Failed to load template configuration:', error);
			errors.template = 'Failed to load template configuration';
		}
	}

	function handleTemplateSaved(_template: ScraperTemplate) {
		// Template saved successfully
	}

	// Tab Progress Calculation
	const tabProgressCalculation = $derived.by(() => {
		const progress = { mission: 0, discovery: 0, extraction: 0, domain: 0, browser: 0, advanced: 0 };

		if (config.name?.trim()) progress.mission += 25;
		if (config.targetUrl?.trim()) progress.mission += 25;
		if (config.description?.trim()) progress.mission += 25;
		if (config.dataType?.trim()) progress.mission += 25;

		if (urlPatterns.length > 0 && urlPatterns[0]?.trim()) progress.discovery += 17;
		if (keywords.length > 0 && keywords[0]?.trim()) progress.discovery += 17;
		if (config.discoveryConfig!.strategy) progress.discovery += 16;
		if (config.discoveryConfig!.max_pages > 0) progress.discovery += 17;
		if (config.discoveryConfig!.max_depth > 0) progress.discovery += 16;
		if (config.discoveryConfig!.score_threshold > 0) progress.discovery += 17;

		if (config.config!.extraction_strategy.provider?.trim()) progress.extraction += 20;
		if (config.config!.extraction_strategy.model?.trim()) progress.extraction += 20;
		if (config.config!.extraction_strategy.base_url?.trim()) progress.extraction += 20;
		if (config.config!.extraction_strategy.instruction?.trim()) progress.extraction += 20;
		if (cssSelectors.length > 0) progress.extraction += 20;

		if (targetDomains.length > 0 && targetDomains[0]?.trim()) progress.domain += 25;
		if (config.domainConfig!.name?.trim()) progress.domain += 25;
		if (config.extractionConfig!.data_array_key?.trim()) progress.domain += 25;
		if (Object.keys(config.extractionConfig!.data_type_mappings).length > 0) progress.domain += 25;

		if (config.browserConfig!.user_agent?.trim()) progress.browser += 25;
		if (config.config!.wait_until?.trim()) progress.browser += 25;
		if (config.config!.page_timeout > 0) progress.browser += 25;
		if (config.config!.excluded_tags.length > 0) progress.browser += 25;

		if (validationComplete) progress.advanced += 33;
		if (pythonServiceConnected) progress.advanced += 33;
		if (config.scheduleCron?.trim()) progress.advanced += 34;

		return progress;
	});

	$effect(() => { tabProgress = tabProgressCalculation; });

	// Real Scraper Integration Progress
	const progressSteps = $derived.by(() => {
		let progress = 0;
		if (config.name && config.name.length > 0) progress += 10;
		if (config.targetUrl && config.targetUrl.length > 0) progress += 15;

		const pythonServiceHealth = commandCenter?.serviceStatus?.pythonScraper;
		if (pythonServiceHealth === 'healthy' || pythonServiceHealth === 'connected') progress += 25;

		const currentScraper = existingConfig && commandCenter?.scrapers ?
			commandCenter.scrapers.find((s) => s.id === existingConfig.id) : null;
		if (currentScraper) {
			const isOperational = ['Idle', 'Running'].includes(currentScraper.status);
			if (isOperational) {
				progress += 25;
				if (currentScraper.status === 'Running' && liveProgressData) {
					const stageProgress: Record<string, number> = {
						'url_discovery': 5, 'processing_listings': 10,
						'extraction_success': 15, 'data_processing': 10
					};
					progress += stageProgress[liveProgressData.stage] || 5;
				}
			}
		}
		if (validationComplete) progress += 25;
		return Math.min(progress, 100);
	});

	// Python Service Connection Check
	async function checkPythonServiceConnection() {
		try {
			const response = await apiService.get('/api/scrapers/python-health', { silent: true });
			if (response.success) {
				pythonServiceConnected = true;
				scraperHealthStatus = { status: 'healthy', message: 'Python service connected' };
			} else {
				pythonServiceConnected = false;
				scraperHealthStatus = { status: 'error', message: 'Python service unavailable' };
			}
		} catch (error) {
			pythonServiceConnected = false;
			scraperHealthStatus = { status: 'error', message: 'Failed to connect to Python service' };
			logger.warn('Python service check failed', { error: error instanceof Error ? error.message : String(error) });
		}
	}

	// Configuration Testing
	let testingConfig = $state(false);
	async function testConfiguration() {
		if (!pythonServiceConnected) return;
		testingConfig = true;
		try {
			syncArraysToConfig();
			const testPayload = {
				url: config.targetUrl, config: config.config,
				browser_config: config.browserConfig, discovery_config: config.discoveryConfig,
				domain_config: config.domainConfig, extraction_config: config.extractionConfig,
				data_type: config.dataType, run_id: 9999, scraper_id: 0, use_intelligent_discovery: true
			};
			const response = await apiService.post('/api/scrapers/test-configuration', testPayload);
			if (!response.success) {
				logger.error('Configuration test returned failure:', response.error);
			}
		} catch (error) {
			logger.error('Configuration test failed:', error);
		} finally { testingConfig = false; }
	}

	// JSON Export
	function exportConfiguration() {
		syncArraysToConfig();
		const exportData = {
			config,
			metadata: { created: new Date().toISOString(), version: '1.0', type: 'crawl4ai_scraper_config' }
		};
		const blob = new Blob([JSON.stringify(exportData, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `${config.name || 'scraper'}_config.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
	}

	// URL Validation
	async function validateUrl(url: string) {
		if (!url) return;
		isValidating = true;
		try {
			const response = await apiService.post<{ isValid: boolean; message?: string }>('/api/scrapers/validate-url', { url });
			if (response.success && response.data) {
				validationComplete = response.data.isValid;
				if (!response.data.isValid) { errors.TargetUrl = response.data.message || 'Invalid URL'; }
			} else {
				errors.TargetUrl = response.error || 'Failed to validate URL';
			}
		} catch (error) {
			errors.TargetUrl = 'Network error validating URL';
			logger.error('URL validation failed:', error);
		} finally { isValidating = false; }
	}

	// Form Submission
	async function handleSave() {
		loading = true;
		try {
			syncArraysToConfig();
			const newErrors: Record<string, string> = {};
			if (!config.name.trim()) { newErrors.name = 'Scraper name is required'; }
			if (!config.targetUrl.trim()) { newErrors.targetUrl = 'Target URL is required'; }

			if (Object.keys(newErrors).length > 0) {
				errors = newErrors;
				loading = false;
				visualization?.shakeErrors();
				return;
			}
			await onSave(config);
		} catch (error) {
			errors.save = 'Failed to save configuration';
			logger.error('Save failed:', error);
		} finally { loading = false; }
	}

	onMount(async () => {
		await checkPythonServiceConnection();

		if (existingConfig) {
			import('$lib/services/signalrService.svelte').then(({ signalrService }) => {
				const handleProgress = (...args: unknown[]) => {
					const data = args[0] as { runId?: number; pythonService?: boolean; stage?: string; itemsScraped?: number; currentUrl?: string };
					if (data.runId && data.pythonService) {
						liveProgressData = {
							stage: data.stage ?? '', itemsScraped: data.itemsScraped || 0,
							currentUrl: data.currentUrl, runId: data.runId
						};
					}
				};
				signalrService.on('ScrapingProgress', handleProgress);
				return () => { signalrService.off('ScrapingProgress', handleProgress); };
			});
		}
	});

</script>

<ScraperVisualization bind:this={visualization} />

<!-- Configuration Form -->
<div class="w-full">
	<Card class="w-full relative overflow-hidden">

		<CardHeader class="relative">
			<div class="flex items-center justify-between">
				<div class="flex items-center space-x-3">
					<div class="p-2 rounded-lg bg-gradient-to-br from-ocean-500 to-aqua-600">
						<Brain class="w-6 h-6 text-white" />
					</div>
					<div>
						<CardTitle class="text-2xl font-display bg-gradient-to-r from-ocean-300 to-aqua-400 bg-clip-text text-transparent">
							{existingConfig ? 'Update' : 'Create'} Scraper
						</CardTitle>
						<p class="text-muted-foreground text-sm">Configure your scraping agent</p>
					</div>
				</div>
				<div class="flex items-center space-x-2 flex-wrap gap-2">
					<ScraperTemplateManager
						{config}
						onLoadFromTemplate={handleLoadFromTemplate}
						onApplyPreset={applyPreset}
						onPlayClickSound={() => {}}
						onSyncArrays={syncArraysToConfig}
						onTemplateSaved={handleTemplateSaved}
					/>

					<Badge variant="outline" class="border-ocean-400 text-ocean-300">
						<Zap class="w-3 h-3 mr-1" />
						LLM Powered
					</Badge>
				</div>
			</div>
		</CardHeader>

		<CardContent class="relative space-y-6">
			<!-- Progress Bar -->
			<div class="space-y-2">
				<div class="flex items-center justify-between">
					<Label class="text-sm font-medium text-ocean-300">Configuration Progress</Label>
					<div class="flex items-center space-x-2">
						{#if liveProgressData}
							<Badge variant="outline" class="border-cyan-400 text-cyan-300 text-xs animate-pulse">
								<Activity class="w-3 h-3 mr-1" />
								{liveProgressData.stage?.replace('_', ' ') || 'Active'} - {liveProgressData.itemsScraped || 0} items
							</Badge>
						{/if}
						<span class="text-xs text-muted-foreground">{progressSteps}% Complete</span>
					</div>
				</div>
				<div class="relative">
					<Progress
						value={progressSteps}
						class="progress-glow h-2 bg-gradient-to-r from-ocean-900 to-aqua-900"
					/>
					{#if progressSteps === 100}
						<div class="absolute inset-0 bg-gradient-to-r from-green-500/20 to-emerald-500/20 rounded-full animate-pulse"></div>
					{/if}
					{#if liveProgressData}
						<div class="absolute inset-0 bg-gradient-to-r from-cyan-500/20 to-blue-500/20 rounded-full animate-pulse"></div>
					{/if}
				</div>
			</div>

			<Separator class="bg-gradient-to-r from-transparent via-ocean-500/30 to-transparent" />

			<!-- Tabbed Configuration Interface -->
			<Tabs bind:value={activeTab} class="w-full">
				<TabsList class="grid w-full grid-cols-6 bg-gradient-to-r from-ocean-900/30 to-aqua-900/30 border border-ocean-500/30">
					<TabsTrigger
						value="mission"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Target class="w-4 h-4" />
							<span class="hidden sm:inline">Basic</span>
						</div>
						{#if tabProgress.mission > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
					<TabsTrigger
						value="discovery"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Compass class="w-4 h-4" />
							<span class="hidden sm:inline">URLs</span>
						</div>
						{#if tabProgress.discovery > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
					<TabsTrigger
						value="extraction"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Brain class="w-4 h-4" />
							<span class="hidden sm:inline">Extraction</span>
						</div>
						{#if tabProgress.extraction > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
					<TabsTrigger
						value="domain"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Anchor class="w-4 h-4" />
							<span class="hidden sm:inline">Domain</span>
						</div>
						{#if tabProgress.domain > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
					<TabsTrigger
						value="browser"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Globe class="w-4 h-4" />
							<span class="hidden sm:inline">Browser</span>
						</div>
						{#if tabProgress.browser > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
					<TabsTrigger
						value="advanced"
						class="data-[state=active]:bg-gradient-to-r data-[state=active]:from-ocean-500 data-[state=active]:to-aqua-600 data-[state=active]:text-white transition-all duration-300 hover:bg-ocean-500/20"
					>
						<div class="flex items-center space-x-2">
							<Settings class="w-4 h-4" />
							<span class="hidden sm:inline">Advanced</span>
						</div>
						{#if tabProgress.advanced > 0}
							<div class="absolute -top-1 -right-1 w-2 h-2 bg-green-400 rounded-full animate-pulse"></div>
						{/if}
					</TabsTrigger>
				</TabsList>

				<!-- Basic Tab -->
				<TabsContent value="mission" class="space-y-6">
					<ScraperBasicSettings
						{config}
						{errors}
						{isValidating}
						{validationComplete}
						onValidateUrl={validateUrl}
						onInputFocus={(name) => visualization?.handleInputFocus(name)}
						onInputBlur={(name) => visualization?.handleInputBlur(name)}
						onPlayClickSound={() => {}}
					/>
				</TabsContent>

				<!-- URLs Tab -->
				<TabsContent value="discovery" class="space-y-6">
					<ScraperAdvancedConfig
						section="discovery"
						{config}
						{urlPatterns}
						{excludePatterns}
						{keywords}
						{targetDomains}
						{scoreThreshold}
						{relevanceThreshold}
						{urlFieldsString}
						{excludedTagsString}
						{pythonServiceConnected}
						{validationComplete}
						{testingConfig}
						onAddToArray={addToArray}
						onRemoveFromArray={removeFromArray}
						onSyncArrays={syncArraysToConfig}
						onCheckConnection={checkPythonServiceConnection}
						onTestConfiguration={testConfiguration}
						onExportConfiguration={exportConfiguration}
						onToggleJsonPreview={() => showJsonPreview = !showJsonPreview}
					/>
				</TabsContent>

				<!-- Extraction Tab -->
				<TabsContent value="extraction" class="space-y-6">
					<ScraperExtractionConfig
						{config}
						{cssSelectors}
						{xpathSelectors}
						{temperatureValue}
						onAddToArray={addToArray}
						onRemoveFromArray={removeFromArray}
						onSyncArrays={syncArraysToConfig}
						{LLM_BASE_URL}
					/>
				</TabsContent>

				<!-- Domain Tab -->
				<TabsContent value="domain" class="space-y-6">
					<ScraperAdvancedConfig
						section="domain"
						{config}
						{urlPatterns}
						{excludePatterns}
						{keywords}
						{targetDomains}
						{scoreThreshold}
						{relevanceThreshold}
						{urlFieldsString}
						{excludedTagsString}
						{pythonServiceConnected}
						{validationComplete}
						{testingConfig}
						onAddToArray={addToArray}
						onRemoveFromArray={removeFromArray}
						onSyncArrays={syncArraysToConfig}
						onCheckConnection={checkPythonServiceConnection}
						onTestConfiguration={testConfiguration}
						onExportConfiguration={exportConfiguration}
						onToggleJsonPreview={() => showJsonPreview = !showJsonPreview}
					/>
				</TabsContent>

				<!-- Browser Tab -->
				<TabsContent value="browser" class="space-y-6">
					<ScraperBrowserConfig {config} />
				</TabsContent>

				<!-- Advanced Tab -->
				<TabsContent value="advanced" class="space-y-6">
					<ScraperAdvancedConfig
						section="advanced"
						{config}
						{urlPatterns}
						{excludePatterns}
						{keywords}
						{targetDomains}
						{scoreThreshold}
						{relevanceThreshold}
						{urlFieldsString}
						{excludedTagsString}
						{pythonServiceConnected}
						{validationComplete}
						{testingConfig}
						onAddToArray={addToArray}
						onRemoveFromArray={removeFromArray}
						onSyncArrays={syncArraysToConfig}
						onCheckConnection={checkPythonServiceConnection}
						onTestConfiguration={testConfiguration}
						onExportConfiguration={exportConfiguration}
						onToggleJsonPreview={() => showJsonPreview = !showJsonPreview}
					/>
				</TabsContent>
			</Tabs>

			<!-- JSON Preview -->
			<ScraperJsonEditor {config} visible={showJsonPreview} />

			<Separator class="bg-gradient-to-r from-transparent via-ocean-500/30 to-transparent" />

			<!-- Action Buttons -->
			<div class="flex items-center justify-between pt-4">
				<Button
					variant="outline"
					onclick={() => onCancel()}
					class="border-ocean-600/50 hover:border-ocean-400 hover:bg-ocean-900/20"
				>
					Cancel
				</Button>

				<Button
					onclick={handleSave}
					disabled={loading || (!config.name.trim() || !config.targetUrl.trim())}
					class="px-8"
				>
					{#if loading}
						<Activity class="w-4 h-4 mr-2 animate-spin" />
						Saving...
					{:else}
						<Star class="w-4 h-4 mr-2" />
						{existingConfig ? 'Update Scraper' : 'Create Scraper'}
					{/if}
				</Button>
			</div>
		</CardContent>
	</Card>
</div>

