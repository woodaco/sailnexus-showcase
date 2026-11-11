/**
 * Dev-aware logging utility with structured logging support.
 * Wraps console methods so they only emit output when running in development mode (import.meta.env.DEV).
 * console.error is always kept in production for critical errors.
 *
 * Features:
 * - Development-only debug/info/log/warn output
 * - Production-safe error logging
 * - Structured logging with context
 * - Component-scoped loggers
 */

const noop = (..._args: unknown[]) => {};

const isDev = import.meta.env.DEV;

type LogContext = Record<string, unknown>;

/**
 * Format a log message with optional context
 */
function formatMessage(message: string, context?: LogContext): string {
	if (!context || Object.keys(context).length === 0) {
		return message;
	}
	return `${message} ${JSON.stringify(context)}`;
}

/**
 * Create a timestamp for log entries
 */
function getTimestamp(): string {
	return new Date().toISOString();
}

/**
 * Core logger with structured logging support
 */
export const logger = {
	/** Debug level - development only */
	debug: isDev
		? (message: string, context?: LogContext) =>
				console.debug(`[${getTimestamp()}] DEBUG:`, formatMessage(message, context))
		: noop,

	/** Info level - development only */
	info: isDev
		? (message: string, context?: LogContext) =>
				console.info(`[${getTimestamp()}] INFO:`, formatMessage(message, context))
		: noop,

	/** Log level - development only */
	log: isDev
		? (message: string, context?: LogContext) =>
				console.log(`[${getTimestamp()}] LOG:`, formatMessage(message, context))
		: noop,

	/** Warning level - development only */
	warn: isDev
		? (message: string, context?: LogContext) =>
				console.warn(`[${getTimestamp()}] WARN:`, formatMessage(message, context))
		: noop,

	/** Error level - always active in production for genuine runtime errors */
	error: (message: string, error?: Error | unknown, context?: LogContext) => {
		const errorContext: LogContext = { ...context };
		if (error instanceof Error) {
			errorContext.errorName = error.name;
			errorContext.errorMessage = error.message;
			if (isDev && error.stack) {
				errorContext.stack = error.stack;
			}
		} else if (error !== undefined) {
			errorContext.error = String(error);
		}
		console.error(`[${getTimestamp()}] ERROR:`, formatMessage(message, errorContext));
	},

	/**
	 * Create a scoped logger with a component/module prefix
	 * Usage: const log = logger.scoped('MyComponent');
	 */
	scoped: (scope: string) => ({
		debug: isDev
			? (message: string, context?: LogContext) =>
					console.debug(`[${getTimestamp()}] DEBUG [${scope}]:`, formatMessage(message, context))
			: noop,
		info: isDev
			? (message: string, context?: LogContext) =>
					console.info(`[${getTimestamp()}] INFO [${scope}]:`, formatMessage(message, context))
			: noop,
		log: isDev
			? (message: string, context?: LogContext) =>
					console.log(`[${getTimestamp()}] LOG [${scope}]:`, formatMessage(message, context))
			: noop,
		warn: isDev
			? (message: string, context?: LogContext) =>
					console.warn(`[${getTimestamp()}] WARN [${scope}]:`, formatMessage(message, context))
			: noop,
		error: (message: string, error?: Error | unknown, context?: LogContext) => {
			const errorContext: LogContext = { ...context };
			if (error instanceof Error) {
				errorContext.errorName = error.name;
				errorContext.errorMessage = error.message;
				if (isDev && error.stack) {
					errorContext.stack = error.stack;
				}
			} else if (error !== undefined) {
				errorContext.error = String(error);
			}
			console.error(
				`[${getTimestamp()}] ERROR [${scope}]:`,
				formatMessage(message, errorContext)
			);
		}
	}),

	/**
	 * Log API request/response for debugging
	 */
	api: isDev
		? (method: string, url: string, status?: number, durationMs?: number, context?: LogContext) => {
				const apiContext: LogContext = {
					method,
					url,
					...context
				};
				if (status !== undefined) apiContext.status = status;
				if (durationMs !== undefined) apiContext.durationMs = Math.round(durationMs);

				const level = status && status >= 400 ? 'warn' : 'debug';
				const message = `API ${method} ${url}${status ? ` -> ${status}` : ''}${durationMs ? ` (${Math.round(durationMs)}ms)` : ''}`;

				if (level === 'warn') {
					console.warn(`[${getTimestamp()}] API:`, formatMessage(message, apiContext));
				} else {
					console.debug(`[${getTimestamp()}] API:`, formatMessage(message, apiContext));
				}
			}
		: noop
} as const;

export default logger;
