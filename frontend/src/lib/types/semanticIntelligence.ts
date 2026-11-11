// TypeScript types for Semantic Intelligence DTOs
// These match the C# DTOs from the backend

import type { MarketContext } from './recommendations';

// Base semantic analysis types
export interface SemanticAnalysisResultDto {
  id: number;
  scraperRunId: number;
  scraperId: number;
  analysisId: string;
  analysisType: string;
  confidenceScore: number;
  processingTimeMs: number;
  componentsUsed: string[];
  insightsSummary?: string;
  success: boolean;
  errorMessage?: string;
  createdAt: string;

  // Dynamic results based on analysis type
  clusteringResults?: SemanticClusteringSummaryDto;
  marketIntelligenceResults?: MarketIntelligenceSummaryDto;
  recommendationsResults?: RecommendationsSummaryDto;
  adaptiveLearningResults?: AdaptiveLearningsSummaryDto;
  
  // Analysis metadata (replaces MetadataJson)
  metadata: AnalysisMetadataDto[];
}

export interface AnalysisMetadataDto {
  id: number;
  key: string;
  value: string;
  category: string;
  createdAt: string;
}

// Clustering types
export interface SemanticClusteringSummaryDto {
  clustersFound: number;
  algorithmUsed?: string;
  silhouetteScore?: number;
  clusters: SemanticClusterDto[];
  insights: string[];
}

export interface SemanticClusterDto {
  id: number;
  clusterId: string;
  label: string;
  description?: string;
  size: number;
  coherenceScore: number;
  keyThemes: string[];
  marketCategory?: string;
  averagePriceFrom?: number;
  averagePriceTo?: number;
  createdAt: string;
  representativeItems: SemanticClusterItemDto[];
  centroidFeatures: CentroidFeaturesDto;
}

export interface SemanticClusterItemDto {
  id: number;
  boatListingId?: number;
  externalItemId?: string;
  itemTitle: string;
  itemUrl?: string;
  similarityScore: number;
  distanceFromCentroid?: number;
  isRepresentative: boolean;
  createdAt: string;
  itemContent: ClusterItemContentDto;
  boatListing?: BoatListingSummaryDto;
}

export interface CentroidFeaturesDto {
  id: number;
  averagePrice?: number;
  averageLength?: number;
  averageYear?: number;
  dominantMake?: string;
  dominantLocation?: string;
  dominantCondition?: string;
  averageEngineHours?: number;
  dominantFuelType?: string;
  dominantHullMaterial?: string;
  createdAt: string;
}

export interface ClusterItemContentDto {
  title?: string;
  description?: string;
  price?: number;
  location?: string;
  make?: string;
  model?: string;
  year?: number;
  length?: number;
  condition?: string;
  engineHours?: number;
  fuelType?: string;
  hullMaterial?: string;
  features: string[];
  images: string[];
  createdAt: string;
}

export interface BoatListingSummaryDto {
  id: number;
  title: string;
  make: string;
  model: string;
  year: number;
  price: number;
  lengthOverall: number;
  mainImageUrl?: string;
  city?: string;
  state?: string;
  sourceUrl: string;
}

// Market Intelligence types
export interface MarketIntelligenceSummaryDto {
  marketOverview?: string;
  dataPointsAnalyzed: number;
  keyInsights: string[];
  topSegments: MarketSegmentDto[];
  priceAnalysis?: MarketPriceAnalysisDto;
  trendAnalysis?: MarketTrendAnalysisDto;
}

export interface MarketIntelligenceResultDto {
  id: number;
  scraperRunId: number;
  scraperId: number;
  analysisId: string;
  analysisScope: string;
  marketOverview?: string;
  confidenceScore: number;
  processingTimeMs: number;
  dataPointsAnalyzed: number;
  success: boolean;
  errorMessage?: string;
  createdAt: string;
  priceAnalysis?: MarketPriceAnalysisDto;
  marketSegments: MarketSegmentDto[];
  trendAnalysis?: MarketTrendAnalysisDto;
  competitiveLandscape?: CompetitiveLandscapeDto;
  investmentOpportunities: InvestmentOpportunityDto[];
  marketPredictions?: MarketPredictionsDto;
  riskAssessment?: RiskAssessmentDto;
  businessInsights: BusinessInsightDto[];
}

