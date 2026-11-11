/**
 * Tests for the dev-aware logging utility.
 *
 * Because logger.ts captures `import.meta.env.DEV` at module-load time into a
 * top-level `const isDev`, we need to set the env variable *before* importing
 * the module for each mode. We use `vi.hoisted` + dynamic `import()` with
 * `vi.resetModules()` to get fresh module evaluations under different env values.
 */

function freshImport(): Promise<typeof import('../../utils/logger')> {
	vi.resetModules();
	return import('../../utils/logger');
}

// DEV MODE
describe('logger (DEV mode)', () => {
	let logger: (typeof import('../../utils/logger'))['logger'];

	beforeAll(async () => {
		import.meta.env.DEV = true;
		import.meta.env.PROD = false;
		const mod = await freshImport();
		logger = mod.logger;
	});

	afterAll(() => {
		vi.unstubAllEnvs();
	});

	it('debug() calls console.debug in dev mode', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		logger.debug('test debug');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('DEBUG:');
		expect(spy.mock.calls[0][1]).toContain('test debug');
	});

	it('info() calls console.info in dev mode', () => {
		const spy = vi.spyOn(console, 'info').mockImplementation(() => {});
		logger.info('test info');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('INFO:');
		expect(spy.mock.calls[0][1]).toContain('test info');
	});

	it('log() calls console.log in dev mode', () => {
		const spy = vi.spyOn(console, 'log').mockImplementation(() => {});
		logger.log('test log');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('LOG:');
		expect(spy.mock.calls[0][1]).toContain('test log');
	});

	it('warn() calls console.warn in dev mode', () => {
		const spy = vi.spyOn(console, 'warn').mockImplementation(() => {});
		logger.warn('test warn');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('WARN:');
		expect(spy.mock.calls[0][1]).toContain('test warn');
	});

	it('error() calls console.error in dev mode', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		logger.error('test error');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('ERROR:');
		expect(spy.mock.calls[0][1]).toContain('test error');
	});

	it('error() includes Error details in context', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		const err = new TypeError('bad type');
		logger.error('something failed', err);
		expect(spy).toHaveBeenCalledTimes(1);
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).toContain('bad type');
		expect(formattedMessage).toContain('TypeError');
	});

	it('error() includes non-Error values as string', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		logger.error('something failed', 'raw string error');
		expect(spy).toHaveBeenCalledTimes(1);
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).toContain('raw string error');
	});

	it('error() includes stack trace in dev mode', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		const err = new Error('with stack');
		logger.error('stack test', err);
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).toContain('stack');
	});

	it('debug() formats context object as JSON', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		logger.debug('ctx test', { userId: 42 });
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).toContain('"userId":42');
	});

	it('log() omits context when empty object is passed', () => {
		const spy = vi.spyOn(console, 'log').mockImplementation(() => {});
		logger.log('no ctx', {});
		const formattedMessage = spy.mock.calls[0][1] as string;
		// Should just be the message, no JSON appended
		expect(formattedMessage).toBe('no ctx');
	});
});

// PROD MODE
describe('logger (PROD mode)', () => {
	let logger: (typeof import('../../utils/logger'))['logger'];

	beforeAll(async () => {
		import.meta.env.DEV = false;
		import.meta.env.PROD = true;
		const mod = await freshImport();
		logger = mod.logger;
	});

	afterAll(() => {
		vi.unstubAllEnvs();
	});

	it('debug() is suppressed in prod mode', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		logger.debug('should not appear');
		expect(spy).not.toHaveBeenCalled();
	});

	it('info() is suppressed in prod mode', () => {
		const spy = vi.spyOn(console, 'info').mockImplementation(() => {});
		logger.info('should not appear');
		expect(spy).not.toHaveBeenCalled();
	});

	it('log() is suppressed in prod mode', () => {
		const spy = vi.spyOn(console, 'log').mockImplementation(() => {});
		logger.log('should not appear');
		expect(spy).not.toHaveBeenCalled();
	});

	it('warn() is suppressed in prod mode', () => {
		const spy = vi.spyOn(console, 'warn').mockImplementation(() => {});
		logger.warn('should not appear');
		expect(spy).not.toHaveBeenCalled();
	});

	it('error() still calls console.error in prod mode', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		logger.error('critical failure');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][1]).toContain('critical failure');
	});

	it('error() omits stack trace in prod mode', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		const err = new Error('prod error');
		logger.error('prod test', err);
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).not.toContain('stack');
	});
});

