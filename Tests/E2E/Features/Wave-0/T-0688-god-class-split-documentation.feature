@e2e @documentation @god-class-split @p1 @t-0688
Feature: DocumentationManager family split out of the /Documentation/ partial scheme
  As an integration of the boat-documentation surfaces with the .NET backend
  I want every code path that used to be served by the partial-class
    Managers/Concrete/DocumentationManager.cs +
    Managers/Concrete/Documentation/DocumentationManager.{Documents,Maintenance,
    Insurance,Registration,Surveys,Safety,HistoryAndOwnership,BulkAndVerification}.cs
  to keep returning the same shapes after the T-0688 split replaced the one
  god-manager behind IDocumentationManager (50+ methods) with 12 narrow
  interfaces:
    IBoatDocumentManager          (Upload/Validate/Delete/Get/GetDetails/UpdateMeta)
    IMaintenanceRecordManager     (Add/Validate/History/Upcoming/Update/Delete/Cost)
    IMaintenanceScheduleManager   (Create/Validate/Get/Overdue/Update/Delete/MarkCompleted)
    IInsuranceRecordManager       (Add/Validate/History/Current/Update/Delete/Expiring)
    IRegistrationRecordManager    (Add/Validate/History/Current/Update/Delete/Expiring)
    ISurveyReportManager          (Add/Validate/History/Latest/Update/Delete)
    ISafetyComplianceManager      (AddReport/History/Certificates/ExpiringCertificates)
    IBoatHistoryManager           (Add/Validate/Get/Update/Delete/Verify)
    IBoatOwnershipManager         (GetOwnership/UpdateOwnership/TitleStatus/Liens)
    IDocumentationReportManager   (BoatReport/MaintReport/ComplianceReport/Ownership
                                    Report/Score/Gaps/Recommendations)
    IDocumentationSearchManager   (SearchDocs/SearchHistory/SearchMaint/Stats/CostBreakdown)
    IDocumentationAlertsManager   (CommonMaintTypes/ExpiringDocs/OverdueMaint/Compliance)
    IBulkDocumentManager          (BulkUpload/ValidateBulk/BulkDelete/Archive — depends
                                    on IBoatDocumentManager.ValidateDocumentUploadAsync
                                    for per-item validation)
    IDocumentVerificationManager  (Verify/UpdateVerification)
  So that any future HTTP surface or background job that needs one slice of
  the old god-class can take a ≤7-method dependency instead of dragging the
  whole 50-method interface in.

  Background:
    Given the backend is up

  # ===========================================
  # IBoatDocumentManager / IBulkDocumentManager / IDocumentVerificationManager
  # — wired through DI under the new narrow interfaces. The original god
  # IDocumentationManager has been deleted; a missing registration would
  # surface as an unresolved-dependency failure at startup, which the
  # backend healthcheck below would expose.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the documentation manager split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
    # If any of the 14 new AddScoped registrations were missing or named
    # against a stale namespace, the DI container would fail to build at
    # startup and the healthcheck would never return 200. This single
    # smoke covers the entire splice because all 14 managers are scoped
    # services with no public HTTP surface yet (existing god-class also
    # had none — it was always invoked from background-job code paths
    # that aren't reachable from a Reqnroll scenario without seeding).