export interface MarketSegmentDto {
  id: number;
  segmentName: string;
  segmentType: string;
  description?: string;
  marketSize: number;
  marketSharePercentage: number;
  averagePrice?: number;
  priceRangeMin?: number;
  priceRangeMax?: number;
  growthRate?: number;
  demandLevel?: string;
  supplyLevel?: string;
  competitiveIntensity?: string;
  keyCharacteristics: string[];
  opportunities: string[];
  risks: string[];
  recommendations: string[];
  createdAt: string;
}

export interface MarketPriceAnalysisDto {
  averagePrice?: number;
  medianPrice?: number;
  priceMin?: number;
  priceMax?: number;
  priceVolatility?: number;
  priceDistribution: PriceBucketDto[];
  priceTrends: PriceTrendDto[];
}

export interface PriceBucketDto {
  rangeMin: number;
  rangeMax: number;
  count: number;
  percentage: number;
}

export interface PriceTrendDto {
  date: string;
  averagePrice: number;
  listingCount: number;
  changePercentage?: number;
}

export interface MarketTrendAnalysisDto {
  overallTrend: string;
  trendStrength?: number;
  trendInsights: TrendInsightDto[];
  seasonalPatterns: SeasonalPatternDto[];
}

export interface TrendInsightDto {
  category: string;
  insight: string;
  confidence: number;
  impact: string;
}

export interface SeasonalPatternDto {
  season: string;
  demandMultiplier: number;
  description: string;
}

export interface CompetitiveLandscapeDto {
  competitorCount: number;
  competitiveIntensity: string;
  topCompetitors: CompetitorDto[];
  competitiveAdvantages: string[];
  marketGaps: string[];
}

export interface CompetitorDto {
  name: string;
  marketShare: number;
  listingCount: number;
  averagePrice?: number;
  strengths?: string;
  weaknesses?: string;
}

export interface InvestmentOpportunityDto {
  opportunityType: string;
  title: string;
  description: string;
  potentialReturn: number;
  riskLevel: string;
  confidenceScore: number;
  requiredActions: string[];
}

export interface MarketPredictionsDto {
  timeHorizon: string;
  predictions: PredictionDto[];
  overallConfidence?: number;
  keyAssumptions: string[];
}

export interface PredictionDto {
  category: string;
  prediction: string;
  confidence: number;
  impact: string;
  timeline?: string;
}

export interface RiskAssessmentDto {
  overallRiskLevel: string;
  riskScore?: number;
  riskFactors: RiskFactorDto[];
  mitigationStrategies: string[];
}

export interface RiskFactorDto {
  riskType: string;
  description: string;
  severity: string;
  probability: number;
  mitigation?: string;
}

export interface BusinessInsightDto {
  category: string;
  insight: string;
  impact: string;
  confidence: number;
  actionItems: string[];
}

// Recommendations types
export interface RecommendationsSummaryDto {
  recommendationType: string;
  totalRecommendations: number;
  confidenceScore: number;
  explanation?: string;
  topRecommendations: SemanticRecommendationItemDto[];
  personalizationFactors?: PersonalizationFactorsDto;
}

export interface SemanticRecommendationResultDto {
  id: number;
  scraperRunId: number;
  scraperId: number;
  analysisId: string;
  recommendationType: string;
  recommendationContext: string;
  confidenceScore: number;
  totalRecommendations: number;
  explanation?: string;
  processingTimeMs: number;
  success: boolean;
  errorMessage?: string;
  createdAt: string;
  userPreferences: RecommendationPreferencesDto;
  marketContext: MarketContext;
  personalizationFactors: PersonalizationFactorsDto;
  relatedSearches: string[];
  recommendationItems: SemanticRecommendationItemDto[];
}

