// Auto-generated from C# enums. DO NOT EDIT MANUALLY.
// Run: npm run generate:enums

export type BoatCategory = 'Sailboat' | 'Motorboat' | 'Catamaran' | 'Trimaran' | 'Cruiser' | 'Racer' | 'CruiserRacer' | 'BluewaterCruiser' | 'Daysailer' | 'MotorSailer' | 'Other';
export const BoatCategoryValues = ['Sailboat', 'Motorboat', 'Catamaran', 'Trimaran', 'Cruiser', 'Racer', 'CruiserRacer', 'BluewaterCruiser', 'Daysailer', 'MotorSailer', 'Other'] as const;
export const BoatCategoryLabels: Record<BoatCategory, string> = { Sailboat: 'Sailboat', Motorboat: 'Motorboat', Catamaran: 'Catamaran', Trimaran: 'Trimaran', Cruiser: 'Cruiser', Racer: 'Racer', CruiserRacer: 'CruiserRacer', BluewaterCruiser: 'BluewaterCruiser', Daysailer: 'Daysailer', MotorSailer: 'MotorSailer', Other: 'Other' };

export type Condition = 'New' | 'Excellent' | 'Good' | 'Fair' | 'Poor';
export const ConditionValues = ['New', 'Excellent', 'Good', 'Fair', 'Poor'] as const;
export const ConditionLabels: Record<Condition, string> = { New: 'New', Excellent: 'Excellent', Good: 'Good', Fair: 'Fair', Poor: 'Poor' };

export type CreditTier = 'Excellent' | 'Good' | 'Fair' | 'Poor';
export const CreditTierValues = ['Excellent', 'Good', 'Fair', 'Poor'] as const;
export const CreditTierLabels: Record<CreditTier, string> = { Excellent: 'Excellent', Good: 'Good', Fair: 'Fair', Poor: 'Poor' };

export type DataQualityAlertSeverity = 'Low' | 'Medium' | 'High' | 'Warning' | 'Critical';
export const DataQualityAlertSeverityValues = ['Low', 'Medium', 'High', 'Warning', 'Critical'] as const;
export const DataQualityAlertSeverityLabels: Record<DataQualityAlertSeverity, string> = { Low: 'Low', Medium: 'Medium', High: 'High', Warning: 'Warning', Critical: 'Critical' };

export type ExportFormat = 'Csv' | 'Excel' | 'Pdf' | 'Json';
export const ExportFormatValues = ['Csv', 'Excel', 'Pdf', 'Json'] as const;
export const ExportFormatLabels: Record<ExportFormat, string> = { Csv: 'Csv', Excel: 'Excel', Pdf: 'Pdf', Json: 'Json' };

export type FuelType = 'Diesel' | 'Gasoline' | 'Electric' | 'Hybrid' | 'Other';
export const FuelTypeValues = ['Diesel', 'Gasoline', 'Electric', 'Hybrid', 'Other'] as const;
export const FuelTypeLabels: Record<FuelType, string> = { Diesel: 'Diesel', Gasoline: 'Gasoline', Electric: 'Electric', Hybrid: 'Hybrid', Other: 'Other' };

export type HealthStatus = 'Healthy' | 'Degraded' | 'Warning' | 'Unhealthy' | 'Unknown' | 'Recovering';
export const HealthStatusValues = ['Healthy', 'Degraded', 'Warning', 'Unhealthy', 'Unknown', 'Recovering'] as const;
export const HealthStatusLabels: Record<HealthStatus, string> = { Healthy: 'Healthy', Degraded: 'Degraded', Warning: 'Warning', Unhealthy: 'Unhealthy', Unknown: 'Unknown', Recovering: 'Recovering' };

export type HullMaterial = 'Fiberglass' | 'Steel' | 'Aluminum' | 'Wood' | 'Composite' | 'Ferrocement' | 'Other';
export const HullMaterialValues = ['Fiberglass', 'Steel', 'Aluminum', 'Wood', 'Composite', 'Ferrocement', 'Other'] as const;
export const HullMaterialLabels: Record<HullMaterial, string> = { Fiberglass: 'Fiberglass', Steel: 'Steel', Aluminum: 'Aluminum', Wood: 'Wood', Composite: 'Composite', Ferrocement: 'Ferrocement', Other: 'Other' };

