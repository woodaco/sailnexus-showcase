// /reset-password — prerendered so the password-reset form ships as real
// HTML. The reset token is read from the URL query string on the client
// after hydration, so the prerendered output is the same for everyone.
export const prerender = true;
