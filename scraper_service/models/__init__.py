# Models package - imports will be added as we create individual files
# This maintains backward compatibility with existing imports like:
# from models import ScrapingRequest, ScrapingResponse, etc.

# Standardized API Response (matches C# ApiResponse<T>)
from .ApiResponse import (
    ApiResponse,
    ApiError,
    ApiMetadata,
    PaginationMetadata,
    TimingMetadata,
    ok_response,
    error_response,
    not_found_response,
    bad_request_response,
    unauthorized_response,
    forbidden_response,
    internal_error_response
)

# Enums
from .ScraperType import ScraperType
from .ScraperStatus import ScraperStatus
from .ScraperRunStatusEnum import ScraperRunStatusEnum
from .ScraperAlertType import ScraperAlertType
from .ExtractionType import ExtractionType
from .BoatSpecsDataType import BoatSpecsDataType
from .ExtractionMode import ExtractionMode

# Base Model
from .BaseScraperModel import BaseScraperModel

# Schema Classes
from .SchemaProperty import SchemaProperty
from .SailboatListingProperties import SailboatListingProperties
from .SailboatListingSchema import SailboatListingSchema, SailboatListingItem
from .BoatSpecsProperties import BoatSpecsProperties
from .BoatSpecsSchema import BoatSpecsSchema
from .DiscoveredBoatModelProperties import DiscoveredBoatModelProperties
from .DiscoveredBoatModelItem import DiscoveredBoatModelItem
from .BoatDiscoverySchema import BoatDiscoverySchema

# Configuration Classes
from .LLMExtractionStrategy import LLMExtractionStrategy
from .CrawlerRunConfig import CrawlerRunConfig
from .BrowserConfig import BrowserConfig
from .ValidationConfig import ValidationConfig
from .ExtractionConfig import ExtractionConfig
from .VirtualScrollConfig import VirtualScrollConfig
from .AdaptiveStrategyConfig import AdaptiveStrategyConfig
from .DiscoveryConfig import DiscoveryConfig

# API Request/Response Classes
from .ScrapingRequest import ScrapingRequest
from .ScrapingResponse import ScrapingResponse
from .StartScrapingResponse import StartScrapingResponse
from .StopScrapingRequest import StopScrapingRequest
from .StopScrapingResponse import StopScrapingResponse
from .ExtractDataRequest import ExtractDataRequest
from .ExtractDataResponse import ExtractDataResponse
from .ScraperRunStatus import ScraperRunStatus
from .BatchScrapingRequest import BatchScrapingRequest, DispatcherConfig
from .AdaptiveScrapingRequest import AdaptiveScrapingRequest
from .CreateWorkerRequest import CreateWorkerRequest

# Supporting Classes
from .CrawlMetadata import CrawlMetadata
from .LinkInfo import LinkInfo
from .MediaItem import MediaItem
from .MediaCollection import MediaCollection

# Entity Data Classes
from .SemanticAnalysisResultData import SemanticAnalysisResultData, AnalysisMetadataData
from .SemanticClusterData import (
    SemanticClusterData, CentroidNamedFeatureData, CentroidNormalizedFeatureData,
    CentroidFeatureImportanceData, CentroidQualityMetricData, ClusterCentroidData,
    ClusterMetadataData, ClusterRepresentativeItemData
)
from .MarketIntelligenceResultData import (
    MarketIntelligenceResultData, BusinessInsightData, CompetitiveLandscapeData,
    InvestmentOpportunityData, MarketPredictionData, PriceAnalysisResultData,
    TrendAnalysisData, MarketSegmentData
)
from .AdaptiveLearningResultData import (
    AdaptiveLearningResultData, LearningAdaptationData, LearningOutcomeData,
    LearningPerformanceMetricsData, LearningRecommendationData
)
from .SemanticRecommendationResultData import (
    SemanticRecommendationResultData, PersonalizationFactorsData, MarketContextData,
    SemanticRecommendationItemData
)

