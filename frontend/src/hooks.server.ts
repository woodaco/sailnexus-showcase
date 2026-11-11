import type { Handle } from '@sveltejs/kit';

export const handle: Handle = async ({ event, resolve }) => {
  // ApiService is browser-only and handles fetch internally
  // No server-side API calls should happen from apiService
  const response = await resolve(event);
  return response;
};
