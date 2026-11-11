# SailNexus Testing Suite

This comprehensive testing suite ensures the reliability, performance, and production readiness of the SailNexus system. The testing infrastructure covers all aspects of the application from unit tests to end-to-end integration testing.

## 🎯 Testing Strategy

Our testing approach follows a multi-layered strategy:

1. **Unit Tests** - Test individual components in isolation
2. **Integration Tests** - Test component interactions and data flow
3. **API Tests** - Validate all REST endpoints and error handling
4. **Frontend Tests** - Test Svelte components and user interactions
5. **SignalR Tests** - Validate real-time communication
6. **Performance Tests** - Load testing and scalability validation
7. **Production Readiness** - Security, monitoring, and deployment validation

## 🚀 Quick Start

### Prerequisites

- .NET 9.0 SDK
- Node.js 20.x
- Python 3.11
- Docker (optional, for containerized testing)

### Running Tests

#### All Tests (Recommended)
```powershell
# Windows
.\Tests\test-runner.ps1 -TestSuite All -Coverage

# Linux/Mac
dotnet test --collect:"XPlat Code Coverage"
```

#### Quick Development Tests
```powershell
.\Tests\test-runner.ps1 -TestSuite Quick
```

#### Specific Test Suites
```powershell
# Unit tests only
.\Tests\test-runner.ps1 -TestSuite Unit

# Integration tests
.\Tests\test-runner.ps1 -TestSuite Integration

# Performance tests
.\Tests\test-runner.ps1 -TestSuite Performance

# Production readiness
.\Tests\test-runner.ps1 -TestSuite Production
```

## 📁 Test Structure

```
Tests/
├── README.md                          # This file
├── test-runner.ps1                     # PowerShell test runner
├── Integration/
│   ├── EndToEndIntegrationTests.cs    # Full system integration tests
│   └── AspNetPythonIntegrationTest.cs # ASP.NET ↔ Python communication
├── Api/
│   └── ControllerIntegrationTests.cs  # Comprehensive API testing
├── Frontend/
│   ├── setup.js                       # Test environment setup
│   └── component.test.js              # Svelte component tests
├── SignalR/
│   └── SignalRIntegrationTests.cs     # Real-time communication tests
├── Performance/
│   └── LoadTests.cs                   # Load and stress testing
└── Production/
    └── ProductionReadinessTests.cs    # Deployment validation
```

## 🔧 Test Categories

### 1. Integration Tests (`Tests/Integration/`)

**EndToEndIntegrationTests.cs**
- ✅ Complete user authentication flow
- ✅ Scraper configuration and management
- ✅ Database operations and data persistence
- ✅ API endpoint validation
- ✅ SignalR connection establishment
- ✅ Complete data flow: Scraper → Backend → Database → API → Frontend
- ✅ Error handling and resilience

**AspNetPythonIntegrationTest.cs**
- ✅ DTO serialization/deserialization
- ✅ Python callback processing
- ✅ PascalCase conversion validation
- ✅ Communication error handling

### 2. API Tests (`Tests/Api/`)

**ControllerIntegrationTests.cs**
- ✅ Authentication endpoints (register, login, token refresh)
- ✅ Boat listings CRUD operations
- ✅ Scraper configuration management
- ✅ Alert and notification systems
- ✅ Health check endpoints
- ✅ Error handling and edge cases
- ✅ Rate limiting validation
- ✅ Concurrent request handling

### 3. Frontend Tests (`Tests/Frontend/`)

**component.test.js**
- ✅ Navigation component functionality
- ✅ BoatCard display and interactions
- ✅ SearchBar with debouncing
- ✅ ImageGallery navigation and keyboard controls
- ✅ ScraperControlPanel status and actions
- ✅ SchedulingDashboard job management
- ✅ Real-time update handling
- ✅ Error display and handling
- ✅ Responsive design validation
- ✅ Accessibility compliance

### 4. SignalR Tests (`Tests/SignalR/`)

**SignalRIntegrationTests.cs**
- ✅ ScraperHub connection and group messaging
- ✅ NotificationHub user and admin notifications
- ✅ PriceUpdateHub market data streaming
- ✅ SchedulingHub job status updates
- ✅ Cross-hub integration workflows
- ✅ Connection resilience and reconnection
- ✅ Large message handling
- ✅ Concurrent connection management

### 5. Performance Tests (`Tests/Performance/`)

**LoadTests.cs**
- ✅ Concurrent user simulation (100+ users)
- ✅ Database performance under stress
- ✅ Memory usage stability
- ✅ Scalability with increasing load
- ✅ Sustained load performance
- ✅ Breaking point identification
- ✅ Resource exhaustion scenarios

### 6. Production Readiness (`Tests/Production/`)