# Callback Data Classes
from .SemanticAnalysisCallbackData import SemanticAnalysisCallbackData
from .MarketIntelligenceCallbackData import MarketIntelligenceCallbackData
from .RecommendationCallbackData import RecommendationCallbackData
from .LearningCallbackData import LearningCallbackData

# DTO Classes
from .RepresentativeItemDto import RepresentativeItemDto
from .ClusterItemDto import ClusterItemDto
from .ClusterResultDto import ClusterResultDto
from .SemanticAnalysisCallbackRequest import (
    SemanticAnalysisCallbackRequest, AnalysisErrorDto, AnalysisExecutionMetadataDto,
    ClusteringResultsDto, AnalysisResultsDto
)

# Worker and Health Classes
from .WorkerInfo import WorkerInfo
from .ComponentStatus import ComponentStatus
from .HealthComponents import HealthComponents
from .SystemResources import SystemResources
from .HealthStatus import HealthStatus

# Supporting Classes
from .SailboatListingItem import SailboatListingItem
from .LinkPreviewConfig import LinkPreviewConfig
from .GeolocationConfig import GeolocationConfig
from .CookieConfig import CookieConfig
from .ExtractionSchema import ExtractionSchema
from .DiscoveredUrl import DiscoveredUrl
from .WebsiteAnalysis import WebsiteAnalysis
from .AdaptiveInsights import AdaptiveInsights
from .DispatcherConfig import DispatcherConfig
from .BatchScrapingResponse import BatchScrapingResponse
from .AdaptiveScrapingResponse import AdaptiveScrapingResponse
from .DiscoverUrlsRequest import DiscoverUrlsRequest
from .DiscoverUrlsResponse import DiscoverUrlsResponse
from .WebsiteAnalysisRequest import WebsiteAnalysisRequest
from .WebsiteAnalysisResponse import WebsiteAnalysisResponse
from .ScrapingProgressUpdate import ScrapingProgressUpdate
from .ScraperRunDetails import ScraperRunDetails
from .CSSField import CSSField
from .ExtractionStrategyModel import ExtractionStrategyModel
from .LLMExtractionConfig import LLMExtractionConfig
from .CSSExtractionConfig import CSSExtractionConfig
from .ProcessedCrawlResult import ProcessedCrawlResult
from .AdaptiveCrawlResult import AdaptiveCrawlResult

# Additional Entity Data Classes
from .AnalysisMetadataData import AnalysisMetadataData
from .BusinessInsightData import BusinessInsightData
from .CompetitiveLandscapeData import CompetitiveLandscapeData
from .InvestmentOpportunityData import InvestmentOpportunityData
from .MarketPredictionData import MarketPredictionData
from .PriceAnalysisResultData import PriceAnalysisResultData
from .TrendAnalysisData import TrendAnalysisData
from .MarketSegmentData import MarketSegmentData
from .CentroidNamedFeatureData import CentroidNamedFeatureData
from .CentroidNormalizedFeatureData import CentroidNormalizedFeatureData
from .CentroidFeatureImportanceData import CentroidFeatureImportanceData
from .CentroidQualityMetricData import CentroidQualityMetricData
from .ClusterCentroidData import ClusterCentroidData
from .ClusterMetadataData import ClusterMetadataData
from .ClusterRepresentativeItemData import ClusterRepresentativeItemData
from .LearningAdaptationData import LearningAdaptationData
from .LearningOutcomeData import LearningOutcomeData
from .LearningPerformanceMetricsData import LearningPerformanceMetricsData
from .LearningRecommendationData import LearningRecommendationData
from .PersonalizationFactorsData import PersonalizationFactorsData
from .MarketContextData import MarketContextData
from .SemanticRecommendationItemData import SemanticRecommendationItemData

# Additional DTO Classes
from .ClusteringResultsDto import ClusteringResultsDto
from .AnalysisErrorDto import AnalysisErrorDto
from .AnalysisExecutionMetadataDto import AnalysisExecutionMetadataDto
from .AnalysisResultsDto import AnalysisResultsDto

# All 108 classes from original models.py have been migrated