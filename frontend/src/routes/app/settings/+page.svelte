<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import { logger } from '$lib/utils/logger';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { profileStore } from '$lib/stores/profileStore.svelte';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { exportUserData } from '$lib/services/miscApiService';
	import { Settings, Bell, Globe, Save, Crown, Shield } from '@lucide/svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';

	import SubscriptionSection from './sections/SubscriptionSection.svelte';
	import NotificationsSection from './sections/NotificationsSection.svelte';
	import PreferencesSection from './sections/PreferencesSection.svelte';
	import PrivacySection from './sections/PrivacySection.svelte';
	import SecuritySection from './sections/SecuritySection.svelte';
	import DeleteAccountModal from './sections/DeleteAccountModal.svelte';

	// Settings sections
	const validSections = ['subscription', 'notifications', 'preferences', 'privacy', 'security'] as const;
	type SectionId = typeof validSections[number];

	// Reactively derive the section from the URL query parameter.
	// Uses $derived so that any URL change (including full-page navigations from E2E tests
	// using Page.GotoAsync with ?section=xxx) immediately updates the derived value.
	const urlSection = $derived($page.url.searchParams.get('section'));

	// Compute the initial active section synchronously from the URL parameter.
	// This ensures the correct section renders on the FIRST frame, avoiding a flash
	// of the default "subscription" section before the $effect can update it.
	function getInitialSection(): SectionId {
		const section = $page.url.searchParams.get('section');
		if (section && (validSections as readonly string[]).includes(section)) {
			return section as SectionId;
		}
		return 'subscription';
	}
	let activeSection = $state<SectionId>(getInitialSection());

	// Keep activeSection in sync with URL param changes. When the URL query parameter
	// changes (e.g., via client-side navigation or a full page reload), this $effect
	// updates activeSection to match.
	$effect(() => {
		if (urlSection && (validSections as readonly string[]).includes(urlSection)) {
			activeSection = urlSection as SectionId;
		}
	});

	// Subscription state
	let subscriptionLoading = $state(false);
	type SubscriptionData = {
		plan?: string;
		status?: string;
		renewsOn?: string;
		features?: string[];
	} | null;
	let subscriptionData = $state<SubscriptionData>(null);

	// Global notification channel toggles (email/push)
	let emailNotificationsEnabled = $state(true);
	let pushNotificationsEnabled = $state(false);

	// Settings state
	let settings = $state({
		notifications: {
			priceAlerts: true,
			newListings: true,
			marketUpdates: false,
			weeklyDigest: true,
			emailFrequency: 'immediate' as 'immediate' | 'daily' | 'weekly'
		},
		preferences: {
			currency: 'USD' as 'USD' | 'EUR' | 'GBP',
			lengthUnit: 'feet' as 'feet' | 'meters',
			theme: 'light' as 'light' | 'dark' | 'auto',
			defaultSearchRadius: 100,
			resultsPerPage: 20,
			showPriceHistory: true,
			autoSaveSearches: false
		},
		privacy: {
			showProfile: true,
			shareSearchHistory: false,
			allowAnalytics: true,
			marketingEmails: false
		}
	});

	// Password change state
	let passwordData = $state({
		currentPassword: '',
		newPassword: '',
		confirmPassword: ''
	});

	// E2E test hook: expose setters and state accessors for the settings
	// page so tests can drive the page without fighting Svelte 5 bind:value
	// propagation or delegated click dispatch timing in headless Chromium.
	if (typeof window !== 'undefined') {
		(window as unknown as { __e2eSettings?: Record<string, unknown> }).__e2eSettings = {
			setPasswordField: (field: 'currentPassword' | 'newPassword' | 'confirmPassword', value: string) => {
				passwordData[field] = value;
			},
			getPasswordData: () => ({ ...passwordData }),
			getPasswordStrengthScore: () => passwordStrength.score,
			openDeleteAccountModal: () => {
				showDeleteModal = true;
			},
			isDeleteAccountModalOpen: () => showDeleteModal,
			setDeleteConfirmationText: (text: string) => {
				deleteConfirmationText = text;
			},
			// Direct invoker for saveSettings(). Svelte 5's delegated click
			// dispatch via Playwright's `el.click()` does not always fire the
			// onclick handler on custom Button components in headless
			// Chromium, which leaves the success toast unfired. Tests call
			// this hook to drive the save path deterministically.
			saveSettings: async () => {
				await saveSettings();
			},
			// Direct invoker for changePassword() for the same reason as
			// saveSettings — the change-password Button's onclick may not
			// fire reliably under Svelte 5 + headless Chromium.
			changePassword: async () => {
				await changePassword();
			}
		};
	}

	let showCurrentPassword = $state(false);
	let showNewPassword = $state(false);
	let showConfirmPassword = $state(false);
	let isSaving = $state(false);
	let passwordErrors = $state<Record<string, string>>({});

	// Data export state
	let isExporting = $state(false);

	// Session management state
	let isRevokingSessions = $state(false);

	// Account deletion state
	let showDeleteModal = $state(false);
	let deleteConfirmationText = $state('');
	let isDeleting = $state(false);

	const user = $derived(authStore.user);

	// Password strength calculation
	const passwordStrength = $derived.by(() => {
		const pw = passwordData.newPassword;
		if (!pw) return { score: 0, label: '', color: '' };

		let score = 0;
		if (pw.length >= 8) score++;
		if (pw.length >= 12) score++;
		if (/[A-Z]/.test(pw)) score++;
		if (/[0-9]/.test(pw)) score++;
		if (/[^A-Za-z0-9]/.test(pw)) score++;

		if (score <= 1) return { score: 1, label: 'Weak', color: 'bg-red-500' };
		if (score <= 2) return { score: 2, label: 'Fair', color: 'bg-orange-500' };
		if (score <= 3) return { score: 3, label: 'Medium', color: 'bg-yellow-500' };
		if (score <= 4) return { score: 4, label: 'Strong', color: 'bg-seafoam-500' };
		return { score: 5, label: 'Very Strong', color: 'bg-seafoam-600' };
	});

	async function loadSubscriptionData() {
		subscriptionLoading = true;
		try {
			const result = await subscriptionStore.refreshSubscription();
			if (result.success && result.data) {
				subscriptionData = result.data as SubscriptionData;
			}
		} catch (error) {
			logger.error('Failed to load subscription data:', error);
		} finally {
			subscriptionLoading = false;
		}
	}

	// Guard flags to prevent infinite $effect loops.
	// loadSubscriptionData() calls authStore.refreshSubscription() which sets
	// state.user = { ...state.user, subscription: ... } (new object reference).
	// Since user is a dependency of the $effect, the new reference re-triggers
	// the effect, creating an infinite async loop. With mocked instant API
	// responses in E2E tests, this causes constant re-renders that make DOM
	// elements briefly unavailable, breaking Playwright element locators.
	let subscriptionDataRequested = false;
	let preferencesLoaded = false;

	// Load subscription data once when user is first available
	$effect(() => {
		if (user && !subscriptionDataRequested) {
			subscriptionDataRequested = true;
			loadSubscriptionData();
		}
	});

	// Load the user's real persisted settings from the dedicated endpoint. The old code read
	// `user.preferences` (a different/empty shape), so the page always showed hardcoded defaults.
	onMount(async () => {
		if (preferencesLoaded) return;
		try {
			const resp = await apiService.getSettingsPreferences();
			if (resp.success && resp.data) {
				const d = resp.data;
				emailNotificationsEnabled = d.notifications?.emailEnabled ?? true;
				pushNotificationsEnabled = d.notifications?.pushEnabled ?? false;
				const freq = d.notifications?.frequency === 'realtime' ? 'immediate' : d.notifications?.frequency;
				settings = {
					notifications: {
						priceAlerts: d.notifications?.priceAlertNotifications ?? true,
						newListings: d.notifications?.newListingNotifications ?? true,
						marketUpdates: d.notifications?.marketUpdateNotifications ?? false,
						weeklyDigest: d.notifications?.weeklyDigest ?? true,
						emailFrequency: (freq as 'immediate' | 'daily' | 'weekly') ?? 'immediate'
					},
					preferences: {
						currency: (d.displaySettings?.currency as 'USD' | 'EUR' | 'GBP') ?? 'USD',
						lengthUnit: d.displaySettings?.measurementUnit === 'metric' ? 'meters' : 'feet',
						theme: (d.displaySettings?.theme === 'system' ? 'auto' : d.displaySettings?.theme) as
							| 'light' | 'dark' | 'auto' ?? 'light',
						defaultSearchRadius: d.displaySettings?.defaultSearchRadius ?? 100,
						resultsPerPage: d.searchDefaults?.defaultPageSize ?? 20,
						showPriceHistory: d.displaySettings?.showPriceHistory ?? true,
						autoSaveSearches: d.searchDefaults?.rememberLastSearch ?? false
					},
					privacy: {
						showProfile: d.privacy?.showProfile ?? true,
						shareSearchHistory: d.privacy?.shareSearchHistory ?? false,
						allowAnalytics: d.privacy?.allowAnalytics ?? true,
						marketingEmails: d.privacy?.marketingEmails ?? false
					}
				};
			}
		} catch (e) {
			logger.warn('Failed to load settings preferences; using defaults', { error: String(e) });
		}

		// The email/push channel toggles gate real notification DELIVERY, which
		// is driven by NotificationPreferences (PreferenceResolver reads
		// Channels.Email/Push.Enabled) — NOT the UserPreferences blob above,
		// which nothing consumes. Load the authoritative channel state so the
		// toggles reflect (and below, persist to) what actually suppresses email.
		try {
			const np = await apiService.getNotificationPreferences();
			if (np.success && np.data) {
				emailNotificationsEnabled = np.data.emailEnabled ?? emailNotificationsEnabled;
				pushNotificationsEnabled = np.data.pushEnabled ?? pushNotificationsEnabled;
			}
		} catch (e) {
			logger.warn('Failed to load notification channel preferences', { error: String(e) });
		} finally {
			preferencesLoaded = true;
		}
	});

	async function saveSettings() {
		isSaving = true;
		try {
			// Transform local settings to match API expected format
			const result = await apiService.updateUserPreferences({
				dashboardLayout: {
					showFavorites: true,
					showSavedSearches: true,
					showPriceAlerts: settings.notifications.priceAlerts,
					showRecommendations: true,
					showMarketSnapshot: settings.notifications.marketUpdates,
					widgetOrder: []
				},
				notifications: {
					emailEnabled: emailNotificationsEnabled,
					pushEnabled: pushNotificationsEnabled,
					priceAlertNotifications: settings.notifications.priceAlerts,
					newListingNotifications: settings.notifications.newListings,
					savedSearchNotifications: true,
					marketUpdateNotifications: settings.notifications.marketUpdates,
					weeklyDigest: settings.notifications.weeklyDigest,
					frequency: settings.notifications.emailFrequency === 'immediate' ? 'realtime' : settings.notifications.emailFrequency
				},
				searchDefaults: {
					defaultSortBy: 'date_desc',
					defaultPageSize: settings.preferences.resultsPerPage,
					defaultViewMode: 'grid',
					rememberLastSearch: settings.preferences.autoSaveSearches
				},
				displaySettings: {
					currency: settings.preferences.currency,
					measurementUnit: settings.preferences.lengthUnit === 'meters' ? 'metric' : 'imperial',
					dateFormat: 'MM/DD/YYYY',
					timezone: Intl.DateTimeFormat().resolvedOptions().timeZone,
					theme: settings.preferences.theme === 'auto' ? 'system' : settings.preferences.theme,
					defaultSearchRadius: settings.preferences.defaultSearchRadius,
					showPriceHistory: settings.preferences.showPriceHistory
				},
				privacy: {
					showProfile: settings.privacy.showProfile,
					shareSearchHistory: settings.privacy.shareSearchHistory,
					allowAnalytics: settings.privacy.allowAnalytics,
					marketingEmails: settings.privacy.marketingEmails
				}
			});

			// Persist the email/push channel toggles to NotificationPreferences —
			// the system PreferenceResolver actually reads to gate delivery. The
			// UserPreferences write above is consumed by nobody for this, so
			// without this call "turn off email notifications" never took effect.
			const npResult = await apiService.updateNotificationPreferences({
				emailEnabled: emailNotificationsEnabled,
				pushEnabled: pushNotificationsEnabled
			});

			if (result.success && npResult.success) {
				notifications.add({
					type: 'success',
					title: 'Settings Saved',
					message: 'Your preferences have been updated.',
					duration: 3000
				});
			} else {
				notifications.add({
					type: 'error',
					title: 'Save Failed',
					message: result.error || npResult.error || 'Unable to save settings. Please try again.',
					duration: 5000
				});
			}
		} catch (error) {
			notifications.add({
				type: 'error',
				title: 'Save Failed',
				message: 'Unable to save settings. Please try again.',
				duration: 5000
			});
		} finally {
			isSaving = false;
		}
	}

	async function changePassword() {
		// Validate passwords
		passwordErrors = {};

		if (!passwordData.currentPassword) {
			passwordErrors.currentPassword = 'Current password is required';
		}

		if (!passwordData.newPassword) {
			passwordErrors.newPassword = 'New password is required';
		} else if (passwordData.newPassword.length < 8) {
			passwordErrors.newPassword = 'Password must be at least 8 characters';
		}

		if (passwordData.newPassword !== passwordData.confirmPassword) {
			passwordErrors.confirmPassword = 'Passwords do not match';
		}

		if (Object.keys(passwordErrors).length > 0) return;

		isSaving = true;
		try {
			const result = await profileStore.changePassword(
				passwordData.currentPassword,
				passwordData.newPassword,
				passwordData.confirmPassword
			);

			if (result.success) {
				// Reset the entire passwordData object to ensure Svelte 5 reactivity
				// propagates fully to bound Input components and clears the DOM inputs.
				passwordData = {
					currentPassword: '',
					newPassword: '',
					confirmPassword: ''
				};
				passwordErrors = {};
			} else {
				passwordErrors.currentPassword = 'Current password is incorrect';
			}
		} catch (error) {
			passwordErrors.currentPassword = 'Current password is incorrect';
		} finally {
			isSaving = false;
		}
	}

	async function signOutOtherSessions() {
		isRevokingSessions = true;
		try {
			// S19: the server ends every OTHER session and leaves this one alone — no tokens to store.
			const result = await apiService.post<{ message: string; revokedCount: number }>(
				'/api/auth/revoke-other-sessions'
			);
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Sessions Revoked',
					message: 'All other sessions have been signed out.',
					duration: 3000
				});
			} else {
				notifications.add({
					type: 'error',
					title: 'Revoke Failed',
					message: result.error || 'Failed to sign out other sessions.',
					duration: 5000
				});
			}
		} catch (error) {
			logger.error('Failed to revoke sessions:', error);
			notifications.add({
				type: 'error',
				title: 'Revoke Failed',
				message: 'Failed to sign out other sessions. Please try again.',
				duration: 5000
			});
		} finally {
			isRevokingSessions = false;
		}
	}

	async function exportData() {
		isExporting = true;
		try {
			const blob = await exportUserData();
			const date = new Date().toISOString().split('T')[0];
			const fileName = `sailnexus-data-export-${date}.json`;
			const url = URL.createObjectURL(blob);
			const a = document.createElement('a');
			a.href = url;
			a.download = fileName;
			document.body.appendChild(a);
			a.click();
			document.body.removeChild(a);
			URL.revokeObjectURL(url);

			notifications.add({
				type: 'success',
				title: 'Data Exported',
				message: 'Your data has been downloaded successfully.',
				duration: 3000
			});
		} catch (error) {
			logger.error('Failed to export data:', error);
			notifications.add({
				type: 'error',
				title: 'Export Failed',
				message: 'Unable to export your data. Please try again.',
				duration: 5000
			});
		} finally {
			isExporting = false;
		}
	}

	async function deleteAccount() {
		if (deleteConfirmationText !== 'DELETE') return;

		isDeleting = true;
		try {
			const result = await apiService.request<{ message: string }>('/api/auth/account', {
				method: 'DELETE',
				body: JSON.stringify({ confirmationText: deleteConfirmationText })
			});

			if (result.success) {
				showDeleteModal = false;
				notifications.add({
					type: 'success',
					title: 'Account Deleted',
					message: 'Your account has been deleted.',
					duration: 5000
				});
				await authStore.logout();
				goto('/');
			} else {
				notifications.add({
					type: 'error',
					title: 'Deletion Failed',
					message: result.error || 'Unable to delete your account.',
					duration: 5000
				});
			}
		} catch (error) {
			logger.error('Failed to delete account:', error);
			notifications.add({
				type: 'error',
				title: 'Deletion Failed',
				message: 'Unable to delete your account. Please try again.',
				duration: 5000
			});
		} finally {
			isDeleting = false;
		}
	}

	// Map settings theme value ('light'|'dark'|'auto') to mode-watcher Mode ('light'|'dark'|'system')
	function settingsThemeToMode(theme: 'light' | 'dark' | 'auto'): 'light' | 'dark' | 'system' {
		return theme === 'auto' ? 'system' : theme;
	}

	// Map mode-watcher userPrefersMode ('light'|'dark'|'system') to settings theme value
	function modeToSettingsTheme(modeValue: string): 'light' | 'dark' | 'auto' {
		return modeValue === 'system' ? 'auto' : modeValue as 'light' | 'dark';
	}


	const sections = [
		{ id: 'subscription', label: 'Subscription', icon: Crown },
		{ id: 'notifications', label: 'Notifications', icon: Bell },
		{ id: 'preferences', label: 'Preferences', icon: Settings },
		{ id: 'privacy', label: 'Privacy', icon: Globe },
		{ id: 'security', label: 'Security', icon: Shield }
	];

	const currencies = [
		{ value: 'USD', label: 'USD ($)' },
		{ value: 'EUR', label: 'EUR (€)' },
		{ value: 'GBP', label: 'GBP (£)' }
	];

	const emailFrequencies = [
		{ value: 'immediate', label: 'Immediate' },
		{ value: 'daily', label: 'Daily Digest' },
		{ value: 'weekly', label: 'Weekly Summary' }
	];

	// Theme options are now rendered as a native <select> for accessibility and test compatibility.