**ProductionReadinessTests.cs**
- ✅ HTTPS enforcement and security headers
- ✅ Sensitive information leak detection
- ✅ Rate limiting implementation
- ✅ Health check endpoints
- ✅ Metrics collection and structured logging
- ✅ Production configuration validation
- ✅ Startup time and memory usage
- ✅ Static file serving and API reachability

## 📊 Test Metrics and Coverage

### Coverage Targets
- **Unit Tests**: >80% code coverage
- **Integration Tests**: >90% critical path coverage
- **API Tests**: 100% endpoint coverage
- **Frontend Tests**: >70% component coverage

### Performance Benchmarks
- **API Response Time**: <500ms average, <2s 95th percentile
- **Concurrent Users**: Support 100+ concurrent users
- **Memory Usage**: <100MB growth under normal load
- **Database Queries**: <1s average query time

### Reliability Targets
- **Success Rate**: >95% under normal load
- **Error Handling**: Graceful degradation under stress
- **Recovery Time**: <30s for automatic recovery

## 🔄 Continuous Integration

### GitHub Actions Workflow (`.github/workflows/ci-cd-tests.yml`)

The CI/CD pipeline runs automatically on:
- Push to `main` or `develop` branches
- Pull requests to `main`
- Daily scheduled runs at 6 AM UTC

**Pipeline Stages:**
1. **Backend Tests** - Unit and integration tests
2. **Frontend Tests** - Component and type checking
3. **Python Tests** - Scraper service validation
4. **Performance Tests** - Load and stress testing
5. **Security Tests** - Vulnerability scanning
6. **End-to-End Tests** - Full system validation
7. **Production Readiness** - Deployment validation
8. **Docker Tests** - Container build and validation

### Local Development Testing

```powershell
# Quick development cycle
.\Tests\test-runner.ps1 -TestSuite Quick -SkipBuild

# Full test suite with coverage
.\Tests\test-runner.ps1 -TestSuite All -Coverage -Parallel

# Performance testing
.\Tests\test-runner.ps1 -TestSuite Performance -Verbose
```

## 🐛 Debugging Tests

### Common Issues and Solutions

**Database Connection Failures**
```powershell
# Check SQL Server LocalDB
sqllocaldb info MSSQLLocalDB
sqllocaldb start MSSQLLocalDB
```

**Frontend Test Failures**
```bash
cd frontend
npm run check  # TypeScript validation
npm audit      # Security vulnerabilities
```

**Python Test Issues**
```bash
cd scraper_service
python -m pytest testing/ -v  # Verbose output
pip install -r requirements.txt  # Reinstall dependencies
```

**Memory or Performance Issues**
```powershell
# Run with detailed logging
.\Tests\test-runner.ps1 -TestSuite Performance -Verbose
```

### Test Result Analysis

Test results are generated in the `TestResults/` directory:
- **TRX files**: .NET test results (Visual Studio format)
- **XML files**: Cross-platform test results
- **Coverage reports**: Code coverage data
- **Performance logs**: Load test metrics

## 📈 Monitoring and Alerting

### Test Result Monitoring
- GitHub Actions automatically comment on PRs with test results
- Failed tests trigger notifications via configured webhooks
- Performance regressions are detected and reported

### Quality Gates
- **No failing tests** - All tests must pass before merge
- **Coverage threshold** - Minimum coverage requirements enforced
- **Performance benchmarks** - Performance degradation blocks deployment
- **Security scans** - No high-severity vulnerabilities allowed

## 🔒 Security Testing

### Automated Security Checks
- **CodeQL Analysis** - Static code analysis for vulnerabilities
- **Dependency Scanning** - Check for vulnerable packages
- **HTTPS Enforcement** - Validate secure communication
- **Input Validation** - Test for injection vulnerabilities
- **Authentication** - Verify access controls

### Manual Security Testing
- Rate limiting effectiveness
- Session management security
- Data exposure in error messages
- API authentication bypass attempts

## 🚢 Production Deployment Validation

### Pre-Deployment Checklist
- [ ] All tests passing in CI/CD
- [ ] Performance benchmarks met
- [ ] Security scans clean
- [ ] Docker images built successfully
- [ ] Configuration validated
- [ ] Backup procedures tested

### Post-Deployment Verification
- [ ] Health checks responding
- [ ] Monitoring systems active
- [ ] Log aggregation working
- [ ] User workflows functional
- [ ] Performance within targets

## Static Lints (Autonomy Commit Guard)

In addition to the dynamic test suites above, three static lints run on every
autonomy commit (and can be invoked locally). They block the merge classes
that have caused the most regressions, and contributors should run them
before pushing changes that touch features, frontend `fetch` calls, or
exception handling.

Source: `autonomy/lib/lints.py`. Invoke standalone:

```bash
python -m autonomy.lib.lints --rule gherkin
python -m autonomy.lib.lints --rule api
python -m autonomy.lib.lints --rule dead_except
```

