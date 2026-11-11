<script lang="ts">
	import { onMount } from 'svelte';

	let { value = '', error = null, readonly = false, height = '200px', onchange }: {
		value?: string;
		error?: string | null;
		readonly?: boolean;
		height?: string;
		onchange?: (value: string) => void;
	} = $props();

	// svelte-ignore state_referenced_locally
	let formattedValue = $state(value);
	let lineNumbers = $state<number[]>([]);

	let isValid = $derived.by(() => {
		try {
			if (formattedValue) {
				JSON.parse(formattedValue);
				return true;
			} else {
				return true; // Empty is valid
			}
		} catch {
			return false;
		}
	});

	function notifyChange(value: string) {
		onchange?.(value);
	}

	onMount(() => {
		if (value) {
			try {
				formattedValue = JSON.stringify(JSON.parse(value), null, 2);
				notifyChange(formattedValue);
			} catch {
				formattedValue = value;
			}
		}
		updateLineNumbers();
	});

	  $effect(() => {
    updateLineNumbers();
  });

  function updateLineNumbers() {
		const lines = (formattedValue || '').split('\n');
		lineNumbers = lines.map((_, i) => i + 1);
	}

	function handleInput(event: Event) {
		formattedValue = (event.target as HTMLTextAreaElement).value;
		notifyChange(formattedValue);
		updateLineNumbers();
	}

	function formatJson() {
		try {
			const parsed = JSON.parse(formattedValue);
			formattedValue = JSON.stringify(parsed, null, 2);
			notifyChange(formattedValue);
			updateLineNumbers();
		} catch (e) {
			// Invalid JSON, don't format
		}
	}

	function minifyJson() {
		try {
			const parsed = JSON.parse(formattedValue);
			formattedValue = JSON.stringify(parsed);
			notifyChange(formattedValue);
			updateLineNumbers();
		} catch (e) {
			// Invalid JSON, don't minify
		}
	}

	function insertTemplate(template: Record<string, unknown>) {
		formattedValue = JSON.stringify(template, null, 2);
		notifyChange(formattedValue);
		updateLineNumbers();
	}

	const templates = {
		basic: {
			maxPages: 10,
			delayBetweenRequests: 2000,
			userAgent: "SailNexus/1.0",
			timeout: 30000
		},
		advanced: {
			maxPages: 10,
			delayBetweenRequests: 2000,
			userAgent: "SailNexus/1.0",
			timeout: 30000,
			retryAttempts: 3,
			retryDelay: 5000,
			selectors: {
				listingContainer: ".boat-listing",
				titleSelector: ".boat-title",
				priceSelector: ".boat-price",
				locationSelector: ".boat-location",
				imageSelector: ".boat-image img",
				descriptionSelector: ".boat-description"
			},
			filters: {
				minPrice: 5000,
				maxPrice: 1000000,
				minLength: 20,
				maxLength: 100,
				excludeKeywords: ["damaged", "parts only", "salvage"]
			},
			headers: {
				"Accept": "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8",
				"Accept-Language": "en-US,en;q=0.5",
				"Accept-Encoding": "gzip, deflate",
				"Connection": "keep-alive"
			}
		},
		yachtworld: {
			maxPages: 15,
			delayBetweenRequests: 2000,
			userAgent: "SailNexus/1.0",
			timeout: 30000,
			selectors: {
				listingContainer: ".search-result",
				titleSelector: ".boat-title a",
				priceSelector: ".boat-price .price-display",
				locationSelector: ".boat-location",
				imageSelector: ".boat-image img",
				linkSelector: ".boat-title a",
				specSelector: ".boat-specs .spec-item"
			},
			filters: {
				minPrice: 10000,
				maxPrice: 2000000,
				minLength: 25,
				maxLength: 120,
				categories: ["Sail"],
				excludeWords: ["project", "restore"]
			},
			pagination: {
				nextButtonSelector: ".pagination .next",
				pageParamName: "page",
				maxConsecutiveEmptyPages: 3
			}
		}
	};
</script>

