import type {
  ScraperTemplate,
  TemplateParameter,
  TemplateSearchResult,
  TemplateValidationResult,
  TemplateComparison,
  CreateScraperFromTemplateRequest
} from '../scraperTemplateStore.svelte';
import { ParameterType, TemplateDifficultyLevel } from '../scraperTemplateStore.svelte';

// Mock apiService before importing the store
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockResolvedValue({ success: true, data: [] }),
    post: vi.fn().mockResolvedValue({ success: true, data: {} }),
    put: vi.fn().mockResolvedValue({ success: true, data: {} }),
    delete: vi.fn().mockResolvedValue({ success: true, data: {} }),
    getAuthHeaders: vi.fn().mockReturnValue({ Authorization: 'Bearer test-token' }),
    registerTokenRefreshHandler: vi.fn()
  }
}));

// Mock authStore so admin-gated calls (loadBuiltInTemplates) are not short-circuited.
vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get isAuthenticated() { return true; },
    isAdmin: () => true
  }
}));

import { scraperTemplateStore } from '../scraperTemplateStore.svelte';
import { apiService } from '$lib/services/apiService';

// Test helpers

function makeParam(overrides: Partial<TemplateParameter> = {}): TemplateParameter {
  return {
    id: 1,
    name: 'param1',
    displayName: 'Parameter 1',
    description: 'A test parameter',
    type: ParameterType.String,
    isRequired: true,
    allowedValues: [],
    helpText: 'Help text',
    displayOrder: 0,
    isAdvanced: false,
    ...overrides
  };
}

function makeTemplate(overrides: Partial<ScraperTemplate> = {}): ScraperTemplate {
  return {
    id: 1,
    name: 'Test Template',
    description: 'A test template',
    scraperType: 'web',
    configurationJson: '{}',
    difficultyLevel: TemplateDifficultyLevel.Beginner,
    isBuiltIn: false,
    isActive: true,
    createdAt: '2025-01-01T00:00:00Z',
    updatedAt: '2025-01-01T00:00:00Z',
    parameters: [],
    supportedFeatures: ['pagination'],
    ...overrides
  };
}

function makeSearchResult(overrides: Partial<TemplateSearchResult> = {}): TemplateSearchResult {
  return {
    templates: [makeTemplate()],
    totalCount: 1,
    page: 1,
    pageSize: 20,
    totalPages: 1,
    scraperTypeCounts: { web: 1 },
    difficultyLevelCounts: { Beginner: 1 },
    availableTags: ['test'],
    ...overrides
  };
}

// Tests

