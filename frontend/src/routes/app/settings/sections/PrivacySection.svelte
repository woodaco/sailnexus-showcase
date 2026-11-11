<script lang="ts">
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Toggle from '$lib/components/ui/Toggle.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { Download, Trash2 } from '@lucide/svelte';

	type PrivacySettings = {
		showProfile: boolean;
		shareSearchHistory: boolean;
		allowAnalytics: boolean;
		marketingEmails: boolean;
	};

	type Props = {
		privacy: PrivacySettings;
		isExporting: boolean;
		onExportData: () => void;
		onShowDeleteModal: () => void;
	};

	let { privacy = $bindable(), isExporting, onExportData, onShowDeleteModal }: Props = $props();
</script>

<div data-testid="privacy-section">
	<Card>
		<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Privacy Settings</h2>

		<div class="space-y-6">
			<div class="space-y-4" data-testid="privacy-toggles">
				<Toggle
					label="Public Profile"
					description="Allow other users to view your profile"
					bind:checked={privacy.showProfile}
					data-testid="toggle-public-profile"
				/>

				<Toggle
					label="Share Search History"
					description="Help improve recommendations by sharing anonymous search data"
					bind:checked={privacy.shareSearchHistory}
					data-testid="toggle-share-history"
				/>

				<Toggle
					label="Analytics"
					description="Help us improve by sharing usage analytics"
					bind:checked={privacy.allowAnalytics}
					data-testid="toggle-analytics"
				/>

				<Toggle
					label="Marketing Emails"
					description="Receive promotional offers and partner deals"
					bind:checked={privacy.marketingEmails}
					data-testid="toggle-marketing"
				/>
			</div>

			<div class="pt-6 border-t border-border dark:border-neutral-800">
				<h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-4">Data Management</h3>

				<div class="space-y-4">
					<div class="flex items-center space-x-3">
						<Button
							onclick={onExportData}
							variant="link"
							class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300"
							disabled={isExporting}
							data-testid="export-data-button"
						>
							{#if isExporting}
								<span class="flex items-center" data-testid="export-data-loading">
									<LoadingSpinner size="sm" class="mr-2" />
									Exporting...
								</span>
							{:else}
								<span class="flex items-center">
									<Download class="w-4 h-4 mr-2" />
									Download My Data
								</span>
							{/if}
						</Button>
					</div>

					<div>
						<Button
							onclick={onShowDeleteModal}
							variant="link"
							class="text-red-600 hover:text-red-700 dark:hover:text-red-300 hover:bg-red-50 dark:hover:bg-red-950/30 active:scale-[0.97] transition-all duration-200"
							data-testid="delete-account-button"
						>
							<span class="flex items-center">
								<Trash2 class="w-4 h-4 mr-2" />
								Delete My Account
							</span>
						</Button>
						<p class="text-sm text-neutral-500 dark:text-neutral-400 mt-1">This action cannot be undone</p>
					</div>
				</div>
			</div>
		</div>
	</Card>
</div>
