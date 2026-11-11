# SailNexus Test Runner PowerShell Script
# Comprehensive test execution script for local development and CI/CD

param(
    [Parameter(Mandatory=$false)]
    [ValidateSet("All", "Unit", "Integration", "Performance", "Frontend", "Python", "Production", "Quick")]
    [string]$TestSuite = "All",
    
    [Parameter(Mandatory=$false)]
    [switch]$SkipBuild,
    
    [Parameter(Mandatory=$false)]
    [switch]$Coverage,
    
    [Parameter(Mandatory=$false)]
    [switch]$Parallel,
    
    [Parameter(Mandatory=$false)]
    [string]$OutputPath = "TestResults",
    
    [Parameter(Mandatory=$false)]
    [switch]$Verbose
)

# Color output functions
function Write-ColorOutput($ForegroundColor) {
    $fc = $host.UI.RawUI.ForegroundColor
    $host.UI.RawUI.ForegroundColor = $ForegroundColor
    if ($args) {
        Write-Output $args
    }
    $host.UI.RawUI.ForegroundColor = $fc
}

function Write-Success { Write-ColorOutput Green $args }
function Write-Warning { Write-ColorOutput Yellow $args }
function Write-Error { Write-ColorOutput Red $args }
function Write-Info { Write-ColorOutput Cyan $args }

# Test execution functions
function Test-Prerequisites {
    Write-Info "🔧 Checking prerequisites..."
    
    $missing = @()
    
    # Check .NET
    try {
        $dotnetVersion = dotnet --version
        Write-Success "✅ .NET Core: $dotnetVersion"
    } catch {
        $missing += ".NET Core SDK"
    }
    
    # Check Node.js
    try {
        $nodeVersion = node --version
        Write-Success "✅ Node.js: $nodeVersion"
    } catch {
        $missing += "Node.js"
    }
    
    # Check Python
    try {
        $pythonVersion = python --version
        Write-Success "✅ Python: $pythonVersion"
    } catch {
        $missing += "Python"
    }
    
    # Check Docker (optional)
    try {
        $dockerVersion = docker --version
        Write-Success "✅ Docker: $dockerVersion"
    } catch {
        Write-Warning "⚠️ Docker not available (optional)"
    }
    
    if ($missing.Count -gt 0) {
        Write-Error "❌ Missing prerequisites: $($missing -join ', ')"
        exit 1
    }
    
    Write-Success "✅ All prerequisites satisfied"
}

function Initialize-TestEnvironment {
    Write-Info "🔧 Initializing test environment..."
    
    # Create output directory
    if (!(Test-Path $OutputPath)) {
        New-Item -ItemType Directory -Path $OutputPath -Force | Out-Null
        Write-Success "✅ Created output directory: $OutputPath"
    }
    
    # Set environment variables
    $env:ASPNETCORE_ENVIRONMENT = "Testing"
    $env:NODE_ENV = "test"
    
    Write-Success "✅ Test environment initialized"
}

function Build-Application {
    if ($SkipBuild) {
        Write-Info "⏭️ Skipping build step"
        return
    }
    
    Write-Info "🔧 Building application..."
    
    # Build backend
    Write-Info "Building .NET backend..."
    dotnet restore
    if ($LASTEXITCODE -ne 0) { throw "Backend restore failed" }
    
    dotnet build --no-restore --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Backend build failed" }
    
    # Build frontend
    Write-Info "Building Svelte frontend..."
    Push-Location frontend
    try {
        npm ci
        if ($LASTEXITCODE -ne 0) { throw "Frontend dependencies installation failed" }
        
        npm run check
        if ($LASTEXITCODE -ne 0) { throw "Frontend type check failed" }
        
        npm run build
        if ($LASTEXITCODE -ne 0) { throw "Frontend build failed" }
    } finally {
        Pop-Location
    }
    
    # Install Python dependencies
    Write-Info "Installing Python dependencies..."
    Push-Location scraper_service
    try {
        pip install -r requirements.txt
        if ($LASTEXITCODE -ne 0) { throw "Python dependencies installation failed" }
    } finally {
        Pop-Location
    }
    
    Write-Success "✅ Application built successfully"
}

function Run-UnitTests {
    Write-Info "🔧 Running unit tests..."
    
    $testArgs = @(
        "test",
        "--no-build",
        "--configuration", "Release",
        "--logger", "trx;LogFileName=unit-tests.trx",
        "--results-directory", $OutputPath
    )
    
    if ($Coverage) {
        $testArgs += @("--collect", "XPlat Code Coverage")
    }
    
    if ($Parallel) {
        $testArgs += @("--parallel")
    }
    
    if ($Verbose) {
        $testArgs += @("--verbosity", "detailed")
    }
    
    & dotnet $testArgs
    
    if ($LASTEXITCODE -eq 0) {
        Write-Success "✅ Unit tests passed"
    } else {
        Write-Error "❌ Unit tests failed"
        return $false
    }
    
    return $true
}