describe('scraperTemplateStore', () => {
  beforeEach(() => {
    scraperTemplateStore.clearSelection();
    scraperTemplateStore.clearComparison();
    scraperTemplateStore.resetFilters();

    // Re-setup mocks since mockReset clears them
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: [] });
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: {} });
    vi.mocked(apiService.put).mockResolvedValue({ success: true, data: {} });
    vi.mocked(apiService.delete).mockResolvedValue({ success: true, data: {} });
    vi.mocked(apiService.getAuthHeaders).mockReturnValue({ Authorization: 'Bearer test-token' });
  });

  // INITIAL STATE
  describe('initial state', () => {
    it('has empty templates array', () => {
      expect(scraperTemplateStore.templates).toEqual([]);
    });

    it('has null selectedTemplate', () => {
      expect(scraperTemplateStore.selectedTemplate).toBeNull();
    });

    it('has isLoading set to false', () => {
      expect(scraperTemplateStore.isLoading).toBe(false);
    });

    it('has isValidating set to false', () => {
      expect(scraperTemplateStore.isValidating).toBe(false);
    });

    it('has null validationResult', () => {
      expect(scraperTemplateStore.validationResult).toBeNull();
    });

    it('has empty parameterValues', () => {
      expect(scraperTemplateStore.parameterValues).toEqual({});
    });

    it('has default search filters', () => {
      expect(scraperTemplateStore.searchFilters).toEqual({
        page: 1,
        pageSize: 20,
        sortBy: 'name',
        sortOrder: 'asc',
        tags: []
      });
    });

    it('has null comparison', () => {
      expect(scraperTemplateStore.comparison).toBeNull();
    });
  });

  // searchTemplates (loadTemplates equivalent)
  describe('searchTemplates', () => {
    it('sets templates from search result', async () => {
      const searchResult = makeSearchResult({ templates: [makeTemplate({ id: 1 }), makeTemplate({ id: 2, name: 'T2' })] });
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: searchResult });

      await scraperTemplateStore.searchTemplates();

      expect(scraperTemplateStore.templates).toHaveLength(2);
      expect(scraperTemplateStore.searchResult).toEqual(searchResult);
    });

    it('sets isLoading to true during search and false after', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.post).mockReturnValue(promise as never);

      const searchPromise = scraperTemplateStore.searchTemplates();
      expect(scraperTemplateStore.isLoading).toBe(true);

      resolvePromise!({ success: true, data: makeSearchResult() });
      await searchPromise;
      expect(scraperTemplateStore.isLoading).toBe(false);
    });

    it('merges provided filters with existing filters', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: makeSearchResult() });

      await scraperTemplateStore.searchTemplates({ query: 'boat', page: 2 });

      expect(apiService.post).toHaveBeenCalledWith(
        '/api/scrapers/templates/search',
        expect.objectContaining({ query: 'boat', page: 2, pageSize: 20 }),
        expect.any(Object)
      );
    });

    it('handles API failure gracefully', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'Search failed' });

      await scraperTemplateStore.searchTemplates();

      // Should not throw, isLoading should be false
      expect(scraperTemplateStore.isLoading).toBe(false);
    });

    it('handles thrown exceptions gracefully', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Network error'));

      await scraperTemplateStore.searchTemplates();

      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // loadBuiltInTemplates
  describe('loadBuiltInTemplates', () => {
    it('sets builtInTemplates from API response', async () => {
      const builtIn = [makeTemplate({ id: 100, isBuiltIn: true })];
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: builtIn });

      await scraperTemplateStore.loadBuiltInTemplates();

      expect(scraperTemplateStore.builtInTemplates).toEqual(builtIn);
    });

    it('handles API failure gracefully', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Fail' });

      await scraperTemplateStore.loadBuiltInTemplates();

      // Should not throw
      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // createTemplate
  describe('createTemplate', () => {
    it('posts template data and refreshes search', async () => {
      const templateData = {
        name: 'New Template',
        description: 'Desc',
        scraperType: 'web',
        configurationJson: '{}',
        difficultyLevel: TemplateDifficultyLevel.Intermediate,
        isActive: true,
        parameters: [],
        supportedFeatures: ['pagination']
      };
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: makeTemplate({ id: 5 }) });

      const result = await scraperTemplateStore.createTemplate(templateData);

      expect(apiService.post).toHaveBeenCalledWith(
        '/api/scrapers/templates',
        templateData,
        expect.any(Object)
      );
      expect(result).toBeTruthy();
    });

    it('sets isLoading during creation', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.post).mockReturnValue(promise as never);

      const createPromise = scraperTemplateStore.createTemplate({
        name: 'T', description: '', scraperType: 'web', configurationJson: '{}',
        difficultyLevel: TemplateDifficultyLevel.Beginner, isActive: true,
        parameters: [], supportedFeatures: []
      });
      expect(scraperTemplateStore.isLoading).toBe(true);

      resolvePromise!({ success: true, data: makeTemplate() });
      await createPromise;
      expect(scraperTemplateStore.isLoading).toBe(false);
    });

    it('throws on API exception', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Create failed'));

      await expect(scraperTemplateStore.createTemplate({
        name: 'T', description: '', scraperType: 'web', configurationJson: '{}',
        difficultyLevel: TemplateDifficultyLevel.Beginner, isActive: true,
        parameters: [], supportedFeatures: []
      })).rejects.toThrow('Create failed');

      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // updateTemplate
  describe('updateTemplate', () => {
    it('sends PUT request with updates', async () => {
      const updatedTemplate = makeTemplate({ id: 1, name: 'Updated' });
      vi.mocked(apiService.put).mockResolvedValue({ success: true, data: updatedTemplate });
      // mock for the subsequent searchTemplates call
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: makeSearchResult() });

      const result = await scraperTemplateStore.updateTemplate(1, { name: 'Updated' });

      expect(apiService.put).toHaveBeenCalledWith(
        '/api/scrapers/templates/1',
        { name: 'Updated' },
        expect.any(Object)
      );
      expect(result).toBeTruthy();
    });

    it('updates selectedTemplate when it matches', async () => {
      const original = makeTemplate({ id: 3, name: 'Original' });
      scraperTemplateStore.selectTemplate(original);

      const updated = makeTemplate({ id: 3, name: 'New Name' });
      vi.mocked(apiService.put).mockResolvedValue({ success: true, data: updated });
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: makeSearchResult() });

      await scraperTemplateStore.updateTemplate(3, { name: 'New Name' });

      expect(scraperTemplateStore.selectedTemplate!.name).toBe('New Name');
    });

    it('throws on API exception', async () => {
      vi.mocked(apiService.put).mockRejectedValue(new Error('Update failed'));

      await expect(scraperTemplateStore.updateTemplate(1, { name: 'X' })).rejects.toThrow('Update failed');

      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // deleteTemplate
  describe('deleteTemplate', () => {
    it('removes template from local state', async () => {
      // Set up initial templates through a search result
      const searchResult = makeSearchResult({
        templates: [makeTemplate({ id: 1 }), makeTemplate({ id: 2 })]
      });
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: searchResult });
      await scraperTemplateStore.searchTemplates();

      vi.mocked(apiService.delete).mockResolvedValue({ success: true, data: {} });

      const result = await scraperTemplateStore.deleteTemplate(1);

      expect(result).toBe(true);
      expect(scraperTemplateStore.templates.find(t => t.id === 1)).toBeUndefined();
    });

    it('clears selectedTemplate when deleting selected', async () => {
      scraperTemplateStore.selectTemplate(makeTemplate({ id: 5 }));

      vi.mocked(apiService.delete).mockResolvedValue({ success: true, data: {} });

      await scraperTemplateStore.deleteTemplate(5);

      expect(scraperTemplateStore.selectedTemplate).toBeNull();
    });

    it('sets isLoading during deletion', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.delete).mockReturnValue(promise as never);

      const deletePromise = scraperTemplateStore.deleteTemplate(1);
      expect(scraperTemplateStore.isLoading).toBe(true);

      resolvePromise!({ success: true, data: {} });
      await deletePromise;
      expect(scraperTemplateStore.isLoading).toBe(false);
    });

    it('throws on API exception', async () => {
      vi.mocked(apiService.delete).mockRejectedValue(new Error('Delete failed'));

      await expect(scraperTemplateStore.deleteTemplate(1)).rejects.toThrow('Delete failed');

      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // selectTemplate / clearSelection
  describe('selectTemplate', () => {
    it('sets selectedTemplate', () => {
      const template = makeTemplate({ id: 10 });

      scraperTemplateStore.selectTemplate(template);

      expect(scraperTemplateStore.selectedTemplate).toEqual(template);
    });

    it('initializes parameter values from defaults', () => {
      const template = makeTemplate({
        parameters: [
          makeParam({ name: 'url', defaultValue: 'https://example.com' }),
          makeParam({ name: 'timeout', defaultValue: '30' })
        ]
      });

      scraperTemplateStore.selectTemplate(template);

      expect(scraperTemplateStore.parameterValues).toEqual({
        url: 'https://example.com',
        timeout: '30'
      });
    });

    it('clears validationResult', () => {
      scraperTemplateStore.selectTemplate(makeTemplate());
      expect(scraperTemplateStore.validationResult).toBeNull();
    });
  });

  describe('clearSelection', () => {
    it('resets selectedTemplate, parameterValues, and validationResult', () => {
      scraperTemplateStore.selectTemplate(makeTemplate({
        parameters: [makeParam({ name: 'p', defaultValue: 'v' })]
      }));

      scraperTemplateStore.clearSelection();

      expect(scraperTemplateStore.selectedTemplate).toBeNull();
      expect(scraperTemplateStore.parameterValues).toEqual({});
      expect(scraperTemplateStore.validationResult).toBeNull();
    });
  });

  // updateParameterValue
  describe('updateParameterValue', () => {
    it('sets the parameter value', () => {
      scraperTemplateStore.selectTemplate(makeTemplate({
        parameters: [makeParam({ name: 'url', defaultValue: 'old' })]
      }));

      scraperTemplateStore.updateParameterValue('url', 'https://new.com');

      expect(scraperTemplateStore.parameterValues['url']).toBe('https://new.com');
    });

    it('clears validationResult when parameter changes', () => {
      scraperTemplateStore.selectTemplate(makeTemplate({
        parameters: [makeParam({ name: 'x', defaultValue: '1' })]
      }));

      // Simulate having a validation result
      scraperTemplateStore.updateParameterValue('x', '2');

      expect(scraperTemplateStore.validationResult).toBeNull();
    });
  });

  // validateTemplate
  describe('validateTemplate', () => {
    it('posts validation request and sets result', async () => {
      scraperTemplateStore.selectTemplate(makeTemplate({ id: 7 }));

      const validationResult: TemplateValidationResult = {
        isValid: true,
        errors: [],
        warnings: [],
        parameterValidations: [],
        resolvedParameters: {}
      };
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: validationResult });

      const result = await scraperTemplateStore.validateTemplate();

      expect(result).toEqual(validationResult);
      expect(scraperTemplateStore.validationResult).toEqual(validationResult);
    });

    it('sets isValidating during validation', async () => {
      scraperTemplateStore.selectTemplate(makeTemplate({ id: 1 }));

      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.post).mockReturnValue(promise as never);

      const validatePromise = scraperTemplateStore.validateTemplate();
      expect(scraperTemplateStore.isValidating).toBe(true);

      resolvePromise!({ success: true, data: { isValid: true, errors: [], warnings: [], parameterValidations: [], resolvedParameters: {} } });
      await validatePromise;
      expect(scraperTemplateStore.isValidating).toBe(false);
    });

    it('does nothing when no template is selected and no id is provided', async () => {
      scraperTemplateStore.clearSelection();

      const result = await scraperTemplateStore.validateTemplate();

      expect(result).toBeUndefined();
      expect(apiService.post).not.toHaveBeenCalled();
    });

    it('uses explicit templateId and parameterValues when provided', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { isValid: true, errors: [], warnings: [], parameterValidations: [], resolvedParameters: {} }
      });

      await scraperTemplateStore.validateTemplate(42, { key: 'value' });

      expect(apiService.post).toHaveBeenCalledWith(
        '/api/scrapers/templates/42/validate',
        { key: 'value' },
        expect.any(Object)
      );
    });
  });

  // compareTemplates
  describe('compareTemplates', () => {
    it('throws when fewer than 2 templates', async () => {
      await expect(scraperTemplateStore.compareTemplates([1])).rejects.toThrow('Can only compare 2-5 templates at once');
    });

    it('throws when more than 5 templates', async () => {
      await expect(scraperTemplateStore.compareTemplates([1, 2, 3, 4, 5, 6])).rejects.toThrow('Can only compare 2-5 templates at once');
    });

    it('sets comparison result on success', async () => {
      const comparisonData: TemplateComparison = {
        templates: [makeTemplate({ id: 1 }), makeTemplate({ id: 2 })],
        commonFeatures: ['pagination'],
        uniqueFeatures: ['auth'],
        featureComparison: {},
        parameterComparison: {}
      };
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: comparisonData });

      const result = await scraperTemplateStore.compareTemplates([1, 2]);

      expect(result).toEqual(comparisonData);
      expect(scraperTemplateStore.comparison).toEqual(comparisonData);
    });
  });

  // Utility methods
  describe('getParametersByGroup', () => {
    it('groups parameters by group name', () => {
      const template = makeTemplate({
        parameters: [
          makeParam({ name: 'p1', group: 'Auth', displayOrder: 1 }),
          makeParam({ name: 'p2', group: 'Auth', displayOrder: 2 }),
          makeParam({ name: 'p3', group: 'Network', displayOrder: 0 })
        ]
      });

      const grouped = scraperTemplateStore.getParametersByGroup(template);

      expect(Object.keys(grouped)).toContain('Auth');
      expect(Object.keys(grouped)).toContain('Network');
      expect(grouped['Auth']).toHaveLength(2);
      expect(grouped['Network']).toHaveLength(1);
    });

    it('uses "General" for ungrouped parameters', () => {
      const template = makeTemplate({
        parameters: [makeParam({ name: 'p1', group: undefined, displayOrder: 0 })]
      });

      const grouped = scraperTemplateStore.getParametersByGroup(template);

      expect(Object.keys(grouped)).toContain('General');
    });

    it('sorts by displayOrder within groups', () => {
      const template = makeTemplate({
        parameters: [
          makeParam({ name: 'second', displayOrder: 2 }),
          makeParam({ name: 'first', displayOrder: 1 })
        ]
      });

      const grouped = scraperTemplateStore.getParametersByGroup(template);
      const generalGroup = grouped['General'];

      expect(generalGroup[0].name).toBe('first');
      expect(generalGroup[1].name).toBe('second');
    });
  });

  describe('getRequiredParameters', () => {
    it('returns only required parameters', () => {
      const template = makeTemplate({
        parameters: [
          makeParam({ name: 'req', isRequired: true }),
          makeParam({ name: 'opt', isRequired: false })
        ]
      });

      const required = scraperTemplateStore.getRequiredParameters(template);

      expect(required).toHaveLength(1);
      expect(required[0].name).toBe('req');
    });
  });

  describe('getOptionalParameters', () => {
    it('returns only optional parameters', () => {
      const template = makeTemplate({
        parameters: [
          makeParam({ name: 'req', isRequired: true }),
          makeParam({ name: 'opt', isRequired: false })
        ]
      });

      const optional = scraperTemplateStore.getOptionalParameters(template);

      expect(optional).toHaveLength(1);
      expect(optional[0].name).toBe('opt');
    });
  });

  describe('getDifficultyColor', () => {
    it('returns green for Beginner', () => {
      expect(scraperTemplateStore.getDifficultyColor(TemplateDifficultyLevel.Beginner)).toContain('green');
    });

    it('returns yellow for Intermediate', () => {
      expect(scraperTemplateStore.getDifficultyColor(TemplateDifficultyLevel.Intermediate)).toContain('yellow');
    });

    it('returns orange for Advanced', () => {
      expect(scraperTemplateStore.getDifficultyColor(TemplateDifficultyLevel.Advanced)).toContain('orange');
    });

    it('returns red for Expert', () => {
      expect(scraperTemplateStore.getDifficultyColor(TemplateDifficultyLevel.Expert)).toContain('red');
    });

    it('returns gray for unknown level', () => {
      expect(scraperTemplateStore.getDifficultyColor('Unknown' as TemplateDifficultyLevel)).toContain('gray');
    });
  });

  // Computed: availableScraperTypes
  describe('availableScraperTypes', () => {
    it('returns unique scraper types from templates', async () => {
      const searchResult = makeSearchResult({
        templates: [
          makeTemplate({ id: 1, scraperType: 'web' }),
          makeTemplate({ id: 2, scraperType: 'api' }),
          makeTemplate({ id: 3, scraperType: 'web' })
        ]
      });
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: searchResult });
      await scraperTemplateStore.searchTemplates();

      const types = scraperTemplateStore.availableScraperTypes;

      expect(types).toContain('web');
      expect(types).toContain('api');
      expect(types).toHaveLength(2);
    });
  });

  // Computed: availableTags
  describe('availableTags', () => {
    it('returns unique tags from all templates', async () => {
      const searchResult = makeSearchResult({
        templates: [
          makeTemplate({ id: 1, tags: 'boat,marine' }),
          makeTemplate({ id: 2, tags: 'boat,yacht' })
        ]
      });
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: searchResult });
      await scraperTemplateStore.searchTemplates();

      const tags = scraperTemplateStore.availableTags;

      expect(tags).toContain('boat');
      expect(tags).toContain('marine');
      expect(tags).toContain('yacht');
      expect(tags).toHaveLength(3);
    });
  });

  // resetFilters
  describe('resetFilters', () => {
    it('resets search filters to defaults', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: makeSearchResult() });
      await scraperTemplateStore.searchTemplates({ query: 'test', page: 3 });

      scraperTemplateStore.resetFilters();

      expect(scraperTemplateStore.searchFilters).toEqual({
        page: 1,
        pageSize: 20,
        sortBy: 'name',
        sortOrder: 'asc',
        tags: []
      });
    });
  });

  // clearComparison
  describe('clearComparison', () => {
    it('sets comparison to null', async () => {
      const comparisonData: TemplateComparison = {
        templates: [makeTemplate({ id: 1 }), makeTemplate({ id: 2 })],
        commonFeatures: [],
        uniqueFeatures: [],
        featureComparison: {},
        parameterComparison: {}
      };
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: comparisonData });
      await scraperTemplateStore.compareTemplates([1, 2]);

      scraperTemplateStore.clearComparison();

      expect(scraperTemplateStore.comparison).toBeNull();
    });
  });

  // getTemplate
  describe('getTemplate', () => {
    it('fetches a template by id and sets selectedTemplate', async () => {
      const template = makeTemplate({ id: 42, name: 'Fetched' });
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: template });

      const result = await scraperTemplateStore.getTemplate(42);

      expect(result).toEqual(template);
      expect(scraperTemplateStore.selectedTemplate).toEqual(template);
    });

    it('sets isLoading during fetch', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.get).mockReturnValue(promise as never);

      const getPromise = scraperTemplateStore.getTemplate(1);
      expect(scraperTemplateStore.isLoading).toBe(true);

      resolvePromise!({ success: true, data: makeTemplate() });
      await getPromise;
      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });

  // createScraperFromTemplate
  describe('createScraperFromTemplate', () => {
    it('posts the request and returns data', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: { scraperId: 99 } });

      const request: CreateScraperFromTemplateRequest = {
        templateId: 1,
        name: 'My Scraper',
        description: 'Desc',
        targetUrl: 'https://example.com',
        parameterValues: { key: 'val' },
        isActive: true
      };

      const result = await scraperTemplateStore.createScraperFromTemplate(request);

      expect(result).toEqual({ scraperId: 99 });
      expect(apiService.post).toHaveBeenCalledWith(
        '/api/scrapers/templates/1/create-scraper',
        request,
        expect.any(Object)
      );
    });

    it('throws on failure', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Create scraper failed'));

      await expect(scraperTemplateStore.createScraperFromTemplate({
        templateId: 1, name: 'S', description: '', targetUrl: '',
        parameterValues: {}, isActive: true
      })).rejects.toThrow('Create scraper failed');

      expect(scraperTemplateStore.isLoading).toBe(false);
    });
  });
});
