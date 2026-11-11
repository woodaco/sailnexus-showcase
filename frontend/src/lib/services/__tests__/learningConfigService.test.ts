import { mapLearningConfiguration, DEFAULT_LEARNING_CONFIGURATION } from '../learningConfigService';

describe('DEFAULT_LEARNING_CONFIGURATION', () => {
  it('exposes the documented factory defaults', () => {
    expect(DEFAULT_LEARNING_CONFIGURATION).toEqual({
      adaptationStrategy: 'balanced',
      learningRate: 0.1,
      confidenceThreshold: 0.7,
      maxRulesPerScraper: 50,
      optimizationFrequency: 'weekly',
      performanceThreshold: 0.6,
      autoOptimization: true,
      feedbackIncorporation: true,
      experimentalFeatures: false,
    });
  });
});

describe('mapLearningConfiguration', () => {
  it('returns a fresh copy of the defaults when raw is null', () => {
    const result = mapLearningConfiguration(null);
    expect(result).toEqual(DEFAULT_LEARNING_CONFIGURATION);
    expect(result).not.toBe(DEFAULT_LEARNING_CONFIGURATION); // copy, not the same ref
  });

  it('returns a fresh copy of the defaults when raw is undefined', () => {
    const result = mapLearningConfiguration(undefined);
    expect(result).toEqual(DEFAULT_LEARNING_CONFIGURATION);
  });

  it('overlays every supplied field onto defaults when raw is partial', () => {
    const result = mapLearningConfiguration({
      adaptationStrategy: 'aggressive',
      learningRate: 0.25,
    });
    expect(result.adaptationStrategy).toBe('aggressive');
    expect(result.learningRate).toBe(0.25);
    // Untouched fields fall through to defaults
    expect(result.maxRulesPerScraper).toBe(50);
    expect(result.optimizationFrequency).toBe('weekly');
  });

  it('honours numeric zero (does NOT default 0 to the default value)', () => {
    // The implementation uses `??` for numbers, so 0 should be preserved.
    const result = mapLearningConfiguration({
      learningRate: 0,
      confidenceThreshold: 0,
      performanceThreshold: 0,
    });
    expect(result.learningRate).toBe(0);
    expect(result.confidenceThreshold).toBe(0);
    expect(result.performanceThreshold).toBe(0);
  });

  it('honours boolean false (does NOT default false to true)', () => {
    const result = mapLearningConfiguration({
      autoOptimization: false,
      feedbackIncorporation: false,
    });
    expect(result.autoOptimization).toBe(false);
    expect(result.feedbackIncorporation).toBe(false);
  });

  it('falls back to default when string field is empty (uses ||, not ??)', () => {
    // The implementation uses `||` for strings, so '' should defer to default.
    const result = mapLearningConfiguration({
      adaptationStrategy: '',
      optimizationFrequency: '',
    });
    expect(result.adaptationStrategy).toBe('balanced');
    expect(result.optimizationFrequency).toBe('weekly');
  });

  it('uses the supplied defaults arg over the module defaults', () => {
    const customDefaults = {
      ...DEFAULT_LEARNING_CONFIGURATION,
      adaptationStrategy: 'conservative' as const,
      learningRate: 0.05,
    };
    const result = mapLearningConfiguration({}, customDefaults);
    expect(result.adaptationStrategy).toBe('conservative');
    expect(result.learningRate).toBe(0.05);
  });

  it('ignores extraneous keys in raw without complaining', () => {
    const result = mapLearningConfiguration({
      learningRate: 0.42,
      bogusField: 'should be ignored',
    } as Record<string, unknown>);
    expect(result.learningRate).toBe(0.42);
    // Cast through unknown: probing for a key the typed result doesn't declare.
    expect((result as unknown as Record<string, unknown>).bogusField).toBeUndefined();
  });
});
