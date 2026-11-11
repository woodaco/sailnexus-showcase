export type PipelineStatus = 'idle' | 'capturing' | 'extracting' | 'cancelling' | 'cancelled' | 'complete' | 'error';

export interface PipelineState {
	status: PipelineStatus;
	last_run: string | null;
	last_error: string | null;
	fixtures_captured: number;
	listings_extracted: number;
	models_extracted: number;
	auto_run_completed: boolean;
	has_subprocess_output: boolean;
	current_fixture?: string;
	stream_phase?: 'thinking' | 'output' | 'complete' | null;
	stream_thinking_tokens?: number;
	stream_output_tokens?: number;
	stream_speed?: string;
	stream_elapsed?: string;
}

export interface FixtureInfo {
	total: number;
	by_site: Record<string, number>;
	directory: string;
}

export interface SeedDataInfo {
	generated_at: string | null;
	listings_count: number;
	models_count: number;
	path: string;
}

export interface ManifestInfo {
	path: string;
	total_entries: number;
	sites: string[];
}

export interface ServiceAvailability {
	flaresolverr_url: string;
	llm_url: string;
	flaresolverr_available: boolean;
	llm_available: boolean;
}

export interface PipelineStatusResponse {
	pipeline: PipelineState;
	fixtures: FixtureInfo;
	seed_data: SeedDataInfo | null;
	manifest: ManifestInfo | null;
	services: ServiceAvailability;
	timestamp: string;
}

export interface SubprocessOutput {
	stdout: string | null;
	stderr: string | null;
	status: string;
	last_error: string | null;
}

export interface PipelineRunHistoryEntry {
	id: number;
	type: 'capture' | 'extract' | 'full' | 'auto' | 'cancel';
	status: 'complete' | 'error' | 'cancelled';
	started_at: string;
	completed_at: string;
	duration_seconds: number;
	fixtures_captured: number;
	listings_extracted: number;
	models_extracted: number;
	error: string | null;
}

export interface RunHistoryResponse {
	runs: PipelineRunHistoryEntry[];
	total: number;
}

export interface ExtractionProgress {
	available: boolean;
	saved_at?: string;
	listings_count?: number;
	specs_count?: number;
	completed_fixtures?: string[];
	completed_count?: number;
}