function Run-IntegrationTests {
    Write-Info "🔧 Running integration tests..."
    
    $testArgs = @(
        "test",
        "Tests/Integration/",
        "--no-build",
        "--configuration", "Release",
        "--logger", "trx;LogFileName=integration-tests.trx",
        "--results-directory", $OutputPath
    )
    
    if ($Verbose) {
        $testArgs += @("--verbosity", "detailed")
    }
    
    & dotnet $testArgs
    
    if ($LASTEXITCODE -eq 0) {
        Write-Success "✅ Integration tests passed"
    } else {
        Write-Error "❌ Integration tests failed"
        return $false
    }
    
    return $true
}

function Run-PerformanceTests {
    Write-Info "🔧 Running performance tests..."
    
    $testArgs = @(
        "test",
        "Tests/Performance/",
        "--configuration", "Release",
        "--logger", "trx;LogFileName=performance-tests.trx",
        "--results-directory", $OutputPath
    )
    
    if ($Verbose) {
        $testArgs += @("--verbosity", "detailed")
    }
    
    & dotnet $testArgs
    
    if ($LASTEXITCODE -eq 0) {
        Write-Success "✅ Performance tests passed"
    } else {
        Write-Warning "⚠️ Performance tests had issues (check logs)"
        return $false
    }
    
    return $true
}

function Run-FrontendTests {
    Write-Info "🔧 Running frontend tests..."
    
    Push-Location frontend
    try {
        # Run TypeScript checks
        npm run check
        if ($LASTEXITCODE -ne 0) {
            Write-Error "❌ Frontend type checks failed"
            return $false
        }
        
        # Run tests (if test script exists)
        $packageJson = Get-Content "package.json" | ConvertFrom-Json
        if ($packageJson.scripts.PSObject.Properties.Name -contains "test") {
            npm test
            if ($LASTEXITCODE -ne 0) {
                Write-Error "❌ Frontend tests failed"
                return $false
            }
        } else {
            Write-Warning "⚠️ No frontend test script found"
        }
        
        Write-Success "✅ Frontend tests passed"
        return $true
    } finally {
        Pop-Location
    }
}

function Run-PythonTests {
    Write-Info "🔧 Running Python tests..."
    
    Push-Location scraper_service
    try {
        # Install test dependencies
        pip install pytest pytest-asyncio pytest-cov
        
        # Run tests
        $testArgs = @(
            "testing/",
            "-v"
        )
        
        if ($Coverage) {
            $testArgs += @(
                "--cov=.",
                "--cov-report=xml:../$OutputPath/python-coverage.xml"
            )
        }
        
        $testArgs += @("--junit-xml=../$OutputPath/python-tests.xml")
        
        & pytest $testArgs
        
        if ($LASTEXITCODE -eq 0) {
            Write-Success "✅ Python tests passed"
            return $true
        } else {
            Write-Error "❌ Python tests failed"
            return $false
        }
    } finally {
        Pop-Location
    }
}

function Run-ProductionReadinessTests {
    Write-Info "🔧 Running production readiness tests..."
    
    $testArgs = @(
        "test",
        "Tests/Production/",
        "--configuration", "Release",
        "--logger", "trx;LogFileName=production-readiness.trx",
        "--results-directory", $OutputPath
    )
    
    if ($Verbose) {
        $testArgs += @("--verbosity", "detailed")
    }
    
    & dotnet $testArgs
    
    if ($LASTEXITCODE -eq 0) {
        Write-Success "✅ Production readiness tests passed"
    } else {
        Write-Warning "⚠️ Production readiness tests had issues"
        return $false
    }
    
    return $true
}

function Run-SignalRTests {
    Write-Info "🔧 Running SignalR integration tests..."
    
    $testArgs = @(
        "test",
        "Tests/SignalR/",
        "--configuration", "Release",
        "--logger", "trx;LogFileName=signalr-tests.trx",
        "--results-directory", $OutputPath
    )
    
    if ($Verbose) {
        $testArgs += @("--verbosity", "detailed")
    }
    
    & dotnet $testArgs
    
    if ($LASTEXITCODE -eq 0) {
        Write-Success "✅ SignalR tests passed"
    } else {
        Write-Error "❌ SignalR tests failed"
        return $false
    }
    
    return $true
}

