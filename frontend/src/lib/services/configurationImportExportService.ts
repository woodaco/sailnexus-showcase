import { apiService } from '$lib/services/apiService';

/**
 * Service for /api/configuration/{sections,export,export/download,validate,import,import/upload}.
 *
 * Backend lives in Controllers/Configuration/ConfigurationImportExportController.cs.
 * All endpoints are gated to Admin / SuperAdmin server-side.
 */
export interface ConfigurationSectionInfo {
	name: string;
	description: string;
}

export interface ConfigurationValidationError {
	section: string;
	field: string;
	error: string;
	providedValue?: string | null;
}

export interface ConfigurationImportResult {
	success: boolean;
	message: string;
	validationErrors: ConfigurationValidationError[];
	warnings: string[];
	importedSections: string[];
	skippedSections: string[];
	changedSettingsCount: number;
}

/** Untyped on purpose — the export DTO is a 7-section nested object that we
 * surface back to the server byte-for-byte. We only need to know it's an object. */
export type ConfigurationExportPayload = Record<string, unknown> & {
	version?: string;
	exportedAt?: string;
	sourceApplication?: string;
	sourceEnvironment?: string | null;
};

const BASE = '/api/configuration';

export async function getConfigurationSections(): Promise<ConfigurationSectionInfo[]> {
	const response = await apiService.get<ConfigurationSectionInfo[]>(`${BASE}/sections`);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load configuration sections');
	}
	return response.data;
}

export async function exportConfiguration(opts: {
	sections?: string[];
	includeMetadata?: boolean;
}): Promise<ConfigurationExportPayload> {
	const query = new URLSearchParams();
	if (opts.sections && opts.sections.length > 0) query.set('sections', opts.sections.join(','));
	if (opts.includeMetadata !== undefined) query.set('includeMetadata', String(opts.includeMetadata));
	const qs = query.toString();
	const response = await apiService.get<ConfigurationExportPayload>(
		`${BASE}/export${qs ? `?${qs}` : ''}`
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to export configuration');
	}
	return response.data;
}

/**
 * Triggers a browser download for the timestamped JSON file. Uses a raw
 * fetch so we can stream the Content-Disposition filename through to the
 * browser's save dialog — apiService.get() does not surface attachment
 * filenames.
 */
export async function downloadConfigurationFile(sections?: string[]): Promise<void> {
	const query = new URLSearchParams();
	if (sections && sections.length > 0) query.set('sections', sections.join(','));
	const url = `${BASE}/export/download${query.toString() ? `?${query.toString()}` : ''}`;

	// GET is not state-changing — CsrfProtectionMiddleware skips it. The
	// previous code fetched `/api/csrf/token` (which doesn't exist) and set an
	// `X-CSRF-TOKEN` header (wrong name — backend expects `X-XSRF-TOKEN`),
	// neither of which mattered because the request method is GET. Send the
	// JWT via apiService.getAuthHeaders() so the [Authorize] gate passes.
	const headers: Record<string, string> = {
		Accept: 'application/json',
		...apiService.getAuthHeaders(),
	};

	const resp = await fetch(url, { method: 'GET', credentials: 'include', headers });
	if (!resp.ok) {
		throw new Error(`Download failed (HTTP ${resp.status})`);
	}
	const blob = await resp.blob();
	const filename = extractFilename(resp.headers.get('Content-Disposition')) ??
		`sailnexus-config-${new Date().toISOString().replace(/[:.]/g, '-')}.json`;

	const objectUrl = URL.createObjectURL(blob);
	const a = document.createElement('a');
	a.href = objectUrl;
	a.download = filename;
	document.body.appendChild(a);
	a.click();
	a.remove();
	// Revoke after the click so the browser has a tick to start the download.
	setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
}

function extractFilename(disposition: string | null): string | null {
	if (!disposition) return null;
	const m = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
	return m ? decodeURIComponent(m[1]) : null;
}

export async function validateConfigurationImport(
	payload: ConfigurationExportPayload
): Promise<ConfigurationImportResult> {
	const response = await apiService.post<ConfigurationImportResult>(`${BASE}/validate`, payload);
	// validate returns 200 on validation pass AND 400 on validation fail.
	// apiService normalizes both into the result envelope; we always want the data.
	if (response.data) return response.data;
	throw new Error(response.error || 'Validation request failed');
}

export async function importConfiguration(opts: {
	payload: ConfigurationExportPayload;
	validateOnly: boolean;
	sectionsToImport?: string[];
}): Promise<ConfigurationImportResult> {
	const body = {
		configuration: opts.payload,
		validateOnly: opts.validateOnly,
		sectionsToImport:
			opts.sectionsToImport && opts.sectionsToImport.length > 0 ? opts.sectionsToImport : null
	};
	const response = await apiService.post<ConfigurationImportResult>(`${BASE}/import`, body);
	if (response.data) return response.data;
	throw new Error(response.error || 'Import request failed');
}
