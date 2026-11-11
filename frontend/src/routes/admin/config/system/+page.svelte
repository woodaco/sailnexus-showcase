<script lang="ts">
	import { onMount } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import { Button } from '$lib/components/ui/button';
	import ConfigNavigation from '$lib/components/ui/config-navigation.svelte';
	import ConfigNavigationMobile from '$lib/components/ui/config-navigation-mobile.svelte';
	import { apiService, type EmbeddingHealthResponse } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { SystemSettings } from '$lib/types/systemSettings';
	import type { ServiceUrlConfiguration } from '$lib/types/serviceUrlConfiguration';
	import type { ScraperServiceConfiguration } from '$lib/types/scraperServiceConfiguration';
	import type { ImageProcessingConfiguration } from '$lib/types/imageProcessingConfiguration';
	import type { QualityThresholdsConfiguration } from '$lib/types/qualityThresholdsConfiguration';
	import type { ResilienceConfiguration } from '$lib/types/resilienceConfiguration';
	import type { ProxyProviderConfiguration } from '$lib/types/proxyProviderConfiguration';
	import {
		Settings,
		Bug,
		Server,
		Image,
		ShieldCheck,
		Zap,
		Link,
		RotateCcw,
		Database
	} from '@lucide/svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';

	import GeneralSettings from './sections/GeneralSettings.svelte';
	import Debugging from './sections/Debugging.svelte';
	import ScraperService from './sections/ScraperService.svelte';
	import ImageProcessing from './sections/ImageProcessing.svelte';
	import QualityThresholds from './sections/QualityThresholds.svelte';
	import Resilience from './sections/Resilience.svelte';
	import ServiceUrls from './sections/ServiceUrls.svelte';
	import VectorDbHealth from './sections/VectorDbHealth.svelte';
	import FeatureFlags from './sections/FeatureFlags.svelte';

	// Section configuration for navigation
	const sections = [
		{ id: 'general-settings', title: 'General Settings', number: 1, color: 'ocean' as const, icon: Settings },
		{ id: 'debugging', title: 'Debugging', number: 2, color: 'aqua' as const, icon: Bug },
		{ id: 'scraper-service', title: 'Scraper Service', number: 3, color: 'emerald' as const, icon: Server },
		{ id: 'image-processing', title: 'Image Processing', number: 4, color: 'purple' as const, icon: Image },
		{ id: 'quality-thresholds', title: 'Quality Thresholds', number: 5, color: 'amber' as const, icon: ShieldCheck },
		{ id: 'resilience', title: 'Resilience', number: 6, color: 'rose' as const, icon: Zap },
		{ id: 'service-urls', title: 'Service URLs', number: 7, color: 'sunset' as const, icon: Link },
		{ id: 'vector-db-health', title: 'Vector Database', number: 8, color: 'purple' as const, icon: Database },
		{ id: 'feature-flags', title: 'Feature Flags', number: 9, color: 'aqua' as const, icon: ShieldCheck }
	];

	// Feature flag state lives in featureFlagStore (loaded by the section component
	// on mount). Editor lives at /admin/config/features.

	let systemSettings = $state<SystemSettings>({
		id: 0,
		applicationName: 'SailNexus',
		environment: 'Development',
		timezone: 'UTC',
		maxConcurrentScrapers: 5,
		defaultTimeout: 300,
		retryAttempts: 5,
		enableLogging: true,
		logLevel: 'Information',
		loadBalancingStrategy: 'RoundRobin',
		minDelayBetweenScrapersSeconds: 5
	});

	let serviceUrlConfig = $state<ServiceUrlConfiguration>({
		id: 0,
		qdrantUrl: 'http://qdrant:6333',
		flareSolverrUrl: 'http://flaresolverr:8191',
		backendUrl: 'http://host.docker.internal:7107',
		redisUrl: 'redis://redis:6379',
		qdrantUrlExternal: 'http://localhost:6333',
		flareSolverrUrlExternal: 'http://localhost:8191',
		redisUrlExternal: 'redis://localhost:6379',
		qdrantEnabled: true,
		flareSolverrEnabled: true,
		redisEnabled: true,
		connectionTimeoutSeconds: 30,
		readTimeoutSeconds: 60
	});

	let scraperServiceConfig = $state<ScraperServiceConfiguration>({
		id: 0,
		pythonServiceUrl: 'http://127.0.0.1:8001',
		pythonServicePort: 8001,
		delayBetweenRequests: 2000,
		requestTimeout: 30000,
		retryAttempts: 3,
		maxPagesPerScraper: 25,
		maxDepth: 3,
		maxListingsToProcess: 100,
		scoreThreshold: 0.3,
		relevanceThreshold: 0.4,
		simulateUser: true,
		headless: true,
		respectRobotsTxt: true,
		enableSessionPersistence: true,
		userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
		enableProxies: true,
		proxyProvider: 'iproyal',
		proxyEndpoint: 'rotating-residential.iproyal.com:32101'
	});

	// Available proxy providers loaded from database
	let availableProxyProviders = $state<ProxyProviderConfiguration[]>([]);
	let loadingProxyProviders = $state(false);

	let imageProcessingConfig = $state<ImageProcessingConfiguration>({
		id: 0,
		storageType: 'Local',
		localImagePath: 'wwwroot/images',
		localImageUrl: '/images',
		processedImagePath: 'wwwroot/images/processed',
		processedImageUrl: '/images/processed',
		cdnBaseUrl: '',
		azureConnectionString: '',
		azureContainerName: '',
		awsAccessKeyId: '',
		awsSecretAccessKey: '',
		awsRegion: 'us-east-1',
		awsBucketName: '',
		gcsProjectId: '',
		gcsBucketName: '',
		gcsServiceAccountJson: '',
		maxConcurrentUploads: 5,
		maxImageSizeBytes: 52428800,
		maxConcurrentProcessing: 3,
		imageQuality: 85,
		outputFormat: 'WebP',
		watermarkText: 'SailNexus.com',
		enableAutoProcessing: true,
		backgroundProcessingInterval: 30,
		backgroundBatchSize: 10,
		maxConcurrentDownloads: 5,
		imageDownloadTimeout: 30,
		imageDownloadRetryAttempts: 3,
		visionAnalysisModel: '',
		maxConcurrentVisionAnalysis: 2,
		visionAnalysisTimeout: 60,
		autoSetPrimaryImage: true,
		autoReorderImages: true,
		minQualityScore: 30
	});

	let qualityThresholdsConfig = $state<QualityThresholdsConfiguration>({
		id: 0,
		sailboatQualityThreshold: 25,
		generalQualityThreshold: 35,
		boatListingThreshold: 25,
		yachtListingThreshold: 25,
		minConfidenceScore: 0.5,
		confidenceValidityThreshold: 0.2,
		successRateThreshold: 0.8,
		fieldSuccessRateThreshold: 0.6,
		minimumYear: 1950,
		maximumYear: 2030,
		minPrice: 0,
		maxPrice: 100000000,
		minLength: 10,
		maxLength: 200,
		requiredFields: '["title", "price"]'
	});

	let resilienceConfig = $state<ResilienceConfiguration>({
		id: 0,
		maxRetries: 3,
		baseDelaySeconds: 1,
		maxDelaySeconds: 30,
		timeoutSeconds: 60,
		circuitBreakerFailureThreshold: 5,
		circuitBreakerDurationSeconds: 30,
		enableCircuitBreaker: true,
		bulkheadMaxParallelization: 10,
		bulkheadMaxQueuingActions: 100,
		pythonScraperMaxRetries: 3,
		pythonScraperBaseDelay: 2,
		pythonScraperMaxDelay: 60,
		pythonScraperTimeout: 120,
		pythonScraperCBDuration: 60
	});

	let loading = $state(false);
	let savingSystem = $state(false);
	let savingServiceUrls = $state(false);
	let savingScraperService = $state(false);
	let savingImageProcessing = $state(false);
	let savingQualityThresholds = $state(false);
	let savingResilience = $state(false);
	let qdrantStatus = $state<'unknown' | 'connected' | 'failed'>('unknown');
	let flareSolverrStatus = $state<'unknown' | 'connected' | 'failed'>('unknown');
	let testingQdrant = $state(false);
	let testingFlareSolverr = $state(false);
	let testingRedis = $state(false);
	let redisStatus = $state<'unknown' | 'connected' | 'failed'>('unknown');

	let showResetAllDialog = $state(false);
	let resettingAll = $state(false);

	// Vector Database Health state
	let embeddingHealth = $state<EmbeddingHealthResponse | null>(null);
	let loadingEmbeddingHealth = $state(false);
	let reindexing = $state(false);

	// Scraper concurrency gate status (polled every 5s)
	let gateStatus = $state<{ maxPermits: number; availablePermits: number; inUseCount: number } | null>(null);
	let gateInterval: ReturnType<typeof setInterval> | null = null;

	async function pollGateStatus() {
		try {
			const response = await apiService.get('/api/scrapers/concurrency/status');
			if (response?.success && response.data) {
				gateStatus = response.data as typeof gateStatus;
			}
		} catch { /* silent — status widget is non-critical */ }
	}

	onMount(() => {
		gateInterval = setInterval(pollGateStatus, 5000);
		pollGateStatus();
		Promise.all([
			loadSystemSettings(),
			loadServiceUrlConfiguration(),
			loadScraperServiceConfiguration(),
			loadImageProcessingConfiguration(),
			loadQualityThresholdsConfiguration(),
			loadResilienceConfiguration(),
			loadProxyProviders(),
			loadEmbeddingHealth()
		]);
		return () => { if (gateInterval) clearInterval(gateInterval); };
	});

	async function loadSystemSettings() {
		try {
			loading = true;
			const response = await apiService.getSystemSettings();
			if (response.success && response.data) {
				systemSettings = { ...systemSettings, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading system settings', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function loadServiceUrlConfiguration() {
		try {
			const response = await apiService.getServiceUrlConfiguration();
			if (response.success && response.data) {
				serviceUrlConfig = { ...serviceUrlConfig, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading service URL configuration', type: 'error' });
		}
	}

	async function loadScraperServiceConfiguration() {
		try {
			const response = await apiService.getScraperServiceConfiguration();
			if (response.success && response.data) {
				scraperServiceConfig = { ...scraperServiceConfig, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading scraper service configuration', type: 'error' });
		}
	}

	async function loadImageProcessingConfiguration() {
		try {
			const response = await apiService.getImageProcessingConfiguration();
			if (response.success && response.data) {
				imageProcessingConfig = { ...imageProcessingConfig, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading image processing configuration', type: 'error' });
		}
	}

	async function loadQualityThresholdsConfiguration() {
		try {
			const response = await apiService.getQualityThresholdsConfiguration();
			if (response.success && response.data) {
				qualityThresholdsConfig = { ...qualityThresholdsConfig, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading quality thresholds configuration', type: 'error' });
		}
	}

	async function loadResilienceConfiguration() {
		try {
			const response = await apiService.getResilienceConfiguration();
			if (response.success && response.data) {
				resilienceConfig = { ...resilienceConfig, ...response.data };
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading resilience configuration', type: 'error' });
		}
	}

	// Vector Database Health functions
	async function loadEmbeddingHealth() {
		try {
			loadingEmbeddingHealth = true;
			const response = await apiService.getEmbeddingHealth();
			if (response.success && response.data) {
				embeddingHealth = response.data;
			} else {
				embeddingHealth = {
					healthy: false,
					success: false,
					mode: '',
					embeddingModel: '',
					embeddingDimension: 0,
					collectionExists: false,
					collectionDimensionMatch: false,
					collectionPointCount: 0,
					expectedDimension: 0,
					actualDimension: 0,
					status: 'Unreachable',
					message: '',
					errorMessage: response.error || 'Unable to reach vector database service'
				};
			}
		} catch {
			embeddingHealth = {
				healthy: false,
				success: false,
				mode: '',
				embeddingModel: '',
				embeddingDimension: 0,
				collectionExists: false,
				collectionDimensionMatch: false,
				collectionPointCount: 0,
				expectedDimension: 0,
				actualDimension: 0,
				status: 'Error',
				message: '',
				errorMessage: 'Unable to load vector database health'
			};
		} finally {
			loadingEmbeddingHealth = false;
		}
	}

	async function reindexEmbeddings() {
		try {
			reindexing = true;
			const response = await apiService.post('/api/recommendations/reindex-embeddings', {});
			if (response.success && response.data) {
				const data = response.data as Record<string, unknown>;
				if (data.success) {
					notifications.add({
						title: 'Reindexing Complete',
						message: (data.message as string) || 'Vector collection has been reindexed successfully.',
						type: 'success'
					});
				} else {
					notifications.add({
						title: 'Reindex Issue',
						message: (data.errorMessage as string) || 'Reindex returned an error.',
						type: 'warning'
					});
				}
				setTimeout(() => loadEmbeddingHealth(), 3000);
			} else {
				throw new Error(response.error || 'Failed to start reindexing');
			}
		} catch (error) {
			const msg = error instanceof Error ? error.message : 'Failed to start reindexing';
			notifications.add({ title: 'Error', message: msg, type: 'error' });
		} finally {
			reindexing = false;
		}
	}

	// Proxy Provider functions
	async function loadProxyProviders() {
		try {
			loadingProxyProviders = true;
			const response = await apiService.get<ProxyProviderConfiguration[]>('/api/proxyproviderconfiguration');
			if (response.success && response.data) {
				availableProxyProviders = response.data;
			}
		} catch {
			// Non-critical - proxy providers may not be configured yet
		} finally {
			loadingProxyProviders = false;
		}
	}

	function onProxyProviderChange(providerType: string) {
		const provider = availableProxyProviders.find(p => p.providerType.toLowerCase() === providerType.toLowerCase());
		if (provider && provider.proxyHost && provider.proxyPort) {
			scraperServiceConfig.proxyEndpoint = `${provider.proxyHost}:${provider.proxyPort}`;
		}
		scraperServiceConfig.proxyProvider = providerType;
	}

	async function saveSystemSettings() {
		try {
			savingSystem = true;
			const request = {
				applicationName: systemSettings.applicationName,
				environment: systemSettings.environment,
				timezone: systemSettings.timezone,
				maxConcurrentScrapers: Number(systemSettings.maxConcurrentScrapers),
				defaultTimeout: Number(systemSettings.defaultTimeout),
				retryAttempts: Number(systemSettings.retryAttempts),
				enableLogging: systemSettings.enableLogging,
				logLevel: systemSettings.logLevel,
				loadBalancingStrategy: systemSettings.loadBalancingStrategy,
				minDelayBetweenScrapersSeconds: Number(systemSettings.minDelayBetweenScrapersSeconds)
			};

			const response = await apiService.updateSystemSettings(request);
			if (response.success) {
				notifications.add({ title: 'Success', message: 'System settings saved successfully', type: 'success' });
				systemSettings = { ...systemSettings, ...response.data! };
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save system settings', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving system settings', type: 'error' });
		} finally {
			savingSystem = false;
		}
	}

	async function resetSystemSettingsToDefaults() {
		try {
			savingSystem = true;
			const response = await apiService.resetSystemSettings();
			if (response.success && response.data) {
				systemSettings = response.data;
				notifications.add({ title: 'Success', message: 'System settings reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset system settings', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting system settings', type: 'error' });
		} finally {
			savingSystem = false;
		}
	}

	async function saveServiceUrlConfiguration() {
		try {
			savingServiceUrls = true;
			const response = await apiService.updateServiceUrlConfiguration({
				qdrantUrl: serviceUrlConfig.qdrantUrl,
				flareSolverrUrl: serviceUrlConfig.flareSolverrUrl,
				backendUrl: serviceUrlConfig.backendUrl,
				redisUrl: serviceUrlConfig.redisUrl,
				qdrantUrlExternal: serviceUrlConfig.qdrantUrlExternal,
				flareSolverrUrlExternal: serviceUrlConfig.flareSolverrUrlExternal,
				redisUrlExternal: serviceUrlConfig.redisUrlExternal,
				qdrantEnabled: serviceUrlConfig.qdrantEnabled,
				flareSolverrEnabled: serviceUrlConfig.flareSolverrEnabled,
				redisEnabled: serviceUrlConfig.redisEnabled,
				connectionTimeoutSeconds: Number(serviceUrlConfig.connectionTimeoutSeconds),
				readTimeoutSeconds: Number(serviceUrlConfig.readTimeoutSeconds)
			});

			if (response.success && response.data) {
				serviceUrlConfig = { ...serviceUrlConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Service URL configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save service URL configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving service URL configuration', type: 'error' });
		} finally {
			savingServiceUrls = false;
		}
	}

	async function resetServiceUrlsToDefaults() {
		try {
			savingServiceUrls = true;
			const response = await apiService.resetServiceUrlConfiguration();
			if (response.success && response.data) {
				serviceUrlConfig = response.data;
				notifications.add({ title: 'Success', message: 'Service URL configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset service URL configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting service URL configuration', type: 'error' });
		} finally {
			savingServiceUrls = false;
		}
	}

	async function saveScraperServiceConfiguration() {
		try {
			savingScraperService = true;
			const response = await apiService.updateScraperServiceConfiguration({
				pythonServiceUrl: scraperServiceConfig.pythonServiceUrl,
				pythonServicePort: Number(scraperServiceConfig.pythonServicePort),
				delayBetweenRequests: Number(scraperServiceConfig.delayBetweenRequests),
				requestTimeout: Number(scraperServiceConfig.requestTimeout),
				retryAttempts: Number(scraperServiceConfig.retryAttempts),
				maxPagesPerScraper: Number(scraperServiceConfig.maxPagesPerScraper),
				maxDepth: Number(scraperServiceConfig.maxDepth),
				maxListingsToProcess: Number(scraperServiceConfig.maxListingsToProcess),
				scoreThreshold: Number(scraperServiceConfig.scoreThreshold),
				relevanceThreshold: Number(scraperServiceConfig.relevanceThreshold),
				simulateUser: scraperServiceConfig.simulateUser,
				headless: scraperServiceConfig.headless,
				respectRobotsTxt: scraperServiceConfig.respectRobotsTxt,
				enableSessionPersistence: scraperServiceConfig.enableSessionPersistence,
				userAgent: scraperServiceConfig.userAgent,
				enableProxies: scraperServiceConfig.enableProxies,
				proxyProvider: scraperServiceConfig.proxyProvider,
				proxyEndpoint: scraperServiceConfig.proxyEndpoint
			});

			if (response.success && response.data) {
				scraperServiceConfig = { ...scraperServiceConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Scraper service configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save scraper service configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving scraper service configuration', type: 'error' });
		} finally {
			savingScraperService = false;
		}
	}

	async function resetScraperServiceToDefaults() {
		try {
			savingScraperService = true;
			const response = await apiService.resetScraperServiceConfiguration();
			if (response.success && response.data) {
				scraperServiceConfig = { ...scraperServiceConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Scraper service configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset scraper service configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting scraper service configuration', type: 'error' });
		} finally {
			savingScraperService = false;
		}
	}

	async function saveImageProcessingConfiguration() {
		try {
			savingImageProcessing = true;
			const response = await apiService.updateImageProcessingConfiguration({
				storageType: imageProcessingConfig.storageType,
				localImagePath: imageProcessingConfig.localImagePath,
				localImageUrl: imageProcessingConfig.localImageUrl,
				processedImagePath: imageProcessingConfig.processedImagePath,
				processedImageUrl: imageProcessingConfig.processedImageUrl,
				cdnBaseUrl: imageProcessingConfig.cdnBaseUrl,
				azureConnectionString: imageProcessingConfig.azureConnectionString,
				azureContainerName: imageProcessingConfig.azureContainerName,
				awsAccessKeyId: imageProcessingConfig.awsAccessKeyId,
				awsSecretAccessKey: imageProcessingConfig.awsSecretAccessKey,
				awsRegion: imageProcessingConfig.awsRegion,
				awsBucketName: imageProcessingConfig.awsBucketName,
				gcsProjectId: imageProcessingConfig.gcsProjectId,
				gcsBucketName: imageProcessingConfig.gcsBucketName,
				gcsServiceAccountJson: imageProcessingConfig.gcsServiceAccountJson,
				maxConcurrentUploads: Number(imageProcessingConfig.maxConcurrentUploads),
				maxImageSizeBytes: Number(imageProcessingConfig.maxImageSizeBytes),
				maxConcurrentProcessing: Number(imageProcessingConfig.maxConcurrentProcessing),
				imageQuality: Number(imageProcessingConfig.imageQuality),
				outputFormat: imageProcessingConfig.outputFormat,
				watermarkText: imageProcessingConfig.watermarkText,
				enableAutoProcessing: imageProcessingConfig.enableAutoProcessing,
				backgroundProcessingInterval: Number(imageProcessingConfig.backgroundProcessingInterval),
				backgroundBatchSize: Number(imageProcessingConfig.backgroundBatchSize),
				maxConcurrentDownloads: Number(imageProcessingConfig.maxConcurrentDownloads),
				imageDownloadTimeout: Number(imageProcessingConfig.imageDownloadTimeout),
				imageDownloadRetryAttempts: Number(imageProcessingConfig.imageDownloadRetryAttempts),
				visionAnalysisModel: imageProcessingConfig.visionAnalysisModel,
				maxConcurrentVisionAnalysis: Number(imageProcessingConfig.maxConcurrentVisionAnalysis),
				visionAnalysisTimeout: Number(imageProcessingConfig.visionAnalysisTimeout),
				autoSetPrimaryImage: imageProcessingConfig.autoSetPrimaryImage,
				autoReorderImages: imageProcessingConfig.autoReorderImages,
				minQualityScore: Number(imageProcessingConfig.minQualityScore)
			});

			if (response.success && response.data) {
				imageProcessingConfig = { ...imageProcessingConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Image processing configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save image processing configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving image processing configuration', type: 'error' });
		} finally {
			savingImageProcessing = false;
		}
	}

	async function resetImageProcessingToDefaults() {
		try {
			savingImageProcessing = true;
			const response = await apiService.resetImageProcessingConfiguration();
			if (response.success && response.data) {
				imageProcessingConfig = { ...imageProcessingConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Image processing configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset image processing configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting image processing configuration', type: 'error' });
		} finally {
			savingImageProcessing = false;
		}
	}

	async function saveQualityThresholdsConfiguration() {
		try {
			savingQualityThresholds = true;
			const response = await apiService.updateQualityThresholdsConfiguration({
				sailboatQualityThreshold: Number(qualityThresholdsConfig.sailboatQualityThreshold),
				generalQualityThreshold: Number(qualityThresholdsConfig.generalQualityThreshold),
				boatListingThreshold: Number(qualityThresholdsConfig.boatListingThreshold),
				yachtListingThreshold: Number(qualityThresholdsConfig.yachtListingThreshold),
				minConfidenceScore: Number(qualityThresholdsConfig.minConfidenceScore),
				confidenceValidityThreshold: Number(qualityThresholdsConfig.confidenceValidityThreshold),
				successRateThreshold: Number(qualityThresholdsConfig.successRateThreshold),
				fieldSuccessRateThreshold: Number(qualityThresholdsConfig.fieldSuccessRateThreshold),
				minimumYear: Number(qualityThresholdsConfig.minimumYear),
				maximumYear: Number(qualityThresholdsConfig.maximumYear),
				minPrice: Number(qualityThresholdsConfig.minPrice),
				maxPrice: Number(qualityThresholdsConfig.maxPrice),
				minLength: Number(qualityThresholdsConfig.minLength),
				maxLength: Number(qualityThresholdsConfig.maxLength),
				requiredFields: qualityThresholdsConfig.requiredFields
			});

			if (response.success && response.data) {
				qualityThresholdsConfig = { ...qualityThresholdsConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Quality thresholds configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save quality thresholds configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving quality thresholds configuration', type: 'error' });
		} finally {
			savingQualityThresholds = false;
		}
	}

	async function resetQualityThresholdsToDefaults() {
		try {
			savingQualityThresholds = true;
			const response = await apiService.resetQualityThresholdsConfiguration();
			if (response.success && response.data) {
				qualityThresholdsConfig = { ...qualityThresholdsConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Quality thresholds configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset quality thresholds configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting quality thresholds configuration', type: 'error' });
		} finally {
			savingQualityThresholds = false;
		}
	}

	async function saveResilienceConfiguration() {
		try {
			savingResilience = true;
			const response = await apiService.updateResilienceConfiguration({
				maxRetries: Number(resilienceConfig.maxRetries),
				baseDelaySeconds: Number(resilienceConfig.baseDelaySeconds),
				maxDelaySeconds: Number(resilienceConfig.maxDelaySeconds),
				timeoutSeconds: Number(resilienceConfig.timeoutSeconds),
				circuitBreakerFailureThreshold: Number(resilienceConfig.circuitBreakerFailureThreshold),
				circuitBreakerDurationSeconds: Number(resilienceConfig.circuitBreakerDurationSeconds),
				enableCircuitBreaker: resilienceConfig.enableCircuitBreaker,
				bulkheadMaxParallelization: Number(resilienceConfig.bulkheadMaxParallelization),
				bulkheadMaxQueuingActions: Number(resilienceConfig.bulkheadMaxQueuingActions),
				pythonScraperMaxRetries: Number(resilienceConfig.pythonScraperMaxRetries),
				pythonScraperBaseDelay: Number(resilienceConfig.pythonScraperBaseDelay),
				pythonScraperMaxDelay: Number(resilienceConfig.pythonScraperMaxDelay),
				pythonScraperTimeout: Number(resilienceConfig.pythonScraperTimeout),
				pythonScraperCBDuration: Number(resilienceConfig.pythonScraperCBDuration)
			});

			if (response.success && response.data) {
				resilienceConfig = { ...resilienceConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Resilience configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save resilience configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error saving resilience configuration', type: 'error' });
		} finally {
			savingResilience = false;
		}
	}

	async function resetResilienceToDefaults() {
		try {
			savingResilience = true;
			const response = await apiService.resetResilienceConfiguration();
			if (response.success && response.data) {
				resilienceConfig = { ...resilienceConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'Resilience configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset resilience configuration', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting resilience configuration', type: 'error' });
		} finally {
			savingResilience = false;
		}
	}

	async function resetAllToDefaults() {
		try {
			resettingAll = true;

			const results = await Promise.allSettled([
				apiService.resetSystemSettings(),
				apiService.resetServiceUrlConfiguration(),
				apiService.resetScraperServiceConfiguration(),
				apiService.resetImageProcessingConfiguration(),
				apiService.resetQualityThresholdsConfiguration(),
				apiService.resetResilienceConfiguration(),
				// LLM Configuration is listed in the confirmation dialog, so it
				// must actually be reset. This page holds no local LLM state to
				// refresh (LLM config lives under /admin/config/ai), so it only
				// needs to participate in the success/failure tally.
				apiService.resetLlmConfiguration()
			]);

			const succeeded = results.filter(r => r.status === 'fulfilled' && r.value.success).length;
			const failed = results.length - succeeded;

			if (results[0].status === 'fulfilled' && results[0].value.success && results[0].value.data) {
				systemSettings = results[0].value.data;
			}
			if (results[1].status === 'fulfilled' && results[1].value.success && results[1].value.data) {
				serviceUrlConfig = results[1].value.data;
			}
			if (results[2].status === 'fulfilled' && results[2].value.success && results[2].value.data) {
				scraperServiceConfig = { ...scraperServiceConfig, ...results[2].value.data };
			}
			if (results[3].status === 'fulfilled' && results[3].value.success && results[3].value.data) {
				imageProcessingConfig = { ...imageProcessingConfig, ...results[3].value.data };
			}
			if (results[4].status === 'fulfilled' && results[4].value.success && results[4].value.data) {
				qualityThresholdsConfig = { ...qualityThresholdsConfig, ...results[4].value.data };
			}
			if (results[5].status === 'fulfilled' && results[5].value.success && results[5].value.data) {
				resilienceConfig = { ...resilienceConfig, ...results[5].value.data };
			}

			if (failed === 0) {
				notifications.add({
					title: 'Success',
					message: 'All settings have been reset to defaults',
					type: 'success'
				});
			} else if (succeeded > 0) {
				notifications.add({
					title: 'Partial Success',
					message: `${succeeded} of ${results.length} configurations reset successfully`,
					type: 'warning'
				});
			} else {
				notifications.add({
					title: 'Error',
					message: 'Failed to reset settings to defaults',
					type: 'error'
				});
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error resetting all settings to defaults', type: 'error' });
		} finally {
			resettingAll = false;
			showResetAllDialog = false;
		}
	}

	interface ServiceHealthResponse {
		isHealthy: boolean;
		errorMessage?: string;
	}

	async function testQdrantConnection() {
		try {
			testingQdrant = true;
			qdrantStatus = 'unknown';

			const response = await apiService.get<ServiceHealthResponse>('/api/health/qdrant');
			const healthData = response.data as ServiceHealthResponse | undefined;
			if (response.success && healthData?.isHealthy) {
				qdrantStatus = 'connected';
				notifications.add({ title: 'Success', message: 'Successfully connected to Qdrant', type: 'success' });
			} else {
				qdrantStatus = 'failed';
				notifications.add({ title: 'Warning', message: healthData?.errorMessage || 'Could not connect to Qdrant', type: 'warning' });
			}
		} catch {
			qdrantStatus = 'failed';
			notifications.add({ title: 'Error', message: 'Failed to test Qdrant connection', type: 'error' });
		} finally {
			testingQdrant = false;
		}
	}

	async function testFlareSolverrConnection() {
		try {
			testingFlareSolverr = true;
			flareSolverrStatus = 'unknown';

			const response = await apiService.get<ServiceHealthResponse>('/api/health/flaresolverr');
			const healthData = response.data as ServiceHealthResponse | undefined;
			if (response.success && healthData?.isHealthy) {
				flareSolverrStatus = 'connected';
				notifications.add({ title: 'Success', message: 'Successfully connected to FlareSolverr', type: 'success' });
			} else {
				flareSolverrStatus = 'failed';
				notifications.add({ title: 'Warning', message: healthData?.errorMessage || 'Could not connect to FlareSolverr', type: 'warning' });
			}
		} catch {
			flareSolverrStatus = 'failed';
			notifications.add({ title: 'Error', message: 'Failed to test FlareSolverr connection', type: 'error' });
		} finally {
			testingFlareSolverr = false;
		}
	}

	async function testRedisConnection() {
		try {
			testingRedis = true;
			redisStatus = 'unknown';

			const response = await apiService.get<ServiceHealthResponse>('/api/health/redis');
			const healthData = response.data as ServiceHealthResponse | undefined;
			if (response.success && healthData?.isHealthy) {
				redisStatus = 'connected';
				notifications.add({ title: 'Success', message: 'Successfully connected to Redis', type: 'success' });
			} else {
				redisStatus = 'failed';
				notifications.add({ title: 'Warning', message: healthData?.errorMessage || 'Could not connect to Redis', type: 'warning' });
			}
		} catch {
			redisStatus = 'failed';
			notifications.add({ title: 'Error', message: 'Failed to test Redis connection', type: 'error' });
		} finally {
			testingRedis = false;
		}
	}
</script>

<svelte:head>
	<title>System configuration — SailNexus</title>
</svelte:head>

<AdminPage
	title="System configuration"
	description="Configure application settings, services, and integrations"
>
	{#snippet actions()}
		<Button
			variant="outline"
			onclick={() => (showResetAllDialog = true)}
			disabled={resettingAll}
			size="sm"
		>
			<RotateCcw class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Reset to defaults</span>
		</Button>
	{/snippet}

	<!-- Mobile Navigation -->
	<ConfigNavigationMobile {sections} />

	<!-- Grid layout: Sections + Sidebar -->
	<div class="xl:grid xl:grid-cols-[1fr_14rem] xl:gap-6">
		<div class="grid gap-6">
			<GeneralSettings
				bind:systemSettings
				{savingSystem}
				onSave={saveSystemSettings}
				onReset={resetSystemSettingsToDefaults}
			/>
			<Debugging
				bind:systemSettings
				{savingSystem}
				{gateStatus}
				onSave={saveSystemSettings}
			/>
			<ScraperService
				bind:scraperServiceConfig
				{availableProxyProviders}
				{savingScraperService}
				onSave={saveScraperServiceConfiguration}
				onReset={resetScraperServiceToDefaults}
				{onProxyProviderChange}
			/>
			<ImageProcessing
				bind:imageProcessingConfig
				{savingImageProcessing}
				onSave={saveImageProcessingConfiguration}
				onReset={resetImageProcessingToDefaults}
			/>
			<QualityThresholds
				bind:qualityThresholdsConfig
				{savingQualityThresholds}
				onSave={saveQualityThresholdsConfiguration}
				onReset={resetQualityThresholdsToDefaults}
			/>
			<Resilience
				bind:resilienceConfig
				{savingResilience}
				onSave={saveResilienceConfiguration}
				onReset={resetResilienceToDefaults}
			/>
			<ServiceUrls
				bind:serviceUrlConfig
				{savingServiceUrls}
				{qdrantStatus}
				{flareSolverrStatus}
				{redisStatus}
				{testingQdrant}
				{testingFlareSolverr}
				{testingRedis}
				onSave={saveServiceUrlConfiguration}
				onReset={resetServiceUrlsToDefaults}
				onTestQdrant={testQdrantConnection}
				onTestFlareSolverr={testFlareSolverrConnection}
				onTestRedis={testRedisConnection}
			/>
			<VectorDbHealth
				{embeddingHealth}
				{loadingEmbeddingHealth}
				{reindexing}
				onRefresh={loadEmbeddingHealth}
				onReindex={reindexEmbeddings}
			/>
			<FeatureFlags />
		</div>

		<!-- Desktop Navigation Sidebar -->
		<div class="hidden xl:block">
			<ConfigNavigation {sections} />
		</div>
	</div>
</AdminPage>

<!-- Reset All to Defaults Confirmation Dialog -->
<AlertDialog.Root bind:open={showResetAllDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Reset All Settings to Defaults</AlertDialog.Title>
			<AlertDialog.Description>
				Are you sure you want to reset <strong>all system configurations</strong> to their default values?
				This will reset:
				<ul class="list-disc list-inside mt-2 space-y-1 text-sm">
					<li>General Settings</li>
					<li>Scraper Service Configuration</li>
					<li>Image Processing Configuration</li>
					<li>Quality Thresholds Configuration</li>
					<li>Resilience Configuration</li>
					<li>LLM Configuration</li>
					<li>Service URL Configuration</li>
				</ul>
				<p class="mt-3 text-destructive font-medium">This action cannot be undone.</p>
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={() => showResetAllDialog = false}>
				Cancel
			</AlertDialog.Cancel>
			<AlertDialog.Action onclick={resetAllToDefaults} disabled={resettingAll}>
				{resettingAll ? 'Resetting...' : 'Reset All Settings'}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