function Generate-TestReport {
    Write-Info "🔧 Generating test report..."
    
    $reportPath = Join-Path $OutputPath "test-report.html"
    $summaryPath = Join-Path $OutputPath "test-summary.md"
    
    # Create summary
    $summary = @"
# SailNexus Test Execution Summary

**Generated:** $(Get-Date)
**Test Suite:** $TestSuite
**Output Path:** $OutputPath

## Test Results

"@
    
    # Add detailed results based on what was run
    $testFiles = Get-ChildItem -Path $OutputPath -Filter "*.trx" -ErrorAction SilentlyContinue
    
    foreach ($file in $testFiles) {
        $testName = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
        $summary += "- **$testName**: Generated`n"
    }
    
    $summary += @"

## Coverage Reports

"@
    
    $coverageFiles = Get-ChildItem -Path $OutputPath -Filter "*coverage*" -ErrorAction SilentlyContinue
    
    if ($coverageFiles) {
        foreach ($file in $coverageFiles) {
            $summary += "- $($file.Name)`n"
        }
    } else {
        $summary += "- No coverage reports generated`n"
    }
    
    $summary += @"

## Files Generated

"@
    
    $allFiles = Get-ChildItem -Path $OutputPath -ErrorAction SilentlyContinue
    foreach ($file in $allFiles) {
        $summary += "- $($file.Name) ($([math]::Round($file.Length / 1KB, 2)) KB)`n"
    }
    
    $summary | Out-File -FilePath $summaryPath -Encoding UTF8
    
    Write-Success "✅ Test report generated: $summaryPath"
    Write-Info "📁 Test results location: $OutputPath"
}

function Show-TestResults {
    Write-Info "📊 Test Execution Summary"
    Write-Info "========================="
    
    $testFiles = Get-ChildItem -Path $OutputPath -Filter "*.trx" -ErrorAction SilentlyContinue
    
    if ($testFiles.Count -eq 0) {
        Write-Warning "⚠️ No test result files found"
        return
    }
    
    foreach ($file in $testFiles) {
        $testName = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
        $size = [math]::Round($file.Length / 1KB, 2)
        Write-Info "📋 $testName ($size KB)"
    }
    
    Write-Info ""
    Write-Info "🔍 For detailed results, check files in: $OutputPath"
    
    # Show summary file if exists
    $summaryPath = Join-Path $OutputPath "test-summary.md"
    if (Test-Path $summaryPath) {
        Write-Info "📄 Summary report: $summaryPath"
    }
}

# Main execution logic
try {
    Write-Info "🚀 SailNexus Test Runner"
    Write-Info "=================================="
    Write-Info "Test Suite: $TestSuite"
    Write-Info "Output Path: $OutputPath"
    Write-Info "Coverage: $Coverage"
    Write-Info "Parallel: $Parallel"
    Write-Info ""
    
    Test-Prerequisites
    Initialize-TestEnvironment
    
    $results = @{}
    $overallSuccess = $true
    
    # Build application unless skipped
    if (!$SkipBuild) {
        Build-Application
    }
    
    # Execute tests based on suite selection
    switch ($TestSuite) {
        "All" {
            $results["Unit"] = Run-UnitTests
            $results["Integration"] = Run-IntegrationTests
            $results["SignalR"] = Run-SignalRTests
            $results["Performance"] = Run-PerformanceTests
            $results["Frontend"] = Run-FrontendTests
            $results["Python"] = Run-PythonTests
            $results["Production"] = Run-ProductionReadinessTests
        }
        "Unit" {
            $results["Unit"] = Run-UnitTests
        }
        "Integration" {
            $results["Integration"] = Run-IntegrationTests
            $results["SignalR"] = Run-SignalRTests
        }
        "Performance" {
            $results["Performance"] = Run-PerformanceTests
        }
        "Frontend" {
            $results["Frontend"] = Run-FrontendTests
        }
        "Python" {
            $results["Python"] = Run-PythonTests
        }
        "Production" {
            $results["Production"] = Run-ProductionReadinessTests
        }
        "Quick" {
            $results["Unit"] = Run-UnitTests
            $results["Frontend"] = Run-FrontendTests
        }
    }
    
    # Check overall results
    foreach ($result in $results.Values) {
        if (!$result) {
            $overallSuccess = $false
        }
    }
    
    # Generate reports
    Generate-TestReport
    Show-TestResults
    
    # Final status
    Write-Info ""
    Write-Info "🏁 Test Execution Complete"
    Write-Info "==========================="
    
    foreach ($testType in $results.Keys) {
        $status = if ($results[$testType]) { "✅ PASSED" } else { "❌ FAILED" }
        Write-Info "$testType : $status"
    }
    
    if ($overallSuccess) {
        Write-Success ""
        Write-Success "🎉 ALL TESTS PASSED!"
        Write-Success "The SailNexus system is ready for deployment."
        exit 0
    } else {
        Write-Error ""
        Write-Error "💥 SOME TESTS FAILED!"
        Write-Error "Please review the test results and fix issues before deployment."
        exit 1
    }
    
} catch {
    Write-Error "💥 Test execution failed with error: $($_.Exception.Message)"
    Write-Error "Stack trace: $($_.ScriptStackTrace)"
    exit 1
}