export interface SemanticRecommendationItemDto {
  id: number;
  boatListingId?: number;
  itemId: string;
  similarityScore: number;
  relevanceScore: number;
  investmentScore?: number;
  rankingPosition: number;
  isViewed: boolean;
  isClicked: boolean;
  isLiked: boolean;
  userFeedbackScore?: number;
  createdAt: string;
  lastInteractionAt?: string;
  boatData: RecommendationBoatDataDto;
  marketAnalysis?: RecommendationMarketAnalysisDto;
  recommendationReasons: RecommendationReasonDto[];
  boatListing?: BoatListingSummaryDto;
}

export interface RecommendationBoatDataDto {
  make?: string;
  model?: string;
  year?: number;
  lengthFeet?: number;
  price?: number;
  location?: string;
  condition?: string;
  engineType?: string;
  engineHours?: number;
  fuelType?: string;
  hullMaterial?: string;
  features: string[];
  description?: string;
  imageUrls: string[];
}

export interface RecommendationMarketAnalysisDto {
  marketPosition: string;
  priceCompetitiveness?: number;
  pricingRecommendation?: string;
  marketDemand?: number;
  sellerMotivation?: string;
  daysOnMarket?: number;
  priceHistory?: number;
  competitiveAdvantages: string[];
  potentialConcerns: string[];
}

export interface RecommendationReasonDto {
  reasonType: string;
  reason: string;
  weight: number;
  explanation?: string;
}

export interface RecommendationPreferencesDto {
  preferredMakes: string[];
  preferredSizeMinFeet?: number;
  preferredSizeMaxFeet?: number;
  preferredPriceMin?: number;
  preferredPriceMax?: number;
  preferredYearMin?: number;
  preferredYearMax?: number;
  preferredLocations: string[];
  preferredConditions: string[];
  preferredFuelTypes: string[];
  preferredHullMaterials: string[];
  mustHaveFeatures: string[];
  dealBreakerFeatures: string[];
  intendedUse?: string;
  experienceLevel?: string;
}

export interface PersonalizationFactorsDto {
  searchHistoryWeight: number;
  favoriteBoatsWeight: number;
  priceRangeFlexibility: number;
  locationFlexibility: number;
  featureImportanceWeights: Record<string, number>;
  browseBehaviorPatterns: string[];
  previousPurchaseHistory: string[];
  savedSearchCriteria: string[];
  interactionHistory: string[];
}

// Adaptive Learning types
export interface AdaptiveLearningsSummaryDto {
  learningValue: number;
  newRulesCreated: number;
  adaptationsApplied: number;
  performanceImprovement: number;
  patternsDiscovered: number;
  recommendations: string[];
  newRules: AdaptiveLearningRuleDto[];
}

export interface AdaptiveLearningRuleDto {
  id: number;
  ruleName: string;
  ruleType: string;
  description?: string;
  conditionsJson: string;
  actionsJson: string;
  confidenceThreshold: number;
  isActive: boolean;
  applicationCount: number;
  successCount: number;
  lastAppliedAt?: string;
  createdAt: string;
}

// System response types that include these DTOs
export interface SemanticAnalysisResponse {
  success: boolean;
  data?: SemanticAnalysisResultDto;
  error?: string;
}

export interface MarketIntelligenceResponse {
  success: boolean;
  data?: MarketIntelligenceResultDto;
  error?: string;
}

export interface RecommendationResponse {
  success: boolean;
  data?: SemanticRecommendationResultDto;
  error?: string;
}

// Market Forecast types
export interface PriceForecastDataPointDto {
  date: string;
  forecastPrice: number;
  lowerBound: number;
  upperBound: number;
  confidence: number;
}

