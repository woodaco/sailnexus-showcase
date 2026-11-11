import { apiService } from '$lib/services/apiService';
import { authStore } from '$lib/stores/authStore.svelte';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('ScraperTemplateStore');

export interface TemplateParameter {
	id: number;
	name: string;
	displayName: string;
	description: string;
	type: ParameterType;
	isRequired: boolean;
	defaultValue?: string;
	validationRegex?: string;
	validationMessage?: string;
	minValue?: number;
	maxValue?: number;
	allowedValues: string[];
	helpText?: string;
	displayOrder: number;
	group?: string;
	isAdvanced: boolean;
	placeholderText?: string;
}

export interface ScraperTemplate {
	id: number;
	name: string;
	description: string;
	scraperType: string;
	configurationJson: string;
	iconUrl?: string;
	tags?: string;
	difficultyLevel: TemplateDifficultyLevel;
	isBuiltIn: boolean;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
	createdBy?: string;
	updatedBy?: string;
	parameters: TemplateParameter[];
	usageStats?: TemplateUsageStats;
	previewUrl?: string;
	documentationUrl?: string;
	version?: string;
	supportedFeatures: string[];
}

export interface TemplateUsageStats {
	usageCount: number;
	lastUsed?: string;
	activeScrapersCount: number;
	averageSuccessRate: number;
	popularParameterValues: string[];
	usageByMonth: Record<string, number>;
}

export interface TemplateSearchRequest {
	query?: string;
	scraperType?: string;
	difficultyLevel?: TemplateDifficultyLevel;
	tags: string[];
	isBuiltIn?: boolean;
	isActive?: boolean;
	page: number;
	pageSize: number;
	sortBy: string;
	sortOrder: string;
}

export interface TemplateSearchResult {
	templates: ScraperTemplate[];
	totalCount: number;
	page: number;
	pageSize: number;
	totalPages: number;
	scraperTypeCounts: Record<string, number>;
	difficultyLevelCounts: Record<string, number>;
	availableTags: string[];
}

export interface CreateScraperFromTemplateRequest {
	templateId: number;
	name: string;
	description: string;
	targetUrl: string;
	scheduleCron?: string;
	intervalMinutes?: number;
	parameterValues: Record<string, unknown>;
	isActive: boolean;
	timeZone?: string;
}

export interface TemplateValidationResult {
	isValid: boolean;
	errors: string[];
	warnings: string[];
	parameterValidations: ParameterValidation[];
	generatedConfiguration?: string;
	resolvedParameters: Record<string, unknown>;
}

export interface ParameterValidation {
	parameterName: string;
	isValid: boolean;
	error?: string;
	warning?: string;
	resolvedValue?: unknown;
}

export interface TemplateComparison {
	templates: ScraperTemplate[];
	commonFeatures: string[];
	uniqueFeatures: string[];
	featureComparison: Record<string, string[]>;
	parameterComparison: Record<string, TemplateParameter>;
}

export enum ParameterType {
	String = 'String',
	Integer = 'Integer',
	Decimal = 'Decimal',
	Boolean = 'Boolean',
	Url = 'Url',
	Email = 'Email',
	CssSelector = 'CssSelector',
	XPath = 'XPath',
	JsonPath = 'JsonPath',
	Regex = 'Regex',
	CronExpression = 'CronExpression',
	TimeZone = 'TimeZone',
	Duration = 'Duration',
	FileSize = 'FileSize',
	List = 'List',
	Dictionary = 'Dictionary',
	Color = 'Color',
	Date = 'Date',
	Time = 'Time',
	DateTime = 'DateTime'
}

export enum TemplateDifficultyLevel {
	Beginner = 'Beginner',
	Intermediate = 'Intermediate',
	Advanced = 'Advanced',
	Expert = 'Expert'
}

class ScraperTemplateStore {
	private _templates = $state<ScraperTemplate[]>([]);
	private _searchResult = $state<TemplateSearchResult | null>(null);
	private _selectedTemplate = $state<ScraperTemplate | null>(null);
	private _isLoading = $state(false);
	private _isValidating = $state(false);
	private _validationResult = $state<TemplateValidationResult | null>(null);
	private _parameterValues = $state<Record<string, unknown>>({});
	private _searchFilters = $state<TemplateSearchRequest>({
		page: 1,
		pageSize: 20,
		sortBy: 'name',
		sortOrder: 'asc',
		tags: []
	});
	private _builtInTemplates = $state<ScraperTemplate[]>([]);
	private _comparison = $state<TemplateComparison | null>(null);

	constructor() {
		// T-0412: Do NOT eagerly call loadBuiltInTemplates() here. This module is
		// imported by authStore (via the global store registry), so reading
		// `authStore` during construction triggers a TDZ ReferenceError on first
		// page load. Consumers (TemplateSelectionModal, LoadFromTemplateDropdown)
		// invoke loadBuiltInTemplates() themselves on mount, which is the correct
		// time — the user is authenticated and both store modules are fully
		// initialized.
	}