| Rule | What it enforces | Failure example |
|------|------------------|-----------------|
| `gherkin.unbound-step` | Every `Given/When/Then/And/But` line in `Tests/E2E/Features/**/*.feature` must resolve to a Reqnroll binding under `Tests/E2E/Steps/**/*.cs`. `And/But` inherit the prior non-`And/But` keyword. `{param}` placeholders in literal step strings are normalized to `(.+?)` before matching. | A `.feature` file is added with no matching `[Given(...)]` / `[When(...)]` attribute. |
| `api.unmatched-route` | Every literal `/api/...` URL referenced from a frontend `.ts` / `.svelte` file must match a controller route. Controller-level `[Route("api/x")]` is composed with action-level `[HttpGet("y/{id}")]`, and `[controller]` / `[action]` tokens are substituted. SignalR hubs and similar exceptions live in `.autonomy/config.yml::api_route_allowlist`. | A Svelte page does `fetch('/api/widgets')` but no controller exposes that route. |
| `dead.silent-except` | New `except Exception: pass` (and equivalents) in autonomy-authored Python, plus new empty `catch { }` / `catch (Exception) { }` in C#. Diff-aware — only flags patterns introduced by the current change, not pre-existing code. | A new `try/except: pass` block is added that swallows all errors. |

Findings have severity `info | warn | block`. The commit guard
(`.claude/hooks/guard-autonomy-commit.sh`) refuses any commit producing a
`block`-severity finding. The same lints feed the acceptance evaluator (next
section) so that the autonomy reviewer rejects offending patches before they
reach `main`.

## Acceptance Clauses (Per-Task Gates)

Backlog tickets under `autonomy/backlog/T-####.yaml` carry an `acceptance:`
block that the autonomy `verify` step evaluates against the produced diff.
Contributors authoring or reviewing tickets should set these explicitly
rather than leaving the defaults — they are the contract the implementer is
held to.

| Clause | Meaning |
|--------|---------|
| `files_touched_includes` | List of paths (or globs) that **must** appear in the diff. Used to scope a task to its intended surface. |
| `files_touched_excludes` | Paths that **must not** appear in the diff. Used to keep a docs ticket out of production code, etc. |
| `grep_in_diff` | List of regex patterns that must each match somewhere in the produced diff. Used to assert specific code/text was added. |
| `grep_not_in_diff` | Regex patterns that must **not** match the diff. Used to forbid project-banned words (e.g. the user's consolidation-adjective directive) or known-bad APIs. |
| `tests_pass` | Test filters (xUnit `--filter` or pytest node IDs) that must pass after the patch is applied. |
| `no_regression_tests` | Tests that were green pre-patch and must stay green. Run before and after to catch regressions outside the touched area. |
| `diff_max_lines` | Hard upper bound on `+/-` lines (excluding generated files). Tasks exceeding this are rejected as scope creep — split into multiple tickets. |
| `require_bindings_for_features` | When `true`, runs the `gherkin.unbound-step` lint as a gate. Default `true` — only set `false` for pure-spec tickets that intentionally land features ahead of bindings. |
| `require_controller_for_fetched_urls` | When `true`, runs the `api.unmatched-route` lint as a gate. Default `true` — only set `false` for tickets that intentionally remove a controller in a coordinated front+back change (and even then prefer two tickets). |

The verifier is invoked from `autonomy/lib/pipeline.py` and reports each
clause individually; a failing clause produces a structured rejection that
the reviewer surfaces back to the implementer with the exact mismatch.

## 📚 Additional Resources

- [Testing Best Practices](docs/TESTING_BEST_PRACTICES.md)
- [Performance Tuning Guide](docs/PERFORMANCE_TUNING.md)
- [Deployment Guide](PRODUCTION_DEPLOYMENT_GUIDE.md)
- [Monitoring Setup](docs/MONITORING_SETUP.md)

## 🤝 Contributing

When contributing new features:

1. **Write tests first** - Follow TDD approach
2. **Maintain coverage** - Ensure new code is tested
3. **Update documentation** - Keep test docs current
4. **Run full test suite** - Verify no regressions
5. **Performance impact** - Test performance implications

### Test Writing Guidelines

```csharp
[Fact]
public async Task MethodName_Scenario_ExpectedBehavior()
{
    // Arrange - Set up test data and dependencies
    var testData = CreateTestData();
    
    // Act - Execute the code under test
    var result = await SystemUnderTest.ExecuteAsync(testData);
    
    // Assert - Verify the expected behavior
    Assert.NotNull(result);
    Assert.True(result.Success);
}
```

---

**🎉 The SailNexus testing suite ensures robust, reliable, and production-ready software delivery through comprehensive automated testing at every level of the application stack.**