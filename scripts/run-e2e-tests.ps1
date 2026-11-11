# E2E test runner. Tests self-bootstrap by starting backend (Kestrel, random
# port) and frontend (Vite, random port) as part of the fixture.
#
# Usage:
#   .\scripts\run-e2e-tests.ps1                           # Run all E2E tests
#   .\scripts\run-e2e-tests.ps1 -TestFilter "Login"       # Run specific tests
#   .\scripts\run-e2e-tests.ps1 -Headless:$false          # Run with browser visible
#   .\scripts\run-e2e-tests.ps1 -SmokeOnly                # Run only smoke tests
#   .\scripts\run-e2e-tests.ps1 -SkipFrontend             # Skip auto Vite startup
#
# Prerequisites: .NET 9 SDK; Node.js; frontend deps installed (npm ci); Playwright browsers.

param(
    [string]$TestFilter = "",
    [bool]$Headless = $true,
    [switch]$SmokeOnly,
    [switch]$SkipBrowserInstall,
    [switch]$SkipFrontend,
    [ValidateSet("chromium", "firefox", "webkit", "all")]
    [string]$Browser = "chromium",
    [int]$TimeoutSeconds = 600,
    [switch]$Verbose
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)

Write-Host "SailNexus E2E Test Runner (Self-Bootstrapping)" -ForegroundColor Cyan

# Change to project root
Push-Location $ProjectRoot

$script:artifactsPath = $null

function Write-Step {
    param([string]$Message)
    Write-Host "`n>> $Message" -ForegroundColor Green
}

function Write-Info {
    param([string]$Message)
    Write-Host "   $Message" -ForegroundColor White
}

function Write-Warning-Message {
    param([string]$Message)
    Write-Host "WARNING: $Message" -ForegroundColor Yellow
}

function Write-Error-Message {
    param([string]$Message)
    Write-Host "ERROR: $Message" -ForegroundColor Red
}

function Install-PlaywrightBrowsersIfNeeded {
    Write-Step "Checking Playwright browser installation..."

    $installScript = Join-Path $ProjectRoot "scripts\install-playwright.ps1"

    if (Test-Path $installScript) {
        # First verify if browsers are installed
        & $installScript -Verify -Browser $Browser
        if ($LASTEXITCODE -eq 0) {
            Write-Info "Playwright browsers already installed"
            return $true
        }

        Write-Info "Installing Playwright browsers..."
        & $installScript -Browser $Browser
        return $LASTEXITCODE -eq 0
    }
    else {
        Write-Warning-Message "Playwright install script not found. Attempting direct installation..."

        # Build and use the playwright.ps1 script
        dotnet build --configuration Release --verbosity quiet

        $playwrightScript = Join-Path $ProjectRoot "bin\Release\net9.0\playwright.ps1"
        if (Test-Path $playwrightScript) {
            if ($Browser -eq "all") {
                & pwsh -File $playwrightScript install
            }
            else {
                & pwsh -File $playwrightScript install $Browser
            }
            return $LASTEXITCODE -eq 0
        }

        Write-Error-Message "Could not install Playwright browsers"
        return $false
    }
}

function Initialize-ArtifactsDirectory {
    $timestamp = Get-Date -Format "yyyy-MM-dd_HH-mm-ss"
    $script:artifactsPath = Join-Path $ProjectRoot "TestResults\E2E\$timestamp"

    # Create directories for artifacts
    $directories = @(
        $script:artifactsPath,
        (Join-Path $script:artifactsPath "screenshots"),
        (Join-Path $script:artifactsPath "videos"),
        (Join-Path $script:artifactsPath "traces"),
        (Join-Path $script:artifactsPath "reports")
    )

    foreach ($dir in $directories) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }

    Write-Info "Artifacts directory: $($script:artifactsPath)"
    return $script:artifactsPath
}

function Run-E2ETests {
    param(
        [string]$Filter,
        [bool]$HeadlessMode,
        [string]$BrowserType
    )

    Write-Step "Running E2E Tests..."

    # Set environment variables for tests
    $env:E2E_HEADLESS = $HeadlessMode.ToString().ToLower()
    $env:E2E_BROWSER = $BrowserType
    $env:E2E_ARTIFACTS_PATH = $script:artifactsPath
    $env:ASPNETCORE_ENVIRONMENT = "Testing"

    if ($SkipFrontend) {
        $env:E2E_SKIP_FRONTEND = "true"
    }

    # Build filter arguments
    $filterArg = "Category=E2E"

    if ($SmokeOnly) {
        $filterArg = "Category=E2E&Category=Smoke"
    }

    if ($Filter) {
        $filterArg = "$filterArg&FullyQualifiedName~$Filter"
    }

    # Run tests
    $testArgs = @(
        "test",
        "--no-build",
        "--configuration", "Release",
        "--filter", $filterArg,
        "--verbosity", "normal",
        "--logger", "trx;LogFileName=e2e-test-results.trx",
        "--logger", "html;LogFileName=e2e-test-results.html",
        "--results-directory", (Join-Path $script:artifactsPath "reports")
    )

    if ($Verbose) {
        $testArgs += "--verbosity"
        $testArgs += "detailed"
    }

    Write-Info "Test filter: $filterArg"
    Write-Info "Browser: $BrowserType"
    Write-Info "Headless: $HeadlessMode"
    Write-Info "Backend: auto-started (Kestrel on random port)"
    Write-Info "Frontend: $(if ($SkipFrontend) { 'skipped (manual)' } else { 'auto-started (Vite on random port)' })"

    dotnet @testArgs

    $testExitCode = $LASTEXITCODE

    # Collect artifacts
    Collect-Artifacts

    return $testExitCode -eq 0
}

