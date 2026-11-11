// Single source of truth for all configuration
// These values are baked in at BUILD TIME via Vite's import.meta.env
// For production, set VITE_PUBLIC_API_URL and VITE_IMAGE_SERVICE_URL as Docker build args
export const config = {
  // API Configuration
  // In production, use empty string for same-origin API calls (relative URLs)
  // This is the most secure approach as it avoids CORS and hardcoded domains
  apiUrl: (() => {
    const url = import.meta.env.VITE_PUBLIC_API_URL;

    // If explicitly set (via build args), use it
    if (url) {
      return url;
    }

    // In production, default to same-origin (empty string = relative URLs)
    if (import.meta.env.PROD) {
      return '';
    }

    // In development, use relative URLs (no warning needed)
    return '';
  })(),

  // Image Service Configuration
  // Defaults to empty string for same-origin API calls (relative URLs)
  // The imageService.ts uses this as the base URL for API calls to /api/images/*
  imageServiceUrl: (() => {
    const url = import.meta.env.VITE_IMAGE_SERVICE_URL;

    // If explicitly set (via build args), use it
    if (url) {
      return url;
    }

    // Default to empty string for same-origin API calls
    // This ensures API calls go to /api/images/... not /images/api/images/...
    return '';
  })(),

  // LLM Service Configuration (internal service, not exposed to frontend)
  llmBaseUrl: import.meta.env.VITE_LLM_BASE_URL || import.meta.env.VITE_LOCAL_LLM_BASE_URL || 'http://localhost:11434',

  // Stripe Configuration
  // IMPORTANT: This is the PUBLISHABLE key, which is safe to expose in frontend code.
  // Never put the secret key in frontend code.
  stripePublishableKey: import.meta.env.VITE_STRIPE_PUBLISHABLE_KEY || '',

  // Development flags
  isDev: import.meta.env.DEV,
  isProd: import.meta.env.PROD,

  // Build info
  mode: import.meta.env.MODE
};

