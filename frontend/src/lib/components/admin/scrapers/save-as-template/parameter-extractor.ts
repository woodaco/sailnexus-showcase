/** Pure helper: derive template parameters from a scraper configuration. */
import {
	ParameterType,
	type TemplateParameter
} from '$lib/stores/scraperTemplateStore.svelte';
import type { ScraperConfiguration } from '$lib/types/scraper';

export function extractParametersFromConfig(
	scraperConfig: ScraperConfiguration
): TemplateParameter[] {
	const params: TemplateParameter[] = [];
	let paramId = 1;

	if (scraperConfig.targetUrl) {
		params.push({
			id: paramId++,
			name: 'targetUrl',
			displayName: 'Target URL',
			description: 'The base URL to start scraping from',
			type: ParameterType.Url,
			isRequired: true,
			defaultValue: scraperConfig.targetUrl,
			allowedValues: [],
			helpText: 'The main entry point URL for the scraper',
			displayOrder: 1,
			isAdvanced: false,
			placeholderText: 'https://example.com/listings'
		});
	}

	if (scraperConfig.discoveryConfig) {
		const dc = scraperConfig.discoveryConfig;

		params.push({
			id: paramId++,
			name: 'maxPages',
			displayName: 'Maximum Pages',
			description: 'Maximum number of pages to scrape',
			type: ParameterType.Integer,
			isRequired: false,
			defaultValue: String(dc.max_pages || 50),
			minValue: 1,
			maxValue: 1000,
			allowedValues: [],
			helpText: 'Limits the number of pages processed in a single run',
			displayOrder: 2,
			group: 'Discovery',
			isAdvanced: false
		});

		params.push({
			id: paramId++,
			name: 'maxDepth',
			displayName: 'Crawl Depth',
			description: 'Maximum depth of links to follow',
			type: ParameterType.Integer,
			isRequired: false,
			defaultValue: String(dc.max_depth || 2),
			minValue: 1,
			maxValue: 10,
			allowedValues: [],
			helpText: 'How deep to follow links from the starting page',
			displayOrder: 3,
			group: 'Discovery',
			isAdvanced: false
		});

		params.push({
			id: paramId++,
			name: 'maxListingsToProcess',
			displayName: 'Max Listings',
			description: 'Maximum number of listings to process',
			type: ParameterType.Integer,
			isRequired: false,
			defaultValue: String(dc.max_listings_to_process || 20),
			minValue: 1,
			maxValue: 500,
			allowedValues: [],
			helpText: 'Limits the number of individual listings to extract',
			displayOrder: 4,
			group: 'Discovery',
			isAdvanced: false
		});

		params.push({
			id: paramId++,
			name: 'scoreThreshold',
			displayName: 'Score Threshold',
			description: 'Minimum score for URL relevance',
			type: ParameterType.Decimal,
			isRequired: false,
			defaultValue: String(dc.score_threshold || 0.3),
			minValue: 0,
			maxValue: 1,
			allowedValues: [],
			helpText: 'URLs with scores below this threshold are ignored',
			displayOrder: 5,
			group: 'Discovery',
			isAdvanced: true
		});

		params.push({
			id: paramId++,
			name: 'crawlStrategy',
			displayName: 'Crawl Strategy',
			description: 'How to prioritize URL discovery',
			type: ParameterType.String,
			isRequired: false,
			defaultValue: dc.strategy || 'best_first',
			allowedValues: ['best_first', 'breadth_first', 'depth_first'],
			helpText: 'Algorithm used to prioritize which URLs to visit',
			displayOrder: 6,
			group: 'Discovery',
			isAdvanced: true
		});
	}

	if (scraperConfig.browserConfig) {
		const bc = scraperConfig.browserConfig;

		params.push({
			id: paramId++,
			name: 'headless',
			displayName: 'Headless Mode',
			description: 'Run browser without visible window',
			type: ParameterType.Boolean,
			isRequired: false,
			defaultValue: String(bc.headless ?? true),
			allowedValues: [],
			helpText: 'Disable for debugging, enable for production',
			displayOrder: 10,
			group: 'Browser',
			isAdvanced: true
		});

		params.push({
			id: paramId++,
			name: 'javaScriptEnabled',
			displayName: 'JavaScript Enabled',
			description: 'Enable JavaScript execution in browser',
			type: ParameterType.Boolean,
			isRequired: false,
			defaultValue: String(bc.java_script_enabled ?? true),
			allowedValues: [],
			helpText: 'Required for dynamic content loading',
			displayOrder: 11,
			group: 'Browser',
			isAdvanced: true
		});
	}

	if (scraperConfig.config?.extraction_strategy) {
		const es = scraperConfig.config.extraction_strategy;

		params.push({
			id: paramId++,
			name: 'llmProvider',
			displayName: 'LLM Provider',
			description: 'The LLM provider for extraction',
			type: ParameterType.String,
			isRequired: false,
			defaultValue: es.provider || 'local/granite3.3:8b',
			allowedValues: [],
			helpText: 'Format: provider/model',
			displayOrder: 20,
			group: 'Extraction',
			isAdvanced: false
		});

		params.push({
			id: paramId++,
			name: 'llmTemperature',
			displayName: 'LLM Temperature',
			description: 'Temperature for LLM extraction',
			type: ParameterType.Decimal,
			isRequired: false,
			defaultValue: String(es.temperature || 0.1),
			minValue: 0,
			maxValue: 2,
			allowedValues: [],
			helpText: 'Lower values are more deterministic',
			displayOrder: 21,
			group: 'Extraction',
			isAdvanced: true
		});
	}

	params.push({
		id: paramId++,
		name: 'intervalMinutes',
		displayName: 'Run Interval (minutes)',
		description: 'How often to run the scraper',
		type: ParameterType.Integer,
		isRequired: false,
		defaultValue: String(scraperConfig.intervalMinutes || 60),
		minValue: 5,
		maxValue: 10080,
		allowedValues: [],
		helpText: 'Time between automatic scraper runs',
		displayOrder: 30,
		group: 'Schedule',
		isAdvanced: false
	});

	params.push({
		id: paramId++,
		name: 'scheduleCron',
		displayName: 'Cron Schedule',
		description: 'Custom cron expression for scheduling',
		type: ParameterType.CronExpression,
		isRequired: false,
		defaultValue: scraperConfig.scheduleCron || '',
		allowedValues: [],
		helpText: 'Advanced: Use cron syntax (e.g., "0 */6 * * *")',
		displayOrder: 31,
		group: 'Schedule',
		isAdvanced: true,
		placeholderText: '0 */6 * * *'
	});

	return params;
}

export const PRESET_TAGS = [
	'Boat Listings',
	'Boat Specifications',
	'YachtWorld',
	'SailboatData',
	'Marine Equipment',
	'Classifieds',
	'Marketplace',
	'E-commerce',
	'API Scraper',
	'DOM Scraper',
	'LLM Extraction',
	'CSS Selector'
];

export const PRESET_FEATURES = [
	'Pagination Support',
	'JavaScript Rendering',
	'Anti-Bot Bypass',
	'Rate Limiting',
	'Proxy Support',
	'Image Extraction',
	'Price Tracking',
	'Scheduled Runs',
	'Webhook Notifications',
	'Data Validation',
	'Incremental Updates',
	'Full Rescan',
	'Error Recovery'
];