export interface PriceForecastDto {
  currentAveragePrice: number;
  forecastAveragePrice: number;
  expectedChange: number;
  expectedChangePercentage: number;
  priceVolatility: number;
  forecastPoints: PriceForecastDataPointDto[];
}

export interface DemandForecastDto {
  currentDemandLevel: number;
  forecastDemandLevel: number;
  demandChangePercentage: number;
  demandTrend: string;
  demandDrivers: string[];
}

export interface SupplyForecastDto {
  currentSupplyLevel: number;
  forecastSupplyLevel: number;
  supplyChangePercentage: number;
  supplyTrend: string;
  supplyConstraints: string[];
}

export interface TrendForecastDto {
  trendType: string;
  trendName: string;
  forecastDirection: string;
  trendStrength: number;
  probability: number;
  impact: string;
}

export interface ForecastRiskFactorDto {
  riskType: string;
  riskName: string;
  description: string;
  probability: number;
  impact: string;
  mitigation: string;
}

export interface MarketForecastDto {
  forecastId: string;
  marketCategory: string;
  forecastType: string;
  timeHorizon: string;
  forecastDate: string;
  validFrom: string;
  validTo: string;
  confidenceLevel: number;
  priceForecast?: PriceForecastDto;
  demandForecast?: DemandForecastDto;
  supplyForecast?: SupplyForecastDto;
  trendForecasts: TrendForecastDto[];
  riskFactors: ForecastRiskFactorDto[];
  // Legacy fields for backward compatibility
  id?: number;
  predictedPrice?: number;
  predictedDemand?: number;
  predictedSupply?: number;
  confidenceScore: number;
  factors: string[];
  risks: string[];
  opportunities: string[];
  createdAt?: string;
}

// Competitive Analysis types
export interface CompetitorMetricsDto {
  totalListings: number;
  averagePrice: number;
  priceCompetitiveness: number;
  daysOnMarket: number;
  inventoryTurnover: number;
  customerSatisfaction: number;
}

export interface CompetitorAnalysisDto {
  competitorId: string;
  competitorName: string;
  name: string;
  marketShare: number;
  competitiveStrength: number;
  competitivePosition: string;
  listingCount: number;
  averagePrice?: number;
  keyStrengths: string[];
  keyWeaknesses: string[];
  strengths: string[];
  weaknesses: string[];
  differentiationFactors: string[];
  pricingStrategy?: string;
  targetSegments: string[];
  metrics?: CompetitorMetricsDto;
}

export interface MarketShareAnalysisDto {
  totalMarketSize: number;
  competitorShares: Record<string, number>;
  marketLeader: string;
  marketConcentration: number;
  emergingPlayers: string[];
}

export interface CompetitivePositionDto {
  coreStrengths: string[];
  keyWeaknesses: string[];
  competitiveAdvantages: string[];
  vulnerabilityAreas: string[];
  overallPositionScore: number;
}

export interface StrategicRecommendationDto {
  recommendationType: string;
  recommendation: string;
  priority: string;
  impactScore: number;
  rationale: string;
  actionSteps: string[];
}

export interface CompetitiveThreatDto {
  threatType: string;
  description: string;
  severity: number;
  probability: number;
  source: string;
  mitigationStrategies: string[];
}

export interface CompetitiveOpportunityDto {
  opportunityType: string;
  description: string;
  potential: number;
  feasibility: number;
  market: string;
  requiredActions: string[];
}

export interface CompetitiveAnalysisDto {
  analysisId: string;
  analysisDate: string;
  marketCategory: string;
  analysisScope: string;
  overallCompetitiveScore: number;
  marketPosition: string;
  competitorIds: string[];
  competitorCount: number;
  marketOverview?: string;
  competitiveIntensity: string;
  competitors: CompetitorAnalysisDto[];
  marketShare?: MarketShareAnalysisDto;
  competitivePosition?: CompetitivePositionDto;
  strategicRecommendations: string[];
  threats: CompetitiveThreatDto[];
  opportunities: CompetitiveOpportunityDto[];
  marketGaps: string[];
  keyFindings: string[];
}

