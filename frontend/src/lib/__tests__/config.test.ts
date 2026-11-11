/**
 * Tests for the application configuration module.
 *
 * config.ts reads from import.meta.env at module-load time, so we use
 * vi.resetModules() + dynamic import to get fresh evaluations with
 * different env values.
 */

function freshImport(): Promise<typeof import('../config')> {
	vi.resetModules();
	return import('../config');
}

// DEFAULT VALUES (no env vars set)
describe('config default values', () => {
	let config: (typeof import('../config'))['config'];

	beforeAll(async () => {
		// Clear all VITE_ env vars so we get defaults
		delete import.meta.env.VITE_PUBLIC_API_URL;
		delete import.meta.env.VITE_IMAGE_SERVICE_URL;
		delete import.meta.env.VITE_LLM_BASE_URL;
		delete import.meta.env.VITE_LOCAL_LLM_BASE_URL;
		delete import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY;
		const mod = await freshImport();
		config = mod.config;
	});

	it('apiUrl defaults to empty string', () => {
		expect(config.apiUrl).toBe('');
	});

	it('imageServiceUrl defaults to empty string', () => {
		expect(config.imageServiceUrl).toBe('');
	});

	it('llmBaseUrl defaults to http://localhost:11434', () => {
		// The default switched to the Ollama port (11434) — localhost:1234
		// was the LM Studio default from an earlier iteration.
		expect(config.llmBaseUrl).toBe('http://localhost:11434');
	});

	it('stripePublishableKey defaults to empty string', () => {
		expect(config.stripePublishableKey).toBe('');
	});

	it('isDev reflects import.meta.env.DEV', () => {
		expect(config.isDev).toBe(import.meta.env.DEV);
	});

	it('isProd reflects import.meta.env.PROD', () => {
		expect(config.isProd).toBe(import.meta.env.PROD);
	});

	it('mode reflects import.meta.env.MODE', () => {
		expect(config.mode).toBe(import.meta.env.MODE);
	});
});

// CUSTOM ENV VALUES
describe('config with custom env values', () => {
	afterAll(() => {
		// Clean up custom env vars
		delete import.meta.env.VITE_PUBLIC_API_URL;
		delete import.meta.env.VITE_IMAGE_SERVICE_URL;
		delete import.meta.env.VITE_LLM_BASE_URL;
		delete import.meta.env.VITE_LOCAL_LLM_BASE_URL;
		delete import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY;
	});

	it('apiUrl uses VITE_PUBLIC_API_URL when set', async () => {
		import.meta.env.VITE_PUBLIC_API_URL = 'https://api.example.com';
		const mod = await freshImport();
		expect(mod.config.apiUrl).toBe('https://api.example.com');
		delete import.meta.env.VITE_PUBLIC_API_URL;
	});

	it('imageServiceUrl uses VITE_IMAGE_SERVICE_URL when set', async () => {
		import.meta.env.VITE_IMAGE_SERVICE_URL = 'https://images.example.com';
		const mod = await freshImport();
		expect(mod.config.imageServiceUrl).toBe('https://images.example.com');
		delete import.meta.env.VITE_IMAGE_SERVICE_URL;
	});

	it('llmBaseUrl prefers VITE_LLM_BASE_URL over VITE_LOCAL_LLM_BASE_URL', async () => {
		import.meta.env.VITE_LLM_BASE_URL = 'http://llm:8080';
		import.meta.env.VITE_LOCAL_LLM_BASE_URL = 'http://localhost:9999';
		const mod = await freshImport();
		expect(mod.config.llmBaseUrl).toBe('http://llm:8080');
		delete import.meta.env.VITE_LLM_BASE_URL;
		delete import.meta.env.VITE_LOCAL_LLM_BASE_URL;
	});

	it('llmBaseUrl falls back to VITE_LOCAL_LLM_BASE_URL when VITE_LLM_BASE_URL is not set', async () => {
		delete import.meta.env.VITE_LLM_BASE_URL;
		import.meta.env.VITE_LOCAL_LLM_BASE_URL = 'http://localhost:9999';
		const mod = await freshImport();
		expect(mod.config.llmBaseUrl).toBe('http://localhost:9999');
		delete import.meta.env.VITE_LOCAL_LLM_BASE_URL;
	});

	it('stripePublishableKey uses VITE_STRIPE_PUBLISHABLE_KEY when set', async () => {
		import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY = 'pk_test_abc123';
		const mod = await freshImport();
		expect(mod.config.stripePublishableKey).toBe('pk_test_abc123');
		delete import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY;
	});
});