<div class="space-y-3">
	<!-- Toolbar -->
	<div class="flex items-center justify-between">
		<div class="flex items-center space-x-2">
			<span class="text-sm font-medium text-foreground">JSON Configuration</span>
			<span class="inline-flex items-center px-2 py-0.5 rounded text-xs font-medium {isValid && !error ? 'bg-green-100 dark:bg-green-900/30 text-green-800 dark:text-green-400' : 'bg-destructive/10 text-destructive'}">
				{isValid && !error ? 'Valid' : 'Invalid'}
			</span>
		</div>
		
		{#if !readonly}
			<div class="flex items-center space-x-2">
				<!-- Templates -->
				<div class="relative">
					<select
						aria-label="Insert configuration template"
						class="text-xs border bg-background text-foreground rounded px-2 py-1"
						onchange={(e) => {
							if ((e.target as HTMLSelectElement).value && templates[(e.target as HTMLSelectElement).value as keyof typeof templates]) {
								insertTemplate(templates[(e.target as HTMLSelectElement).value as keyof typeof templates]);
								(e.target as HTMLSelectElement).value = '';
							}
						}}
					>
						<option value="">Templates...</option>
						<option value="basic">Basic</option>
						<option value="advanced">Advanced</option>
						<option value="yachtworld">YachtWorld</option>
					</select>
				</div>
				
				<!-- Format/Minify -->
				<button
					type="button"
					onclick={formatJson}
					disabled={!isValid}
					class="text-xs px-2 py-1 border bg-background text-foreground rounded hover:bg-muted disabled:opacity-50 disabled:cursor-not-allowed"
				>
					Format
				</button>
				<button
					type="button"
					onclick={minifyJson}
					disabled={!isValid}
					class="text-xs px-2 py-1 border bg-background text-foreground rounded hover:bg-muted disabled:opacity-50 disabled:cursor-not-allowed"
				>
					Minify
				</button>
			</div>
		{/if}
	</div>

	<!-- Editor -->
	<div class="relative border rounded-lg overflow-hidden {error ? 'border-destructive' : isValid ? 'border-green-500/30 dark:border-green-500/20' : 'border-destructive/50'}">
		<div class="flex">
			<!-- Line Numbers -->
			<div class="bg-muted border-r p-2 text-xs text-muted-foreground font-mono select-none" style="min-width: 3rem;">
				{#each lineNumbers as lineNum}
					<div class="text-right leading-5">{lineNum}</div>
				{/each}
			</div>
			
			<!-- Text Area -->
			<div class="flex-1">
				<textarea
					bind:value={formattedValue}
					oninput={handleInput}
					{readonly}
					class="w-full p-2 border-0 font-mono text-sm resize-none focus:ring-0 focus:outline-none {readonly ? 'bg-muted text-muted-foreground' : 'bg-background text-foreground'}"
					style="height: {height}; min-height: {height};"
					spellcheck="false"
					placeholder={readonly ? '' : 'Enter JSON configuration...'}
				></textarea>
			</div>
		</div>
	</div>

	<!-- Error Display -->
	{#if error}
		<div class="bg-destructive/10 border border-destructive/20 rounded p-3">
			<div class="flex items-start">
				<svg class="w-4 h-4 text-destructive mt-0.5 flex-shrink-0" fill="currentColor" viewBox="0 0 20 20">
					<path fill-rule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zM8.707 7.293a1 1 0 00-1.414 1.414L8.586 10l-1.293 1.293a1 1 0 101.414 1.414L10 11.414l1.293 1.293a1 1 0 001.414-1.414L11.414 10l1.293-1.293a1 1 0 00-1.414-1.414L10 8.586 8.707 7.293z" clip-rule="evenodd" />
				</svg>
				<p class="ml-2 text-sm text-destructive">{error}</p>
			</div>
		</div>
	{:else if !isValid}
		<div class="bg-destructive/10 border border-destructive/20 rounded p-3">
			<div class="flex items-start">
				<svg class="w-4 h-4 text-destructive mt-0.5 flex-shrink-0" fill="currentColor" viewBox="0 0 20 20">
					<path fill-rule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zM8.707 7.293a1 1 0 00-1.414 1.414L8.586 10l-1.293 1.293a1 1 0 101.414 1.414L10 11.414l1.293 1.293a1 1 0 001.414-1.414L11.414 10l1.293-1.293a1 1 0 00-1.414-1.414L10 8.586 8.707 7.293z" clip-rule="evenodd" />
				</svg>
				<p class="ml-2 text-sm text-destructive">Invalid JSON syntax</p>
			</div>
		</div>
	{/if}

	<!-- Documentation -->
	{#if !readonly}
		<div class="bg-primary/10 border border-primary/20 rounded p-3">
			<div class="flex items-start">
				<svg class="w-4 h-4 text-primary mt-0.5 flex-shrink-0" fill="currentColor" viewBox="0 0 20 20">
					<path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd" />
				</svg>
				<div class="ml-2 text-sm text-primary">
					<p class="font-medium mb-1">Configuration Options:</p>
					<ul class="text-xs space-y-1 text-primary/80">
						<li>• <code>maxPages</code>: Maximum pages to scrape</li>
						<li>• <code>delayBetweenRequests</code>: Delay in milliseconds between requests</li>
						<li>• <code>selectors</code>: CSS selectors for extracting data</li>
						<li>• <code>filters</code>: Criteria for filtering scraped data</li>
						<li>• <code>headers</code>: Custom HTTP headers to send</li>
						<li>• <code>pagination</code>: Pagination configuration</li>
					</ul>
				</div>
			</div>
		</div>
	{/if}
</div>

<style>
	textarea {
		font-family: 'Fira Code', 'Monaco', 'Consolas', 'Ubuntu Mono', monospace;
		tab-size: 2;
	}
	
	textarea:focus {
		box-shadow: none !important;
	}
</style>