// Adaptive Learning Statistics types
export interface AdaptiveLearningStatisticsDto {
  totalRules: number;
  activeRules: number;
  rulesAppliedToday: number;
  totalApplications: number;
  averageSuccessRate: number;
  patternsDiscovered: number;
  learningValue: number;
  improvementTrend?: number;
  topPerformingRules: RulePerformanceDto[];
  recentEvents: LearningEventDto[];
  fromDate?: string;
  toDate?: string;
}

export interface RulePerformanceDto {
  ruleId: number;
  ruleName: string;
  ruleType: string;
  applicationCount: number;
  successCount: number;
  successRate: number;
  averageImpact?: number;
  lastApplied?: string;
  trend?: string;
}

export interface LearningEventDto {
  id: number;
  scraperId?: number;
  eventType: string;
  description: string;
  impact?: number;
  metadata?: Record<string, unknown>;
  createdAt: string;
}

export interface ScraperLearningProfileDto {
  scraperId: number;
  scraperName: string;
  totalRules: number;
  activeRules: number;
  averageSuccessRate: number;
  learningScore: number;
  lastOptimized?: string;
  status: string;
  recommendations: string[];
}

export interface AdaptiveLearningConfigurationDto {
  adaptationStrategy: string;
  learningRate: number;
  confidenceThreshold: number;
  maxRulesPerScraper: number;
  optimizationFrequency: string;
  performanceThreshold: number;
  autoOptimization: boolean;
  feedbackIncorporation: boolean;
  experimentalFeatures: boolean;
  updatedAt?: string;
  updatedBy?: string;
}

export interface ScraperOptimizationResultDto {
  success: boolean;
  scraperId: number;
  optimizedAt: string;
  message?: string;
  rulesOptimized?: number;
  improvementPercent?: number;
}

export interface LearningRuleApplicationResultDto {
  success: boolean;
  ruleId: number;
  appliedAt: string;
  message?: string;
  impact?: number;
}

// Recommendation Statistics types
export interface RecommendationStatisticsDto {
  totalRecommendations: number;
  uniqueUsers: number;
  totalInteractions: number;
  averageRelevanceScore: number;
  clickThroughRate: number;
  conversionRate?: number;
  topRecommendedCategories: CategoryStatsDto[];
  interactionBreakdown: InteractionBreakdownDto;
  performanceTrend: PerformanceTrendDto[];
  fromDate?: string;
  toDate?: string;
}

export interface CategoryStatsDto {
  category: string;
  count: number;
  percentage: number;
  averageScore: number;
}

export interface InteractionBreakdownDto {
  views: number;
  clicks: number;
  likes: number;
  dislikes: number;
  saves: number;
  contacts: number;
}

export interface PerformanceTrendDto {
  date: string;
  recommendations: number;
  interactions: number;
  relevanceScore: number;
}

// System Health types
export interface SemanticIntelligenceHealthDto {
  isHealthy: boolean;
  overallStatus: string;
  healthScore?: number;
  lastHealthCheck: string;
  componentHealth: ComponentHealthDto[];
  // Individual component health (for direct access)
  clusteringEngine?: ComponentHealthDto;
  recommendationEngine?: ComponentHealthDto;
  learningSystem?: ComponentHealthDto;
  marketIntelligence?: ComponentHealthDto;
  vectorService?: ComponentHealthDto;
  pythonService?: ComponentHealthDto;
  performanceIndicators?: PerformanceIndicatorsDto;
  alerts: SystemAlertDto[];
  metrics: HealthMetricsDto;
}