// SCOPED LOGGER
describe('logger.scoped()', () => {
	let logger: (typeof import('../../utils/logger'))['logger'];

	beforeAll(async () => {
		import.meta.env.DEV = true;
		import.meta.env.PROD = false;
		const mod = await freshImport();
		logger = mod.logger;
	});

	afterAll(() => {
		vi.unstubAllEnvs();
	});

	it('scoped debug() includes the scope in the prefix', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		const log = logger.scoped('MyComponent');
		log.debug('scoped debug');
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][0]).toContain('[MyComponent]');
	});

	it('scoped info() includes the scope in the prefix', () => {
		const spy = vi.spyOn(console, 'info').mockImplementation(() => {});
		const log = logger.scoped('AuthService');
		log.info('scoped info');
		expect(spy.mock.calls[0][0]).toContain('[AuthService]');
	});

	it('scoped log() includes the scope in the prefix', () => {
		const spy = vi.spyOn(console, 'log').mockImplementation(() => {});
		const log = logger.scoped('Store');
		log.log('scoped log');
		expect(spy.mock.calls[0][0]).toContain('[Store]');
	});

	it('scoped warn() includes the scope in the prefix', () => {
		const spy = vi.spyOn(console, 'warn').mockImplementation(() => {});
		const log = logger.scoped('Router');
		log.warn('scoped warn');
		expect(spy.mock.calls[0][0]).toContain('[Router]');
	});

	it('scoped error() includes the scope in the prefix', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		const log = logger.scoped('DB');
		log.error('scoped error');
		expect(spy.mock.calls[0][0]).toContain('[DB]');
	});

	it('scoped error() enriches Error details', () => {
		const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
		const log = logger.scoped('Network');
		const err = new Error('timeout');
		log.error('request failed', err, { endpoint: '/api' });
		const formattedMessage = spy.mock.calls[0][1] as string;
		expect(formattedMessage).toContain('timeout');
		expect(formattedMessage).toContain('/api');
	});
});

// API LOGGER
describe('logger.api()', () => {
	let logger: (typeof import('../../utils/logger'))['logger'];

	beforeAll(async () => {
		import.meta.env.DEV = true;
		import.meta.env.PROD = false;
		const mod = await freshImport();
		logger = mod.logger;
	});

	afterAll(() => {
		vi.unstubAllEnvs();
	});

	it('logs API calls with method and url using console.debug for success status', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		logger.api('GET', '/api/boats', 200);
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][1]).toContain('GET');
		expect(spy.mock.calls[0][1]).toContain('/api/boats');
		expect(spy.mock.calls[0][1]).toContain('200');
	});

	it('logs API calls with warn level for error status codes (>= 400)', () => {
		const spy = vi.spyOn(console, 'warn').mockImplementation(() => {});
		logger.api('POST', '/api/auth/login', 401);
		expect(spy).toHaveBeenCalledTimes(1);
		expect(spy.mock.calls[0][1]).toContain('401');
	});

	it('includes duration when provided', () => {
		const spy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		logger.api('GET', '/api/boats', 200, 150.7);
		expect(spy.mock.calls[0][1]).toContain('151');
	});

	it('is suppressed in prod mode', async () => {
		import.meta.env.DEV = false;
		import.meta.env.PROD = true;
		const mod = await freshImport();
		const prodLogger = mod.logger;

		const debugSpy = vi.spyOn(console, 'debug').mockImplementation(() => {});
		const warnSpy = vi.spyOn(console, 'warn').mockImplementation(() => {});
		prodLogger.api('GET', '/api/boats', 200);
		prodLogger.api('GET', '/api/boats', 500);
		expect(debugSpy).not.toHaveBeenCalled();
		expect(warnSpy).not.toHaveBeenCalled();

		// Restore for subsequent test suites
		import.meta.env.DEV = true;
		import.meta.env.PROD = false;
	});
});
