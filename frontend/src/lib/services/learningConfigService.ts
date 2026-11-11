/**
 * Pure mapper for the adaptive-learning configuration payload.
 *
 * Extracted from adaptiveLearningStore.svelte.ts (Phase F2). The
 * backend hands us a `Record<string, unknown>` and the frontend wants
 * a tightly-typed LearningConfiguration; the mapping is identical
 * across `loadConfiguration`, `updateConfiguration`, and
 * `resetConfiguration` so it lives here to keep the store body lean.
 *
 * Stateless. No imports from `../stores/*`.
 */
import type { LearningConfiguration } from '../stores/adaptiveLearningStore.svelte';

/**
 * The factory-default configuration the store falls back to on first
 * boot or when /reset returns no body. Mirrored as a module export so
 * tests can compare against it without instantiating the store.
 */
export const DEFAULT_LEARNING_CONFIGURATION: LearningConfiguration = {
	adaptationStrategy: 'balanced',
	learningRate: 0.1,
	confidenceThreshold: 0.7,
	maxRulesPerScraper: 50,
	optimizationFrequency: 'weekly',
	performanceThreshold: 0.6,
	autoOptimization: true,
	feedbackIncorporation: true,
	experimentalFeatures: false,
};

/**
 * Map a raw backend configuration record onto the frontend
 * LearningConfiguration shape, falling back to the supplied defaults
 * for any field the backend omits. The two-arg form lets
 * `updateConfiguration` keep the user-supplied edits while overlaying
 * server-corrected values.
 */
export function mapLearningConfiguration(
	raw: Record<string, unknown> | null | undefined,
	defaults: LearningConfiguration = DEFAULT_LEARNING_CONFIGURATION
): LearningConfiguration {
	if (!raw) return { ...defaults };
	return {
		adaptationStrategy:
			(raw.adaptationStrategy as LearningConfiguration['adaptationStrategy']) ||
			defaults.adaptationStrategy,
		learningRate: (raw.learningRate as number) ?? defaults.learningRate,
		confidenceThreshold: (raw.confidenceThreshold as number) ?? defaults.confidenceThreshold,
		maxRulesPerScraper: (raw.maxRulesPerScraper as number) ?? defaults.maxRulesPerScraper,
		optimizationFrequency:
			(raw.optimizationFrequency as LearningConfiguration['optimizationFrequency']) ||
			defaults.optimizationFrequency,
		performanceThreshold: (raw.performanceThreshold as number) ?? defaults.performanceThreshold,
		autoOptimization: (raw.autoOptimization as boolean) ?? defaults.autoOptimization,
		feedbackIncorporation:
			(raw.feedbackIncorporation as boolean) ?? defaults.feedbackIncorporation,
		experimentalFeatures: (raw.experimentalFeatures as boolean) ?? defaults.experimentalFeatures,
	};
}