export interface ComponentHealthDto {
  componentName: string;
  isHealthy: boolean;
  status: string;
  details?: string;
  responseTime?: number;
  healthScore?: number;
  isOperational?: boolean;
  errorMessage?: string;
  lastChecked?: string;
  lastSuccessfulOperation?: string;
  metrics?: Record<string, unknown>;
}

export interface PerformanceIndicatorsDto {
  averageResponseTimeMs?: number;
  successRate?: number;
  throughputPerHour?: number;
  errorRate?: number;
  activeConnections?: number;
  queueDepth?: number;
}

export interface SystemAlertDto {
  id: number;
  severity: string;
  title: string;
  message: string;
  component?: string;
  createdAt: string;
  isAcknowledged: boolean;
}

export interface HealthMetricsDto {
  cpuUsage?: number;
  memoryUsage?: number;
  diskUsage?: number;
  activeAnalyses: number;
  queuedTasks: number;
  averageResponseTime?: number;
}

// Dashboard types
export interface SemanticIntelligenceDashboardRequest {
  fromDate?: string;
  toDate?: string;
  includeDetailedMetrics?: boolean;
  includeRecentAnalyses?: boolean;
  includeMarketInsights?: boolean;
  includeLearningStatistics?: boolean;
  maxRecentItems?: number;
}

export interface SemanticIntelligenceDashboardDto {
  generatedAt: string;
  systemOverview: SemanticIntelligenceSystemDto;
  performanceMetrics?: SemanticPerformanceMetricsDto;
  recentAnalyses?: SemanticAnalysisResultDto[];
  topClusters?: SemanticClusterDto[];
  marketInsights?: MarketInsightsSummaryDto;
  learningStatistics?: AdaptiveLearningStatisticsDto;
  learningStats?: AdaptiveLearningStatisticsDto;
  recommendationStats?: RecommendationStatisticsDto;
  topMarketSegments?: MarketSegmentDto[];
  systemAlerts?: SystemAlertDto[];
}

export interface SemanticIntelligenceSystemDto {
  isAvailable: boolean;
  systemHealth: string;
  lastUpdate: string;
  version?: string;
  capabilities: string[];
}

export interface SemanticPerformanceMetricsDto {
  totalAnalyses: number;
  successfulAnalyses: number;
  failedAnalyses: number;
  averageProcessingTime: number;
  averageConfidenceScore: number;
  analysisBreakdown: Record<string, number>;
  trendsOverTime: PerformanceTrendDataDto[];
  fromDate?: string;
  toDate?: string;
}

export interface PerformanceTrendDataDto {
  date: string;
  analysisCount: number;
  successRate: number;
  averageTime: number;
  averageConfidence: number;
}

export interface MarketInsightsSummaryDto {
  topInsights: string[];
  marketTrend: string;
  priceMovement: string;
  demandIndicator: string;
  keyOpportunities: string[];
  watchItems: string[];
}

// Semantic Trends types
export interface SemanticTrendAnalysisDto {
  trendType: string;
  trendName: string;
  direction: string;
  strength: number;
  dataPoints: TrendDataPointDto[];
  insights: string[];
  prediction?: string;
  confidence: number;
}

export interface TrendDataPointDto {
  date: string;
  value: number;
  metadata?: Record<string, unknown>;
}

// Insights Report types
export interface SemanticInsightsReportDto {
  reportId: string;
  generatedAt: string;
  fromDate: string;
  toDate: string;
  scraperIds?: number[];
  executiveSummary: string;
  keyFindings: string[];
  marketAnalysis: MarketIntelligenceSummaryDto;
  clusteringInsights: SemanticClusteringSummaryDto;
  recommendationAnalysis: RecommendationsSummaryDto;
  learningProgress: AdaptiveLearningStatisticsDto;
  recommendations: string[];
  riskFactors: string[];
}

export interface TriggerSemanticAnalysisResponse {
  success: boolean;
  requestId: string;
  analysisTypes: string[];
  estimatedDurationMs?: number;
  message?: string;
}