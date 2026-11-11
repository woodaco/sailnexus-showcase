<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import ConfigNavigation from '$lib/components/ui/config-navigation.svelte';
	import ConfigNavigationMobile from '$lib/components/ui/config-navigation-mobile.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type {
		ToolCallingConfiguration,
		UpdateToolCallingConfigurationRequest,
		ToolInfo,
		ForumSourceConfig,
		PublicationSourceConfig
	} from '$lib/types/toolCallingConfiguration';
	import {
		Wrench,
		Globe,
		Search,
		Settings,
		RefreshCw,
		Save,
		RotateCcw,
		CheckCircle,
		XCircle,
		Clock,
		Activity
	} from '@lucide/svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';

	import GlobalSettingsSection from './tool-calling/GlobalSettingsSection.svelte';
	import ToolTogglesSection from './tool-calling/ToolTogglesSection.svelte';
	import SourceConfigSection from './tool-calling/SourceConfigSection.svelte';
	import SearchLoggingSection from './tool-calling/SearchLoggingSection.svelte';

	// Section configuration for navigation
	const sections = [
		{ id: 'global-settings', title: 'Global Settings', number: 1, color: 'ocean' as const, icon: Settings },
		{ id: 'tool-toggles', title: 'Tool Toggles', number: 2, color: 'emerald' as const, icon: Wrench },
		{ id: 'source-config', title: 'Source Configuration', number: 3, color: 'purple' as const, icon: Globe },
		{ id: 'search-logging', title: 'Search & Logging', number: 4, color: 'aqua' as const, icon: Search }
	];

	let config = $state<ToolCallingConfiguration>({
		id: 0,
		isEnabled: true,
		maxIterations: 5,
		toolTimeoutSeconds: 30,
		rateLimitDelayMs: 1000,
		maxResultsPerTool: 5,
		webSearchEnabled: true,
		forumsSearchEnabled: true,
		reviewsSearchEnabled: true,
		manufacturerSearchEnabled: true,
		historySearchEnabled: true,
		marketDataSearchEnabled: true,
		forumDomains: '',
		publicationDomains: '',
		marketDomains: '',
		searxngBaseUrl: '',
		userAgent: '',
		fetchPageContent: false,
		maxPageContentLength: 5000,
		toolCallingModelPatterns: '',
		requireCompatibleModel: true,
		detailedLoggingEnabled: true,
		logToolArguments: true,
		logToolResults: false
	});

	let tools = $state<ToolInfo[]>([]);
	let loading = $state(false);
	let saving = $state(false);
	let hasChanges = $state(false);

	// Track original config for change detection
	let originalConfig = $state<string>('');

	// AlertDialog state for reset confirmation
	let showResetConfirmDialog = $state(false);

	// Parsed JSON sources for display
	let forumSources = $state<ForumSourceConfig[]>([]);
	let publicationSources = $state<PublicationSourceConfig[]>([]);

	$effect(() => {
		// Detect changes
		hasChanges = JSON.stringify(config) !== originalConfig;
	});

	onMount(async () => {
		await Promise.all([loadConfig(), loadTools()]);
	});

	async function loadConfig() {
		try {
			loading = true;
			const response = await apiService.get<ToolCallingConfiguration>('/api/toolcallingconfiguration');
			if (response.success && response.data) {
				config = response.data;
				originalConfig = JSON.stringify(response.data);
				parseJsonSources();
			}
		} catch (err) {
			logger.error('Failed to load tool calling configuration', err);
			notifications.add({
				title: 'Error',
				message: 'Failed to load tool calling configuration',
				type: 'error'
			});
		} finally {
			loading = false;
		}
	}

	async function loadTools() {
		try {
			const response = await apiService.get<{ globalEnabled: boolean; tools: ToolInfo[]; totalEnabled: number }>('/api/toolcallingconfiguration/tools');
			if (response.success && response.data) {
				const toolsArray = response.data.tools;
				if (Array.isArray(toolsArray)) {
					tools = toolsArray;
				} else {
					tools = [];
					logger.warn('Tools property is not an array', { type: typeof toolsArray });
				}
			} else {
				tools = [];
				logger.warn('Tools API returned invalid response', { success: response.success, hasData: !!response.data });
			}
		} catch (error) {
			logger.error('Failed to load tools', error instanceof Error ? error : new Error(String(error)));
			tools = [];
		}
	}

	function parseJsonSources() {
		try {
			if (config.forumSourcesJson) {
				forumSources = JSON.parse(config.forumSourcesJson);
			}
		} catch (err) {
			logger.warn('Invalid forumSourcesJson; using empty list', { error: String(err) });
			forumSources = [];
		}
		try {
			if (config.publicationSourcesJson) {
				publicationSources = JSON.parse(config.publicationSourcesJson);
			}
		} catch (err) {
			logger.warn('Invalid publicationSourcesJson; using empty list', { error: String(err) });
			publicationSources = [];
		}
	}

	function updateJsonSources() {
		config.forumSourcesJson = forumSources.length > 0 ? JSON.stringify(forumSources) : undefined;
		config.publicationSourcesJson = publicationSources.length > 0 ? JSON.stringify(publicationSources) : undefined;
	}

	function addForumSource() {
		forumSources = [...forumSources, { domain: '', name: '', focus: '' }];
		updateJsonSources();
	}

	function removeForumSource(index: number) {
		forumSources = forumSources.filter((_, i) => i !== index);
		updateJsonSources();
	}

	function addPublicationSource() {
		publicationSources = [...publicationSources, { domain: '', name: '', focus: '' }];
		updateJsonSources();
	}

	function removePublicationSource(index: number) {
		publicationSources = publicationSources.filter((_, i) => i !== index);
		updateJsonSources();
	}

	async function saveConfig() {
		try {
			saving = true;
			updateJsonSources();

			const updateRequest: UpdateToolCallingConfigurationRequest = {
				isEnabled: config.isEnabled,
				maxIterations: config.maxIterations,
				toolTimeoutSeconds: config.toolTimeoutSeconds,
				rateLimitDelayMs: config.rateLimitDelayMs,
				maxResultsPerTool: config.maxResultsPerTool,
				webSearchEnabled: config.webSearchEnabled,
				forumsSearchEnabled: config.forumsSearchEnabled,
				reviewsSearchEnabled: config.reviewsSearchEnabled,
				manufacturerSearchEnabled: config.manufacturerSearchEnabled,
				historySearchEnabled: config.historySearchEnabled,
				marketDataSearchEnabled: config.marketDataSearchEnabled,
				forumDomains: config.forumDomains,
				forumSourcesJson: config.forumSourcesJson,
				publicationDomains: config.publicationDomains,
				publicationSourcesJson: config.publicationSourcesJson,
				marketDomains: config.marketDomains,
				searxngBaseUrl: config.searxngBaseUrl,
				userAgent: config.userAgent,
				fetchPageContent: config.fetchPageContent,
				maxPageContentLength: config.maxPageContentLength,
				toolCallingModelPatterns: config.toolCallingModelPatterns,
				requireCompatibleModel: config.requireCompatibleModel,
				detailedLoggingEnabled: config.detailedLoggingEnabled,
				logToolArguments: config.logToolArguments,
				logToolResults: config.logToolResults
			};

			const response = await apiService.put<ToolCallingConfiguration>(
				'/api/toolcallingconfiguration',
				updateRequest
			);

			if (response.success && response.data) {
				config = response.data;
				originalConfig = JSON.stringify(response.data);
				parseJsonSources();
				notifications.add({
					title: 'Success',
					message: 'Tool calling configuration saved successfully',
					type: 'success'
				});
			} else {
				notifications.add({
					title: 'Error',
					message: response.error || 'Failed to save configuration',
					type: 'error'
				});
			}
		} catch (err) {
			logger.error('Failed to save tool calling configuration', err);
			notifications.add({
				title: 'Error',
				message: 'Failed to save tool calling configuration',
				type: 'error'
			});
		} finally {
			saving = false;
		}
	}

	function requestResetConfig() {
		showResetConfirmDialog = true;
	}

	async function resetConfig() {
		showResetConfirmDialog = false;

		try {
			saving = true;
			const response = await apiService.post<ToolCallingConfiguration>(
				'/api/toolcallingconfiguration/reset'
			);
			if (response.success && response.data) {
				config = response.data;
				originalConfig = JSON.stringify(response.data);
				parseJsonSources();
				notifications.add({
					title: 'Success',
					message: 'Configuration reset to defaults',
					type: 'success'
				});
			}
		} catch (err) {
			logger.error('Failed to reset tool calling configuration', err);
			notifications.add({
				title: 'Error',
				message: 'Failed to reset configuration',
				type: 'error'
			});
		} finally {
			saving = false;
		}
	}

	const formatDate = (dateStr: string | undefined) => dateStr ? formatDateTime(dateStr) : 'Never';