export type KeelType = 'Full' | 'Fin' | 'Wing' | 'Bulb' | 'Bilge' | 'Centerboard' | 'Daggerboard' | 'Lifting' | 'Swing' | 'Shoal' | 'Other';
export const KeelTypeValues = ['Full', 'Fin', 'Wing', 'Bulb', 'Bilge', 'Centerboard', 'Daggerboard', 'Lifting', 'Swing', 'Shoal', 'Other'] as const;
export const KeelTypeLabels: Record<KeelType, string> = { Full: 'Full', Fin: 'Fin', Wing: 'Wing', Bulb: 'Bulb', Bilge: 'Bilge', Centerboard: 'Centerboard', Daggerboard: 'Daggerboard', Lifting: 'Lifting', Swing: 'Swing', Shoal: 'Shoal', Other: 'Other' };

export type LearningEventCategory = 'Unspecified' | 'RuleLifecycle' | 'Optimization' | 'ExtractionFeedback' | 'Recommendation';
export const LearningEventCategoryValues = ['Unspecified', 'RuleLifecycle', 'Optimization', 'ExtractionFeedback', 'Recommendation'] as const;
export const LearningEventCategoryLabels: Record<LearningEventCategory, string> = { Unspecified: 'Unspecified', RuleLifecycle: 'RuleLifecycle', Optimization: 'Optimization', ExtractionFeedback: 'ExtractionFeedback', Recommendation: 'Recommendation' };

export type LearningInsightAction = 'Dismissed' | 'Accepted' | 'CreatedRule';
export const LearningInsightActionValues = ['Dismissed', 'Accepted', 'CreatedRule'] as const;
export const LearningInsightActionLabels: Record<LearningInsightAction, string> = { Dismissed: 'Dismissed', Accepted: 'Accepted', CreatedRule: 'CreatedRule' };

export type LearningInsightDismissalCategory = 'Unspecified' | 'StillRelevant' | 'NotApplicable' | 'AlreadyHandled' | 'NeedMoreData' | 'Other';
export const LearningInsightDismissalCategoryValues = ['Unspecified', 'StillRelevant', 'NotApplicable', 'AlreadyHandled', 'NeedMoreData', 'Other'] as const;
export const LearningInsightDismissalCategoryLabels: Record<LearningInsightDismissalCategory, string> = { Unspecified: 'Unspecified', StillRelevant: 'StillRelevant', NotApplicable: 'NotApplicable', AlreadyHandled: 'AlreadyHandled', NeedMoreData: 'NeedMoreData', Other: 'Other' };

export type LearningInsightKind = 'Recommendation' | 'Insight';
export const LearningInsightKindValues = ['Recommendation', 'Insight'] as const;
export const LearningInsightKindLabels: Record<LearningInsightKind, string> = { Recommendation: 'Recommendation', Insight: 'Insight' };

export type LearningRuleDeactivationCategory = 'Manual' | 'PoorPerformance' | 'Superseded' | 'Obsolete' | 'OrphanedScraper';
export const LearningRuleDeactivationCategoryValues = ['Manual', 'PoorPerformance', 'Superseded', 'Obsolete', 'OrphanedScraper'] as const;
export const LearningRuleDeactivationCategoryLabels: Record<LearningRuleDeactivationCategory, string> = { Manual: 'Manual', PoorPerformance: 'PoorPerformance', Superseded: 'Superseded', Obsolete: 'Obsolete', OrphanedScraper: 'OrphanedScraper' };

export type MarketPosition = 'Undervalued' | 'Fair' | 'SlightlyOverpriced' | 'Overpriced';
export const MarketPositionValues = ['Undervalued', 'Fair', 'SlightlyOverpriced', 'Overpriced'] as const;
export const MarketPositionLabels: Record<MarketPosition, string> = { Undervalued: 'Undervalued', Fair: 'Fair', SlightlyOverpriced: 'SlightlyOverpriced', Overpriced: 'Overpriced' };

export type RigType = 'Sloop' | 'Cutter' | 'Ketch' | 'Yawl' | 'Schooner' | 'Cat' | 'FractionalSloop' | 'MastheadSloop' | 'Other';
export const RigTypeValues = ['Sloop', 'Cutter', 'Ketch', 'Yawl', 'Schooner', 'Cat', 'FractionalSloop', 'MastheadSloop', 'Other'] as const;
export const RigTypeLabels: Record<RigType, string> = { Sloop: 'Sloop', Cutter: 'Cutter', Ketch: 'Ketch', Yawl: 'Yawl', Schooner: 'Schooner', Cat: 'Cat', FractionalSloop: 'FractionalSloop', MastheadSloop: 'MastheadSloop', Other: 'Other' };