function Collect-Artifacts {
    Write-Step "Collecting test artifacts..."

    $screenshotCount = (Get-ChildItem (Join-Path $script:artifactsPath "screenshots") -File -ErrorAction SilentlyContinue).Count
    $videoCount = (Get-ChildItem (Join-Path $script:artifactsPath "videos") -File -ErrorAction SilentlyContinue).Count
    $traceCount = (Get-ChildItem (Join-Path $script:artifactsPath "traces") -File -ErrorAction SilentlyContinue).Count

    Write-Info "Collected artifacts:"
    Write-Info "  Screenshots: $screenshotCount"
    Write-Info "  Videos: $videoCount"
    Write-Info "  Traces: $traceCount"
}

function Generate-TestReport {
    Write-Step "Generating test report..."

    $reportDir = Join-Path $script:artifactsPath "reports"

    # Check if TRX file exists
    $trxFile = Get-ChildItem $reportDir -Filter "*.trx" -ErrorAction SilentlyContinue | Select-Object -First 1

    if ($trxFile) {
        Write-Info "Test results: $($trxFile.FullName)"

        # Parse TRX for summary
        try {
            [xml]$trxContent = Get-Content $trxFile.FullName
            $counters = $trxContent.TestRun.ResultSummary.Counters

            Write-Host ""
            Write-Host "Test Summary" -ForegroundColor Cyan
            Write-Host "  Total:    $($counters.total)" -ForegroundColor White
            Write-Host "  Passed:   $($counters.passed)" -ForegroundColor Green
            Write-Host "  Failed:   $($counters.failed)" -ForegroundColor $(if ([int]$counters.failed -gt 0) { "Red" } else { "White" })
            Write-Host "  Skipped:  $($counters.notExecuted)" -ForegroundColor Yellow
        }
        catch {
            Write-Warning-Message "Could not parse TRX file for summary"
        }
    }

    # Check for HTML report
    $htmlFile = Get-ChildItem $reportDir -Filter "*.html" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($htmlFile) {
        Write-Info "HTML Report: $($htmlFile.FullName)"
    }
}

# Main execution
$allTestsPassed = $false

try {
    # Initialize artifacts directory
    Initialize-ArtifactsDirectory

    # Install Playwright browsers if needed
    if (-not $SkipBrowserInstall) {
        if (-not (Install-PlaywrightBrowsersIfNeeded)) {
            Write-Error-Message "Failed to install Playwright browsers"
            exit 1
        }
    }

    # Build the solution
    Write-Step "Building solution..."
    dotnet build --configuration Release
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Build failed"
        exit 1
    }

    # Ensure frontend dependencies are installed
    $frontendDir = Join-Path $ProjectRoot "frontend"
    $nodeModulesPath = Join-Path $frontendDir "node_modules"
    if (-not (Test-Path $nodeModulesPath)) {
        Write-Step "Installing frontend dependencies..."
        Push-Location $frontendDir
        npm ci
        Pop-Location
    }

    # Run E2E tests (backend and frontend are auto-started by the test fixture)
    $allTestsPassed = Run-E2ETests -Filter $TestFilter -HeadlessMode $Headless -BrowserType $Browser

    # Generate report
    Generate-TestReport

    # Report results
    Write-Host ""
    if ($allTestsPassed) {
        Write-Host "ALL E2E TESTS PASSED" -ForegroundColor Green
    }
    else {
        Write-Host "SOME E2E TESTS FAILED" -ForegroundColor Red
    }
    Write-Host "Artifacts: $($script:artifactsPath)" -ForegroundColor Cyan

    # Cleanup environment variables
    $env:E2E_HEADLESS = $null
    $env:E2E_BROWSER = $null
    $env:E2E_ARTIFACTS_PATH = $null
    $env:E2E_SKIP_FRONTEND = $null

    if (-not $allTestsPassed) {
        exit 1
    }
}
catch {
    Write-Error-Message $_.Exception.Message
    Write-Error-Message $_.ScriptStackTrace
    exit 1
}
finally {
    Pop-Location
}