	get templates() {
		return this._templates;
	}

	get searchResult() {
		return this._searchResult;
	}

	get selectedTemplate() {
		return this._selectedTemplate;
	}

	get isLoading() {
		return this._isLoading;
	}

	get isValidating() {
		return this._isValidating;
	}

	get validationResult() {
		return this._validationResult;
	}

	get parameterValues() {
		return this._parameterValues;
	}

	get searchFilters() {
		return this._searchFilters;
	}

	get builtInTemplates() {
		return this._builtInTemplates;
	}

	get comparison() {
		return this._comparison;
	}

	get availableScraperTypes() {
		return [...new Set(this._templates.map(t => t.scraperType))];
	}

	get availableTags() {
		const allTags = this._templates
			.filter(t => t.tags)
			.flatMap(t => t.tags!.split(',').map(tag => tag.trim()));
		return [...new Set(allTags)];
	}

	async searchTemplates(filters?: Partial<TemplateSearchRequest>) {
		this._isLoading = true;
		try {
			if (filters) {
				this._searchFilters = { ...this._searchFilters, ...filters };
			}

			const response = await apiService.post('/api/scrapers/templates/search', this._searchFilters, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._searchResult = response.data as TemplateSearchResult;
				this._templates = (response.data as TemplateSearchResult).templates;
			}
		} catch (error) {
			log.error('Failed to search templates', error);
		} finally {
			this._isLoading = false;
		}
	}

