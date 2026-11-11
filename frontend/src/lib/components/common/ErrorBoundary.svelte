<script lang="ts">
	import { onMount } from 'svelte';
	import type { Snippet } from 'svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { AlertTriangle, RefreshCw, Home, Copy } from '@lucide/svelte';
	import { logger } from '$lib/utils/logger';

	interface Props {
		fallback?: boolean;
		showDetails?: boolean;
		onError?: (error: Error) => void;
		children?: Snippet;
	}

	let { fallback = true, showDetails = false, onError, children }: Props = $props();
	let error = $state<Error | null>(null);
	let errorDetails = $state<string>('');
	let hasError = $state(false);

	onMount(() => {
		// Global error handler for unhandled promise rejections
		const handleUnhandledRejection = (event: PromiseRejectionEvent) => {
			const err = event.reason instanceof Error
				? event.reason
				: new Error(String(event.reason));

			handleError(err);
			event.preventDefault();
		};

		// Global error handler for JavaScript errors
		const handleGlobalError = (event: ErrorEvent) => {
			handleError(event.error as Error);
		};

		window.addEventListener('unhandledrejection', handleUnhandledRejection);
		window.addEventListener('error', handleGlobalError);

		return () => {
			window.removeEventListener('unhandledrejection', handleUnhandledRejection);
			window.removeEventListener('error', handleGlobalError);
		};
	});

	function handleError(err: Error) {
		error = err;
		hasError = true;
		errorDetails = err.stack || err.message;

		// Call custom error handler if provided
		onError?.(err);

		// Show notification for non-critical errors
		if (!fallback) {
			notifications.add({
				type: 'error',
				title: 'Something went wrong',
				message: err.message || 'An unexpected error occurred',
				duration: 5000
			});
		}
	}

	function handleReload() {
		window.location.reload();
	}

	function handleGoHome() {
		window.location.href = '/';
	}

	function handleClearError() {
		error = null;
		hasError = false;
		errorDetails = '';
	}

	async function handleCopyError() {
		const info = [
			`Error: ${error?.message || 'Unknown error'}`,
			`URL: ${window.location.href}`,
			`Time: ${new Date().toISOString()}`,
			errorDetails ? `\nStack:\n${errorDetails}` : ''
		].filter(Boolean).join('\n');

		try {
			await navigator.clipboard.writeText(info);
			notifications.add({
				type: 'success',
				title: 'Copied',
				message: 'Error details copied to clipboard',
				duration: 3000
			});
		} catch (err) {
			logger.warn('clipboard.writeText failed in ErrorBoundary', { error: String(err) });
			notifications.add({
				type: 'error',
				title: 'Copy Failed',
				message: 'Could not copy to clipboard',
				duration: 3000
			});
		}
	}
</script>

{#if hasError && fallback}
	<!-- Full Page Error Fallback -->
	<div class="min-h-screen bg-background flex flex-col justify-center py-12 sm:px-6 lg:px-8">
		<div class="mt-8 sm:mx-auto sm:w-full sm:max-w-md">
			<div class="bg-card py-8 px-4 shadow sm:rounded-lg sm:px-10">
				<div class="text-center">
					<!-- Error Icon -->
					<div class="mx-auto flex items-center justify-center h-16 w-16 rounded-full bg-red-100 mb-6">
						<AlertTriangle class="h-8 w-8 text-red-600" />
					</div>

					<!-- Error Title -->
					<h2 class="text-xl font-semibold text-foreground mb-2">
						Oops! Something went wrong
					</h2>

					<!-- Error Message -->
					<p class="text-muted-foreground mb-6">
						{error?.message || 'An unexpected error occurred. Please try refreshing the page.'}
					</p>

					<!-- Error Details (collapsible) -->
					{#if showDetails && errorDetails}
						<details class="text-left mb-6">
							<summary class="cursor-pointer text-sm text-muted-foreground hover:text-foreground mb-2">
								View technical details
							</summary>
							<pre class="text-xs bg-muted p-3 rounded overflow-auto max-h-32 text-foreground">
								{errorDetails}
							</pre>
						</details>
					{/if}

					<!-- Action Buttons -->
					<div class="space-y-3">
						<button type="button"
							onclick={handleReload}
							class="w-full flex justify-center items-center py-2 px-4 border border-transparent rounded-md shadow-sm text-sm font-medium text-white bg-ocean-600 hover:bg-ocean-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 transition-colors"
						>
							<RefreshCw class="w-4 h-4 mr-2" />
							Refresh Page
						</button>

						<button type="button"
							onclick={handleGoHome}
							class="w-full flex justify-center items-center py-2 px-4 border border-border rounded-md shadow-sm text-sm font-medium text-foreground bg-card hover:bg-muted focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 transition-colors"
						>
							<Home class="w-4 h-4 mr-2" />
							Go to Homepage
						</button>

						<button type="button"
							onclick={handleCopyError}
							class="w-full flex justify-center items-center py-2 px-4 border border-border rounded-md shadow-sm text-sm font-medium text-muted-foreground bg-card hover:bg-muted focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-ring transition-colors"
						>
							<Copy class="w-4 h-4 mr-2" />
							Copy Error Details
						</button>
					</div>

					<!-- Clear Error (for development) -->
					{#if import.meta.env.DEV}
						<button type="button"
							onclick={handleClearError}
							class="mt-4 text-xs text-muted-foreground hover:text-foreground underline"
						>
							Clear Error (Dev)
						</button>
					{/if}
				</div>
			</div>
		</div>
	</div>
{:else}
	<!-- Render children if no error -->
	{#if children}
		{@render children()}
	{/if}
{/if}
