export interface QualityThresholdsConfiguration {
  id: number;

  // Quality Thresholds
  sailboatQualityThreshold: number;
  generalQualityThreshold: number;
  boatListingThreshold: number;
  yachtListingThreshold: number;

  // Confidence Thresholds
  minConfidenceScore: number;
  confidenceValidityThreshold: number;

  // Success Rate Thresholds
  successRateThreshold: number;
  fieldSuccessRateThreshold: number;

  // Year Validation
  minimumYear: number;
  maximumYear: number;

  // Price Validation
  minPrice: number;
  maxPrice: number;

  // Length Validation
  minLength: number;
  maxLength: number;

  // Required Fields (JSON string)
  requiredFields: string;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
}

export interface UpdateQualityThresholdsConfigurationRequest {
  // Quality Thresholds
  sailboatQualityThreshold?: number;
  generalQualityThreshold?: number;
  boatListingThreshold?: number;
  yachtListingThreshold?: number;

  // Confidence Thresholds
  minConfidenceScore?: number;
  confidenceValidityThreshold?: number;

  // Success Rate Thresholds
  successRateThreshold?: number;
  fieldSuccessRateThreshold?: number;

  // Year Validation
  minimumYear?: number;
  maximumYear?: number;

  // Price Validation
  minPrice?: number;
  maxPrice?: number;

  // Length Validation
  minLength?: number;
  maxLength?: number;

  // Required Fields (JSON string)
  requiredFields?: string;
}
