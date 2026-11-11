@e2e @llm-templates @god-class-split @p1 @t-0688
Feature: LlmTemplateGenerationService god-class split into narrow services
  As an integration of the .NET backend with the LLM-driven scraper-template
  pipeline I want every code path that used to depend on the
    ILlmTemplateGenerationService god-interface (Services/LlmTemplates/
      LlmTemplateGenerationService.cs +
      Services/LlmTemplates/Sub/LlmTemplateGenerationService.{Adaptive,Batch,
      Generation,ParsingHelpers,TestingHelpers,ValidationHelpers}.cs)
  to keep working after the T-0688 refactor split the partial-class
  god-service into three narrow interfaces:
    ILlmTemplateAnalysisService  (5 methods — AnalyzeWebsiteStructureAsync /
                                  GenerateScraperTemplateAsync /
                                  ValidateGeneratedTemplateAsync /
                                  RefineExtractionSchemaAsync /
                                  GenerateDataTypeSchemaAsync)
    ILlmTemplateBatchService     (2 methods — BatchGenerateTemplatesAsync /
                                  BatchGenerateTemplatesWithTrackingAsync;
                                  delegates per-URL generation to the
                                  narrow ILlmTemplateAnalysisService)
    ILlmTemplateAdaptiveService  (1 method — AdaptiveTemplateUpdateAsync)
  So that the DI graph still composes when the backend host boots and no
  caller wiring regression silently breaks the template-generation pipeline.

  # Unlike the modellab/admin/scheduling slices, the LlmTemplateGeneration
  # family has no HTTP controller of its own — at the time of the split
  # there were no in-tree callers of ILlmTemplateGenerationService outside
  # of its DI registration. The three narrow services are registered as
  # scoped (Extensions/ServiceCollectionExtensions.cs around line 432) and
  # are intended to be consumed by future template-management endpoints.
  #
  # For now the only regression we can detect at the HTTP boundary is a
  # backend-boot failure caused by a malformed DI registration: if any of
  # the new narrow interfaces or impls is unreachable, the host will fail
  # to start and the /health endpoint will not respond. The smoke below
  # exercises that minimum guarantee.

  @smoke @p1 @llm-templates
  Scenario: Backend host still boots cleanly after the LlmTemplateGenerationService split
    When I GET "/health"
    Then the response status should be 200

  # Helper-class extraction sanity:
  #   LlmTemplatePromptBuilder       — pure prompt-string builders
  #   LlmTemplateResponseParser      — pure JSON-parse helpers
  #   LlmTemplateBuilders            — pure ExtractionConfig/Behavior/Quality builders
  #   LlmTemplateTestAnalyzer        — pure test-result analyzers
  #   LlmTemplateRefinementHelper    — shared refinement application (Analysis + Adaptive)
  #   LlmTemplateAdaptiveHelper      — failure-pattern analysis for the adaptive path
  #   LlmTemplateRetry               — exponential-backoff retry shared across services
  # Helpers are internal static utilities — NOT public interfaces — per the
  # T-0688 rule that ParsingHelpers/TestingHelpers/ValidationHelpers
  # partials carry implementation mechanics, not sub-responsibilities.
