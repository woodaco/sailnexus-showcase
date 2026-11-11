# Integration test runner. Starts required Docker services, runs tests, stops services.
#
# Usage:
#   .\scripts\run-integration-tests.ps1                    # Run all integration tests
#   .\scripts\run-integration-tests.ps1 -TestFilter "Api"  # Run specific tests
#   .\scripts\run-integration-tests.ps1 -SkipDockerSetup   # Skip Docker setup (services already running)
#   .\scripts\run-integration-tests.ps1 -KeepRunning       # Don't stop services after tests
#
# Prerequisites: Docker Desktop; .NET 9 SDK; Python 3.11+ (for Python service tests).

param(
    [string]$TestFilter = "",
    [switch]$SkipDockerSetup,
    [switch]$KeepRunning,
    [switch]$Verbose,
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)

Write-Host "SailNexus Integration Test Runner" -ForegroundColor Cyan

# Change to project root
Push-Location $ProjectRoot

function Write-Step {
    param([string]$Message)
    Write-Host "`n>> $Message" -ForegroundColor Green
}

function Write-Error-Message {
    param([string]$Message)
    Write-Host "ERROR: $Message" -ForegroundColor Red
}

function Test-DockerRunning {
    try {
        $null = docker info 2>&1
        return $true
    }
    catch {
        return $false
    }
}

function Wait-ForHealthyServices {
    param([int]$TimeoutSeconds = 120)

    Write-Step "Waiting for services to become healthy..."
    $startTime = Get-Date

    while ($true) {
        $elapsed = (Get-Date) - $startTime
        if ($elapsed.TotalSeconds -gt $TimeoutSeconds) {
            Write-Error-Message "Timeout waiting for services to become healthy"
            return $false
        }

        # Check Python scraper health
        try {
            $response = Invoke-WebRequest -Uri "http://localhost:8001/api/v1/health" -TimeoutSec 5 -ErrorAction SilentlyContinue
            if ($response.StatusCode -eq 200) {
                Write-Host "  Python scraper service: HEALTHY" -ForegroundColor Green
                return $true
            }
        }
        catch {
            Write-Host "  Python scraper service: Starting... (${elapsed.TotalSeconds}s elapsed)" -ForegroundColor Yellow
        }

        Start-Sleep -Seconds 5
    }
}

function Start-TestDockerServices {
    Write-Step "Starting Docker test services..."

    # Use the test compose file
    docker compose -f docker-compose.test.yml up -d --build

    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Failed to start Docker services"
        return $false
    }

    return Wait-ForHealthyServices -TimeoutSeconds $TimeoutSeconds
}

function Stop-TestDockerServices {
    Write-Step "Stopping Docker test services..."
    docker compose -f docker-compose.test.yml down
}

function Run-DotNetIntegrationTests {
    param([string]$Filter)

    Write-Step "Running .NET Integration Tests..."

    $filterArg = "Category=Integration"
    if ($Filter) {
        $filterArg = "$filterArg&FullyQualifiedName~$Filter"
    }

    # Run tests with the test configuration
    $env:ASPNETCORE_ENVIRONMENT = "Testing"

    dotnet test --no-build --configuration Release `
        --filter $filterArg `
        --verbosity normal `
        --logger "trx;LogFileName=integration-test-results.trx" `
        --results-directory ./TestResults/Integration

    $testExitCode = $LASTEXITCODE

    # Show test results summary
    if (Test-Path "./TestResults/Integration/integration-test-results.trx") {
        Write-Host "`nTest results saved to ./TestResults/Integration/" -ForegroundColor Cyan
    }

    return $testExitCode -eq 0
}

function Run-PythonIntegrationTests {
    Write-Step "Running Python Integration Tests..."

    Push-Location scraper_service

    try {
        # Set test mode environment
        $env:PYTHON_TEST_MODE = "true"

        # Run pytest with integration tests
        python -m pytest testing/ -v --tb=short -k "integration" --junitxml=pytest-integration-results.xml

        $testExitCode = $LASTEXITCODE

        if (Test-Path "pytest-integration-results.xml") {
            Write-Host "Python test results saved to scraper_service/pytest-integration-results.xml" -ForegroundColor Cyan
        }

        return $testExitCode -eq 0
    }
    finally {
        Pop-Location
        $env:PYTHON_TEST_MODE = $null
    }
}

# Main execution
try {
    # Check prerequisites
    if (-not $SkipDockerSetup) {
        if (-not (Test-DockerRunning)) {
            Write-Error-Message "Docker is not running. Please start Docker Desktop."
            exit 1
        }
    }

    # Build the solution first
    Write-Step "Building solution..."
    dotnet build --configuration Release
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Build failed"
        exit 1
    }

    # Start Docker services if needed
    $dockerStarted = $false
    if (-not $SkipDockerSetup) {
        if (Start-TestDockerServices) {
            $dockerStarted = $true
        }
        else {
            Write-Error-Message "Failed to start Docker services"
            exit 1
        }
    }
    else {
        Write-Host "Skipping Docker setup (assuming services are already running)" -ForegroundColor Yellow
    }

    # Run tests
    $allTestsPassed = $true

    # Run .NET integration tests
    if (-not (Run-DotNetIntegrationTests -Filter $TestFilter)) {
        Write-Error-Message ".NET integration tests failed"
        $allTestsPassed = $false
    }

    # Optionally run Python integration tests
    # Uncomment if you want to include Python tests in the integration run
    # if (-not (Run-PythonIntegrationTests)) {
    #     Write-Error-Message "Python integration tests failed"
    #     $allTestsPassed = $false
    # }

    # Report results
    Write-Host ""
    if ($allTestsPassed) {
        Write-Host "ALL INTEGRATION TESTS PASSED" -ForegroundColor Green
    }
    else {
        Write-Host "SOME INTEGRATION TESTS FAILED" -ForegroundColor Red
    }

    # Cleanup
    if ($dockerStarted -and -not $KeepRunning) {
        Stop-TestDockerServices
    }
    elseif ($KeepRunning) {
        Write-Host "`nDocker services left running. Stop with: docker compose -f docker-compose.test.yml down" -ForegroundColor Yellow
    }

    if (-not $allTestsPassed) {
        exit 1
    }
}
catch {
    Write-Error-Message $_.Exception.Message

    # Cleanup on error
    if ($dockerStarted -and -not $KeepRunning) {
        Stop-TestDockerServices
    }

    exit 1
}
finally {
    Pop-Location
}
