// /mfa — prerendered so the MFA challenge form ships as real HTML
// (heading, code input, "remember this device" copy, support link).
// Session restoration, validation, and navigation all run on the client
// after hydration — onMount only fires in the browser, never during
// prerender.
export const prerender = true;
