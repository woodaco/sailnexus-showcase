/**
 * Types for configuration import/export functionality
 */

/**
 * Complete system configuration export
 */
export interface ConfigurationExportDto {
    version: string;
    exportedAt: string;
    sourceApplication: string;
    sourceEnvironment?: string;
    systemSettings?: SystemSettingsExportDto;
    llmConfiguration?: LlmConfigurationExportDto;
    serviceUrlConfiguration?: ServiceUrlConfigurationExportDto;
    scraperServiceConfiguration?: ScraperServiceConfigurationExportDto;
    imageProcessingConfiguration?: ImageProcessingConfigurationExportDto;
    qualityThresholdsConfiguration?: QualityThresholdsConfigurationExportDto;
    resilienceConfiguration?: ResilienceConfigurationExportDto;
}

/**
 * Exportable system settings
 */
export interface SystemSettingsExportDto {
    applicationName: string;
    environment: string;
    timezone: string;
    maxConcurrentScrapers: number;
    defaultTimeout: number;
    retryAttempts: number;
    enableLogging: boolean;
    logLevel: string;
    loadBalancingStrategy: string;
    minDelayBetweenScrapersSeconds: number;
}

/**
 * Exportable LLM configuration
 */
export interface LlmConfigurationExportDto {
    modelName: string;
    visionModelName: string;
    visionEnabled: boolean;
    embeddingModelName: string;
    embeddingEnabled: boolean;
    embeddingDimension: number;
    embeddingTimeoutSeconds: number;
    maxTokens: number;
    temperature: number;
    contextWindowSize: number;
    numPredict: number;
    maxContentTokens: number;
    timeoutSeconds: number;
    conditionAnalysisTimeoutSeconds: number;
    marketPredictionTimeoutSeconds: number;
    negotiationStrategyTimeoutSeconds: number;
    authenticityCheckTimeoutSeconds: number;
    naturalLanguageSearchTimeoutSeconds: number;
    dataExtractionTimeoutSeconds: number;
    sailboatDataExtractionTimeoutSeconds: number;
    enrichmentTotalTimeoutSeconds: number;
    boatResearchTimeoutSeconds: number;
    textGenerationTimeoutSeconds: number;
    semanticRecommendationsTimeoutSeconds: number;
    semanticSearchTimeoutSeconds: number;
    semanticInvestmentAnalysisTimeoutSeconds: number;
    semanticTrackingTimeoutSeconds: number;
    topK: number;
    topP: number;
    isEnabled: boolean;
    autoDownloadModels: boolean;
    enableCloudFallback: boolean;
    enableCostTracking: boolean;
    enableLlmUrlRanking: boolean;
    maxLlmUrlRankingCallsPerRun: number;
    maxLlmUrlRankingCallsPerDomain: number;
    llmUrlRankingBatchSize: number;
    urlPatternCacheMinConfidence: number;
    urlPatternCacheMinSupport: number;
    urlPatternStalenessDays: number;
    enableUrlEmbeddingFastPath: boolean;
}

/**
 * Exportable service URL configuration
 */
export interface ServiceUrlConfigurationExportDto {
    qdrantUrl: string;
    flareSolverrUrl: string;
    backendUrl: string;
    redisUrl: string;
    qdrantUrlExternal: string;
    flareSolverrUrlExternal: string;
    redisUrlExternal: string;
    qdrantEnabled: boolean;
    redisEnabled: boolean;
    flareSolverrEnabled: boolean;
    connectionTimeoutSeconds: number;
    readTimeoutSeconds: number;
}

/**
 * Exportable scraper service configuration
 */
export interface ScraperServiceConfigurationExportDto {
    pythonServiceUrl: string;
    pythonServicePort: number;
    delayBetweenRequests: number;
    requestTimeout: number;
    retryAttempts: number;
    maxPagesPerScraper: number;
    maxDepth: number;
    maxListingsToProcess: number;
    scoreThreshold: number;
    relevanceThreshold: number;
    simulateUser: boolean;
    headless: boolean;
    respectRobotsTxt: boolean;
    enableSessionPersistence: boolean;
    userAgent: string;
    enableProxies: boolean;
    proxyProvider: string;
    proxyEndpoint: string;
}

/**
 * Exportable image processing configuration
 */
export interface ImageProcessingConfigurationExportDto {
    storageType: string;
    localImagePath: string;
    localImageUrl: string;
    processedImagePath: string;
    processedImageUrl: string;
    cdnBaseUrl: string;
    azureContainerName?: string;
    awsRegion: string;
    awsBucketName?: string;
    gcsProjectId?: string;
    gcsBucketName?: string;
    maxConcurrentUploads: number;
    maxImageSizeBytes: number;
    maxConcurrentProcessing: number;
    imageQuality: number;
    outputFormat: string;
    watermarkText: string;
    enableAutoProcessing: boolean;
    backgroundProcessingInterval: number;
    backgroundBatchSize: number;
    maxConcurrentDownloads: number;
    imageDownloadTimeout: number;
    imageDownloadRetryAttempts: number;
    enableUrlValidation: boolean;
    urlValidationTimeout: number;
    maxConcurrentValidation: number;
    allowDownloadOnValidationTimeout: boolean;
    visionAnalysisModel: string;
    maxConcurrentVisionAnalysis: number;
    visionAnalysisTimeout: number;
    autoSetPrimaryImage: boolean;
    autoReorderImages: boolean;
    minQualityScore: number;
}

/**
 * Exportable quality thresholds configuration
 */
export interface QualityThresholdsConfigurationExportDto {
    sailboatQualityThreshold: number;
    generalQualityThreshold: number;
    boatListingThreshold: number;
    yachtListingThreshold: number;
    minConfidenceScore: number;
    confidenceValidityThreshold: number;
    successRateThreshold: number;
    fieldSuccessRateThreshold: number;
    minimumYear: number;
    maximumYear: number;
    extractionAutoApprovalThreshold: number;
    extractionReviewThreshold: number;
    extractionRejectionThreshold: number;
    minPrice: number;
    maxPrice: number;
    minLength: number;
    maxLength: number;
    requiredFields: string;
}

/**
 * Exportable resilience configuration
 */
export interface ResilienceConfigurationExportDto {
    maxRetries: number;
    baseDelaySeconds: number;
    maxDelaySeconds: number;
    timeoutSeconds: number;
    circuitBreakerFailureThreshold: number;
    circuitBreakerDurationSeconds: number;
    enableCircuitBreaker: boolean;
    bulkheadMaxParallelization: number;
    bulkheadMaxQueuingActions: number;
    pythonScraperMaxRetries: number;
    pythonScraperBaseDelay: number;
    pythonScraperMaxDelay: number;
    pythonScraperTimeout: number;
    pythonScraperCBDuration: number;
}

/**
 * Request for importing configuration
 */
export interface ConfigurationImportRequest {
    configuration: ConfigurationExportDto;
    validateOnly: boolean;
    sectionsToImport?: string[];
}

/**
 * Result of configuration import operation
 */
export interface ConfigurationImportResult {
    success: boolean;
    message: string;
    validationErrors: ConfigurationValidationError[];
    warnings: string[];
    importedSections: string[];
    skippedSections: string[];
    changedSettingsCount: number;
}

/**
 * Validation error for a configuration field
 */
export interface ConfigurationValidationError {
    section: string;
    field: string;
    error: string;
    providedValue?: string;
}

/**
 * Information about a configuration section
 */
export interface ConfigurationSectionInfo {
    name: string;
    description: string;
}