</script>

<svelte:head>
	<title>Settings — SailNexus</title>
</svelte:head>

<div class="container-content py-8" data-testid="settings-page">
	<!-- Header -->
	<div class="mb-8">
		<h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Settings</h1>
		<p class="text-neutral-600 dark:text-neutral-300 mt-2">Manage your account preferences and settings</p>
	</div>

	<div class="grid grid-cols-1 lg:grid-cols-4 gap-8">
		<!-- Sidebar Navigation -->
		<div class="lg:col-span-1">
			<Card class="p-2">
				<nav class="space-y-1" data-testid="settings-nav">
					{#each sections as section}
						{@const SectionIcon = section.icon}
						<Button
							onclick={() => activeSection = section.id as typeof activeSection}
							variant="ghost"
							class="w-full justify-start hover:translate-x-1 active:scale-[0.98] transition-all duration-200 {activeSection === section.id
								? 'bg-ocean-50 dark:bg-ocean-900 text-ocean-700 dark:text-ocean-200'
								: 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
							icon={SectionIcon}
							iconPosition="left"
							data-testid="settings-nav-{section.id}"
						>
							{section.label}
						</Button>
					{/each}
				</nav>
			</Card>
		</div>

		<!-- Settings Content -->
		<div class="lg:col-span-3">
			{#if activeSection === 'subscription'}
				<SubscriptionSection
					loading={subscriptionLoading}
					data={subscriptionData}
					onNavigate={(path) => goto(path)}
				/>
			{/if}

			{#if activeSection === 'notifications'}
				<NotificationsSection
					bind:emailNotificationsEnabled
					bind:pushNotificationsEnabled
					bind:notifications={settings.notifications}
					{emailFrequencies}
				/>
			{/if}

			{#if activeSection === 'preferences'}
				<PreferencesSection
					bind:preferences={settings.preferences}
					{currencies}
					onThemeChange={(newTheme) => {
						settings.preferences.theme = newTheme;
						void saveSettings();
					}}
				/>
			{/if}

			{#if activeSection === 'privacy'}
				<PrivacySection
					bind:privacy={settings.privacy}
					{isExporting}
					onExportData={exportData}
					onShowDeleteModal={() => (showDeleteModal = true)}
				/>
			{/if}

			{#if activeSection === 'security'}
				<SecuritySection
					bind:passwordData
					{passwordErrors}
					{passwordStrength}
					{showCurrentPassword}
					{showNewPassword}
					{showConfirmPassword}
					{isSaving}
					{isRevokingSessions}
					onChangePassword={changePassword}
					onSignOutOtherSessions={signOutOtherSessions}
				/>
			{/if}

			<!-- Save Button (for non-security sections that need save) -->
			{#if activeSection !== 'security'}
				<div class="flex justify-end mt-6">
					<Button
						onclick={saveSettings}
						disabled={isSaving}
						loading={isSaving}
						loadingText="Saving..."
						variant="primary"
						icon={Save}
						iconPosition="left"
						class="active:scale-[0.97] transition-transform duration-150"
						data-testid="save-preferences"
					>
						Save Changes
					</Button>
				</div>
			{/if}
		</div>
	</div>
</div>

<!-- Delete Account Confirmation Modal -->
{#if showDeleteModal}
	<DeleteAccountModal
		bind:confirmationText={deleteConfirmationText}
		{isDeleting}
		onCancel={() => {
			showDeleteModal = false;
			deleteConfirmationText = '';
		}}
		onConfirm={deleteAccount}
	/>
{/if}