</script>

<div class="space-y-6">
	<!-- Tab Header with Actions -->
	<div class="flex items-center justify-between">
		<div>
			<h2 class="text-lg font-semibold flex items-center gap-2">
				<Wrench class="w-5 h-5" />
				Tool Calling Configuration
			</h2>
			<p class="text-sm text-muted-foreground mt-1">
				Configure LLM models to search external sources during generation for enhanced boat research
			</p>
		</div>
		<div class="flex gap-2">
			<Button variant="outline" size="sm" onclick={loadConfig} disabled={loading}>
				<RefreshCw class="w-4 h-4 mr-2 {loading ? 'animate-spin' : ''}" />
				Refresh
			</Button>
			<Button variant="outline" size="sm" onclick={requestResetConfig} disabled={saving}>
				<RotateCcw class="w-4 h-4 mr-2" />
				Reset
			</Button>
			<Button size="sm" onclick={saveConfig} disabled={saving || !hasChanges}>
				<Save class="w-4 h-4 mr-2" />
				{saving ? 'Saving...' : 'Save'}
			</Button>
		</div>
	</div>

	<!-- Mobile Navigation -->
	<ConfigNavigationMobile {sections} />

	<!-- Grid layout: Sections + Sidebar -->
	<div class="xl:grid xl:grid-cols-[1fr_14rem] xl:gap-6">
		<!-- Configuration Sections -->
		<div class="grid gap-6">
		<!-- Status Banner -->
		<Card.Root class={config.isEnabled ? 'border-green-500/50 bg-green-500/5' : 'border-yellow-500/50 bg-yellow-500/5'}>
			<Card.Content class="py-4">
				<div class="flex items-center justify-between">
					<div class="flex items-center gap-3">
						{#if config.isEnabled}
							<CheckCircle class="w-5 h-5 text-green-600" />
							<span class="font-medium text-green-700 dark:text-green-400">Tool Calling Enabled</span>
						{:else}
							<XCircle class="w-5 h-5 text-yellow-600" />
							<span class="font-medium text-yellow-700 dark:text-yellow-400">Tool Calling Disabled</span>
						{/if}
						<Badge variant="outline">
							{(tools ?? []).filter((t) => t.enabled).length} / {(tools ?? []).length} tools active
						</Badge>
					</div>
					<div class="flex items-center gap-4 text-sm text-muted-foreground">
						<span class="flex items-center gap-1">
							<Clock class="w-4 h-4" />
							Max {config.maxIterations} iterations
						</span>
						<span class="flex items-center gap-1">
							<Activity class="w-4 h-4" />
							{config.toolTimeoutSeconds}s timeout
						</span>
					</div>
				</div>
			</Card.Content>
		</Card.Root>

		{#if loading}
			<div class="text-center py-12 text-muted-foreground">Loading configuration...</div>
		{:else}
			<GlobalSettingsSection bind:config />
			<ToolTogglesSection bind:config />
			<SourceConfigSection
				bind:config
				bind:forumSources
				bind:publicationSources
				onAddForumSource={addForumSource}
				onRemoveForumSource={removeForumSource}
				onAddPublicationSource={addPublicationSource}
				onRemovePublicationSource={removePublicationSource}
				onUpdateJsonSources={updateJsonSources}
			/>
			<SearchLoggingSection bind:config />

			<!-- Last Updated Info -->
			{#if config.updatedAt}
				<div class="text-sm text-muted-foreground mt-8 text-center">
					Last updated: {formatDate(config.updatedAt)}
					{#if config.updatedBy}
						by {config.updatedBy}
					{/if}
				</div>
			{/if}
		{/if}
		</div>

		<!-- Desktop Navigation Sidebar -->
		<div class="hidden xl:block">
			<ConfigNavigation {sections} />
		</div>
	</div>

	<!-- Reset Configuration Confirmation Dialog -->
	<AlertDialog.Root bind:open={showResetConfirmDialog}>
		<AlertDialog.Content>
			<AlertDialog.Header>
				<AlertDialog.Title>Reset to Default Settings</AlertDialog.Title>
				<AlertDialog.Description>
					Are you sure you want to reset to default settings? This cannot be undone.
				</AlertDialog.Description>
			</AlertDialog.Header>
			<AlertDialog.Footer>
				<AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
				<AlertDialog.Action class="bg-destructive text-destructive-foreground hover:bg-destructive/90" onclick={resetConfig}>Reset</AlertDialog.Action>
			</AlertDialog.Footer>
		</AlertDialog.Content>
	</AlertDialog.Root>
</div>
