// /login — prerendered so the login form ships as real HTML (form fields,
// labels, OAuth button copy, "Forgot password?" link) instead of a JS
// shell. Form submission and auth state live in the client-side bundle.
export const prerender = true;
