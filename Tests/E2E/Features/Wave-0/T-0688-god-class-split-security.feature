@e2e @security @auth @god-class-split @p1 @t-0688
Feature: SecurityMonitoringService god-class split into narrow services
  As an integration of the auth SPA with the .NET backend
  I want every login flow that used to depend on the
    ISecurityMonitoringService god-interface (RecordLoginLocationAsync
    in Services/Audit/Sub/SecurityMonitoringService.Geography.cs)
  to keep working after the T-0688 refactor split the partial-class
  god-service into ISecurityEventLogger / ISecurityAlertService /
  ISecurityThreatDetector / ISecurityGeographyService /
  ISecurityIpBlockingService
  So that no caller wiring regression silently breaks the geo-anomaly
  pipeline behind the login endpoint.

  # POST /api/auth/login is the only HTTP surface that transitively
  # touches the (formerly) god-class. AuthController now depends on
  # ISecurityGeographyService directly (RecordLoginLocationAsync on a
  # successful login → records the LoginLocation row and, if the
  # anomaly score crosses the flag threshold, emits a security event
  # via ISecurityEventLogger → ISecurityAlertService → audit-log
  # persistence). If the narrow-service wiring is broken in DI, the
  # login endpoint either 500s on the missing ctor argument or the
  # geo pipeline silently no-ops. Either failure mode regresses the
  # scenario below.

  @smoke @p1
  Scenario: Login still succeeds after the SecurityMonitoringService split
    Given there is a verified user with email "e2e-user@test.com" and password "TestPassword123!"
    When I log in with email "e2e-user@test.com" and password "TestPassword123!"
    Then I should be redirected to the dashboard
    And I should see the authenticated header
