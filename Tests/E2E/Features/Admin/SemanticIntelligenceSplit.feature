@e2e @admin @intelligence @semantic-split @p2
Feature: Admin — Semantic Intelligence after T-0688 split
  As an administrator
  I want the semantic-intelligence admin and analytics pages to keep working
  So that the T-0688 god-class kill (5919 LOC → 14 narrow managers) doesn't
  silently break the admin surface

  # Every controller in Controllers/Semantic/* swapped from injecting the
  # legacy ISemanticIntelligenceManager to a set of narrow interfaces:
  # ISemanticReadinessManager, IPythonSemanticHealthManager,
  # ISemanticAnalysisOrchestrator, ISemanticAnalysisLifecycle,
  # ISemanticDataOpsManager, ISemanticConfigurationManager,
  # ISemanticProductionManager, IMarketIntelligenceManager,
  # ISemanticInsightsManager, ISemanticLearningRulesManager,
  # ISemanticLearningPerformanceManager,
  # IAdaptiveLearningConfigurationManager, ISemanticRecommendationsManager,
  # plus the events-owning ISemanticCallbacksManager. URLs are preserved
  # byte-for-byte under /api/semanticintelligence — this feature verifies
  # the wire-up still hangs together end-to-end.

  Background:
    Given I am logged in as an admin

  @smoke @p1
  Scenario: System health probe still returns 200 after the split
    When I GET "/api/semanticintelligence/health"
    Then the response status should be 200

  @smoke @p1
  Scenario: Readiness probe still returns 200 after the split
    When I GET "/api/semanticintelligence/readiness"
    Then the response status should be 200

  @p2
  Scenario: Adaptive-learning configuration GET still round-trips
    When I GET "/api/semanticintelligence/learning/configuration"
    Then the response status should be 200
    And the response body should include a "learningRate" field

  @p2
  Scenario: Market-segments endpoint still returns a list
    When I GET "/api/semanticintelligence/market-intelligence/segments?limit=5"
    Then the response status should be 200
    And the response body should be a JSON array (possibly empty)