	async loadBuiltInTemplates() {
		// T-0393: This endpoint is admin-only. Short-circuit when the user is
		// not authenticated or lacks the Admin/SuperAdmin role so public and
		// non-admin pages do not fire a request that returns 403 (and toasts
		// "Permission Denied" to the user on every navigation).
		if (!authStore.isAuthenticated || !authStore.isAdmin()) {
			return;
		}
		try {
			const response = await apiService.get('/api/scrapers/templates?isBuiltIn=true', {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._builtInTemplates = response.data as ScraperTemplate[];
			}
		} catch (error) {
			log.error('Failed to load built-in templates', error);
		}
	}

	async getTemplate(id: number) {
		this._isLoading = true;
		try {
			const response = await apiService.get(`/api/scrapers/templates/${id}`, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._selectedTemplate = response.data as ScraperTemplate;
				this.initializeParameterValues();
				return response.data as ScraperTemplate;
			}
		} catch (error) {
			log.error('Failed to get template', error, { id });
		} finally {
			this._isLoading = false;
		}
	}

	selectTemplate(template: ScraperTemplate) {
		this._selectedTemplate = template;
		this.initializeParameterValues();
		this._validationResult = null;
	}

	private initializeParameterValues() {
		if (!this._selectedTemplate) return;
		
		const values: Record<string, unknown> = {};
		this._selectedTemplate.parameters.forEach(param => {
			if (param.defaultValue !== undefined) {
				values[param.name] = param.defaultValue;
			}
		});
		this._parameterValues = values;
	}

	updateParameterValue(parameterName: string, value: unknown) {
		this._parameterValues[parameterName] = value;
		this._validationResult = null;
	}

	async validateTemplate(templateId?: number, parameterValues?: Record<string, unknown>) {
		const id = templateId || this._selectedTemplate?.id;
		const values = parameterValues || this._parameterValues;
		
		if (!id) return;

		this._isValidating = true;
		try {
			const response = await apiService.post(`/api/scrapers/templates/${id}/validate`, values, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._validationResult = response.data as TemplateValidationResult;
				return response.data as TemplateValidationResult;
			}
		} catch (error) {
			log.error('Failed to validate template', error);
		} finally {
			this._isValidating = false;
		}
	}

	async createScraperFromTemplate(request: CreateScraperFromTemplateRequest) {
		this._isLoading = true;
		try {
			const response = await apiService.post(`/api/scrapers/templates/${request.templateId}/create-scraper`, request, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return response.data;
			}
		} catch (error) {
			log.error('Failed to create scraper from template', error);
			throw error;
		} finally {
			this._isLoading = false;
		}
	}

	async createTemplate(template: {
		name: string;
		description: string;
		scraperType: string;
		configurationJson: string;
		iconUrl?: string;
		tags?: string;
		difficultyLevel: TemplateDifficultyLevel;
		isActive: boolean;
		parameters: TemplateParameter[];
		previewUrl?: string;
		documentationUrl?: string;
		version?: string;
		supportedFeatures: string[];
	}) {
		this._isLoading = true;
		try {
			const response = await apiService.post('/api/scrapers/templates', template, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				await this.searchTemplates();
				return response.data;
			}
		} catch (error) {
			log.error('Failed to create template', error);
			throw error;
		} finally {
			this._isLoading = false;
		}
	}

	async updateTemplate(id: number, updates: Partial<ScraperTemplate>) {
		this._isLoading = true;
		try {
			const response = await apiService.put(`/api/scrapers/templates/${id}`, updates, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				if (this._selectedTemplate?.id === id) {
					this._selectedTemplate = { ...this._selectedTemplate, ...(response.data as ScraperTemplate) };
				}
				await this.searchTemplates();
				return response.data;
			}
		} catch (error) {
			log.error('Failed to update template', error, { id });
			throw error;
		} finally {
			this._isLoading = false;
		}
	}

	async deleteTemplate(id: number) {
		this._isLoading = true;
		try {
			const response = await apiService.delete(`/api/scrapers/templates/${id}`, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._templates = this._templates.filter(t => t.id !== id);
				if (this._selectedTemplate?.id === id) {
					this._selectedTemplate = null;
				}
				return true;
			}
		} catch (error) {
			log.error('Failed to delete template', error, { id });
			throw error;
		} finally {
			this._isLoading = false;
		}
	}

	async getTemplateStats(templateId: number) {
		try {
			const response = await apiService.get(`/api/scrapers/templates/${templateId}/stats`, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return response.data;
			}
		} catch (error) {
			log.error('Failed to get template stats', error, { templateId });
		}
	}

	async compareTemplates(templateIds: number[]) {
		if (templateIds.length < 2 || templateIds.length > 5) {
			throw new Error('Can only compare 2-5 templates at once');
		}

		this._isLoading = true;
		try {
			const response = await apiService.post('/api/scrapers/templates/compare', templateIds, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				this._comparison = response.data as TemplateComparison;
				return response.data as TemplateComparison;
			}
		} catch (error) {
			log.error('Failed to compare templates', error);
			throw error;
		} finally {
			this._isLoading = false;
		}
	}

	async getTemplatePreview(templateId: number) {
		try {
			const response = await apiService.get(`/admin/scraper-templates/${templateId}/preview`, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return response.data;
			}
		} catch (error) {
			log.error('Failed to get template preview', error, { templateId });
			throw error;
		}
	}

	async generateConfiguration(templateId: number, parameterValues: Record<string, unknown>) {
		try {
			const response = await apiService.post(`/admin/scraper-templates/${templateId}/generate-config`, parameterValues, {
				headers: apiService.getAuthHeaders()
			});

			if (response.success) {
				return response.data;
			}
		} catch (error) {
			log.error('Failed to generate configuration', error, { templateId });
			throw error;
		}
	}

	// Utility methods
	getParametersByGroup(template: ScraperTemplate) {
		const grouped: Record<string, TemplateParameter[]> = {};
		
		template.parameters
			.sort((a, b) => a.displayOrder - b.displayOrder)
			.forEach(param => {
				const group = param.group || 'General';
				if (!grouped[group]) {
					grouped[group] = [];
				}
				grouped[group].push(param);
			});
		
		return grouped;
	}

	getRequiredParameters(template: ScraperTemplate) {
		return template.parameters.filter(p => p.isRequired);
	}

	getOptionalParameters(template: ScraperTemplate) {
		return template.parameters.filter(p => !p.isRequired);
	}

	getDifficultyColor(level: TemplateDifficultyLevel) {
		switch (level) {
			case TemplateDifficultyLevel.Beginner:
				return 'text-green-600 bg-green-50';
			case TemplateDifficultyLevel.Intermediate:
				return 'text-yellow-600 bg-yellow-50';
			case TemplateDifficultyLevel.Advanced:
				return 'text-orange-600 bg-orange-50';
			case TemplateDifficultyLevel.Expert:
				return 'text-red-600 bg-red-50';
			default:
				return 'text-gray-600 bg-gray-50';
		}
	}

	clearSelection() {
		this._selectedTemplate = null;
		this._parameterValues = {};
		this._validationResult = null;
	}

	clearComparison() {
		this._comparison = null;
	}

	resetFilters() {
		this._searchFilters = {
			page: 1,
			pageSize: 20,
			sortBy: 'name',
			sortOrder: 'asc',
			tags: []
		};
	}

	/**
	 * Reset all cached scraper-template state. Idempotent — safe to call
	 * when state is already empty. Used on logout to prevent the previous
	 * admin's selections / parameter values from leaking into the next
	 * session.
	 */
	reset() {
		this._templates = [];
		this._searchResult = null;
		this._selectedTemplate = null;
		this._isLoading = false;
		this._isValidating = false;
		this._validationResult = null;
		this._parameterValues = {};
		this._searchFilters = {
			page: 1,
			pageSize: 20,
			sortBy: 'name',
			sortOrder: 'asc',
			tags: []
		};
		this._builtInTemplates = [];
		this._comparison = null;
	}
}

export const scraperTemplateStore = new ScraperTemplateStore();