export type ScraperDataType = 'Generic' | 'BoatDiscovery' | 'BoatSpecifications' | 'BoatListing';
export const ScraperDataTypeValues = ['Generic', 'BoatDiscovery', 'BoatSpecifications', 'BoatListing'] as const;
export const ScraperDataTypeLabels: Record<ScraperDataType, string> = { Generic: 'Generic', BoatDiscovery: 'BoatDiscovery', BoatSpecifications: 'BoatSpecifications', BoatListing: 'BoatListing' };

export type SearchType = 'Listings' | 'Models';
export const SearchTypeValues = ['Listings', 'Models'] as const;
export const SearchTypeLabels: Record<SearchType, string> = { Listings: 'Listings', Models: 'Models' };

export type Season = 'Winter' | 'Spring' | 'Summer' | 'Fall';
export const SeasonValues = ['Winter', 'Spring', 'Summer', 'Fall'] as const;
export const SeasonLabels: Record<Season, string> = { Winter: 'Winter', Spring: 'Spring', Summer: 'Summer', Fall: 'Fall' };

export type SellerType = 'Private' | 'Dealer' | 'Broker';
export const SellerTypeValues = ['Private', 'Dealer', 'Broker'] as const;
export const SellerTypeLabels: Record<SellerType, string> = { Private: 'Private', Dealer: 'Dealer', Broker: 'Broker' };

export type SortBy = 'Updated' | 'Newest' | 'Price' | 'Length' | 'Year' | 'Make' | 'Model' | 'BlueWaterRating' | 'DealScore' | 'PricePerFoot' | 'ComfortRatio' | 'CapsizeScreening' | 'PHRFRating' | 'HullSpeed' | 'SailArea' | 'SailAreaDisplacementRatio' | 'Displacement' | 'Beam' | 'Draft' | 'UnitsBuilt' | 'Created';
export const SortByValues = ['Updated', 'Newest', 'Price', 'Length', 'Year', 'Make', 'Model', 'BlueWaterRating', 'DealScore', 'PricePerFoot', 'ComfortRatio', 'CapsizeScreening', 'PHRFRating', 'HullSpeed', 'SailArea', 'SailAreaDisplacementRatio', 'Displacement', 'Beam', 'Draft', 'UnitsBuilt', 'Created'] as const;
export const SortByLabels: Record<SortBy, string> = { Updated: 'Updated', Newest: 'Newest', Price: 'Price', Length: 'Length', Year: 'Year', Make: 'Make', Model: 'Model', BlueWaterRating: 'BlueWaterRating', DealScore: 'DealScore', PricePerFoot: 'PricePerFoot', ComfortRatio: 'ComfortRatio', CapsizeScreening: 'CapsizeScreening', PHRFRating: 'PHRFRating', HullSpeed: 'HullSpeed', SailArea: 'SailArea', SailAreaDisplacementRatio: 'SailAreaDisplacementRatio', Displacement: 'Displacement', Beam: 'Beam', Draft: 'Draft', UnitsBuilt: 'UnitsBuilt', Created: 'Created' };

export type SortDirection = 'Asc' | 'Desc';
export const SortDirectionValues = ['Asc', 'Desc'] as const;
export const SortDirectionLabels: Record<SortDirection, string> = { Asc: 'Asc', Desc: 'Desc' };

export type SortField = 'Price' | 'Year' | 'Length' | 'DateListed';
export const SortFieldValues = ['Price', 'Year', 'Length', 'DateListed'] as const;
export const SortFieldLabels: Record<SortField, string> = { Price: 'Price', Year: 'Year', Length: 'Length', DateListed: 'DateListed' };

export type SubscriptionPlanId = 'Free' | 'Basic' | 'Pro' | 'Enterprise';
export const SubscriptionPlanIdValues = ['Free', 'Basic', 'Pro', 'Enterprise'] as const;
export const SubscriptionPlanIdLabels: Record<SubscriptionPlanId, string> = { Free: 'Free', Basic: 'Basic', Pro: 'Pro', Enterprise: 'Enterprise' };
