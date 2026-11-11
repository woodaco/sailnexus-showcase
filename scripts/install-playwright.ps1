# Install Playwright browsers for E2E testing.
#
# Usage:
#   .\scripts\install-playwright.ps1              # Install all browsers
#   .\scripts\install-playwright.ps1 -Browser chromium  # Install specific browser
#   .\scripts\install-playwright.ps1 -Verify      # Only verify installation
#
# Prerequisites: .NET 9 SDK; project has Microsoft.Playwright NuGet package.

param(
    [ValidateSet("chromium", "firefox", "webkit", "all")]
    [string]$Browser = "all",
    [switch]$Verify,
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)

Write-Host "SailNexus Playwright Installation" -ForegroundColor Cyan

# Change to project root
Push-Location $ProjectRoot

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

function Write-Success {
    param([string]$Message)
    Write-Host "SUCCESS: $Message" -ForegroundColor Green
}

function Get-PlaywrightCLIPath {
    # Find the Playwright CLI path from the NuGet cache
    $userProfile = [Environment]::GetFolderPath("UserProfile")
    $nugetPath = Join-Path $userProfile ".nuget\packages\microsoft.playwright"

    if (-not (Test-Path $nugetPath)) {
        return $null
    }

    # Get the latest installed version
    $versions = Get-ChildItem $nugetPath -Directory | Sort-Object { [version]$_.Name } -Descending
    if ($versions.Count -eq 0) {
        return $null
    }

    $latestVersion = $versions[0].FullName
    $playwrightPath = Join-Path $latestVersion ".playwright\node\win32_x64\playwright.cmd"

    # Also check for the netstandard2.0 path
    if (-not (Test-Path $playwrightPath)) {
        $playwrightPath = Join-Path $latestVersion "buildTransitive\netstandard2.0\playwright.ps1"
    }

    if (Test-Path $playwrightPath) {
        return $playwrightPath
    }

    return $null
}

function Get-PlaywrightDriverPath {
    # Find playwright driver using pwsh command
    $userProfile = [Environment]::GetFolderPath("UserProfile")
    $playwrightDriverDir = Join-Path $userProfile "AppData\Local\ms-playwright"
    return $playwrightDriverDir
}

function Test-BrowserInstalled {
    param([string]$BrowserName)

    $driverDir = Get-PlaywrightDriverPath
    if (-not (Test-Path $driverDir)) {
        return $false
    }

    # Check for browser directories
    $browserDirs = Get-ChildItem $driverDir -Directory -ErrorAction SilentlyContinue
    foreach ($dir in $browserDirs) {
        if ($dir.Name -like "$BrowserName*") {
            return $true
        }
    }

    return $false
}

function Get-InstalledBrowsers {
    $driverDir = Get-PlaywrightDriverPath
    $browsers = @()

    if (Test-Path $driverDir) {
        $browserDirs = Get-ChildItem $driverDir -Directory -ErrorAction SilentlyContinue
        foreach ($dir in $browserDirs) {
            $browsers += $dir.Name
        }
    }

    return $browsers
}

function Install-PlaywrightBrowsers {
    param(
        [string]$BrowserName = "all",
        [bool]$ForceInstall = $false
    )

    Write-Step "Building project to ensure Playwright package is restored..."

    # First, ensure the project is built (this restores packages)
    dotnet build --configuration Release --verbosity quiet
    if ($LASTEXITCODE -ne 0) {
        Write-Error-Message "Failed to build project. Ensure the solution builds successfully."
        return $false
    }

    Write-Step "Installing Playwright browsers..."

    # Use the playwright install command via pwsh
    # The recommended way is through the build output
    $playwrightScript = Join-Path $ProjectRoot "bin\Release\net9.0\playwright.ps1"

    if (-not (Test-Path $playwrightScript)) {
        # Try Debug path
        $playwrightScript = Join-Path $ProjectRoot "bin\Debug\net9.0\playwright.ps1"
    }

    if (-not (Test-Path $playwrightScript)) {
        Write-Warning-Message "Playwright script not found in bin output. Using dotnet tool approach."

        # Alternative: Use dotnet playwright
        Write-Info "Attempting installation via 'pwsh bin/Debug/net9.0/playwright.ps1 install'..."

        # Build in debug to get the playwright script
        dotnet build --configuration Debug --verbosity quiet
        $playwrightScript = Join-Path $ProjectRoot "bin\Debug\net9.0\playwright.ps1"
    }

    if (Test-Path $playwrightScript) {
        Write-Info "Using Playwright script at: $playwrightScript"

        if ($BrowserName -eq "all") {
            Write-Info "Installing all browsers (chromium, firefox, webkit)..."
            & pwsh -File $playwrightScript install
        }
        else {
            Write-Info "Installing $BrowserName browser..."
            & pwsh -File $playwrightScript install $BrowserName
        }

        $installExitCode = $LASTEXITCODE

        if ($installExitCode -ne 0) {
            Write-Error-Message "Playwright browser installation failed with exit code: $installExitCode"
            return $false
        }

        return $true
    }
    else {
        Write-Error-Message "Could not locate Playwright installation script."
        Write-Info "Please ensure Microsoft.Playwright NuGet package is installed."
        Write-Info "You can also try running: dotnet tool install --global Microsoft.Playwright.CLI"
        return $false
    }
}

function Verify-Installation {
    Write-Step "Verifying Playwright installation..."

    $driverDir = Get-PlaywrightDriverPath

    if (-not (Test-Path $driverDir)) {
        Write-Error-Message "Playwright driver directory not found at: $driverDir"
        return $false
    }

    $installedBrowsers = Get-InstalledBrowsers

    if ($installedBrowsers.Count -eq 0) {
        Write-Error-Message "No browsers installed"
        return $false
    }

    Write-Info "Playwright drivers directory: $driverDir"
    Write-Info "Installed browsers:"

    $hasChromium = $false
    $hasFirefox = $false
    $hasWebkit = $false

    foreach ($browser in $installedBrowsers) {
        Write-Host "   - $browser" -ForegroundColor Cyan
        if ($browser -like "chromium*") { $hasChromium = $true }
        if ($browser -like "firefox*") { $hasFirefox = $true }
        if ($browser -like "webkit*") { $hasWebkit = $true }
    }

    # Verify based on requested browser
    switch ($Browser) {
        "chromium" {
            if (-not $hasChromium) {
                Write-Error-Message "Chromium not installed"
                return $false
            }
        }
        "firefox" {
            if (-not $hasFirefox) {
                Write-Error-Message "Firefox not installed"
                return $false
            }
        }
        "webkit" {
            if (-not $hasWebkit) {
                Write-Error-Message "WebKit not installed"
                return $false
            }
        }
        "all" {
            if (-not $hasChromium) {
                Write-Warning-Message "Chromium not installed"
            }
            if (-not $hasFirefox) {
                Write-Warning-Message "Firefox not installed"
            }
            if (-not $hasWebkit) {
                Write-Warning-Message "WebKit not installed"
            }

            # At minimum, we need chromium for smoke tests
            if (-not $hasChromium) {
                Write-Error-Message "At minimum, Chromium must be installed for E2E tests"
                return $false
            }
        }
    }

    Write-Success "Playwright installation verified successfully"
    return $true
}

# Main execution
try {
    if ($Verify) {
        Write-Info "Verification mode - checking existing installation"
        if (Verify-Installation) {
            exit 0
        }
        else {
            exit 1
        }
    }

    # Check if browsers are already installed
    $needsInstall = $Force

    if (-not $Force) {
        switch ($Browser) {
            "chromium" { $needsInstall = -not (Test-BrowserInstalled "chromium") }
            "firefox" { $needsInstall = -not (Test-BrowserInstalled "firefox") }
            "webkit" { $needsInstall = -not (Test-BrowserInstalled "webkit") }
            "all" {
                $needsInstall = (-not (Test-BrowserInstalled "chromium")) -or
                               (-not (Test-BrowserInstalled "firefox")) -or
                               (-not (Test-BrowserInstalled "webkit"))
            }
        }
    }

    if (-not $needsInstall) {
        Write-Info "Browsers already installed. Use -Force to reinstall."
        if (Verify-Installation) {
            exit 0
        }
    }

    # Install browsers
    if (Install-PlaywrightBrowsers -BrowserName $Browser -ForceInstall $Force) {
        Write-Host ""
        if (Verify-Installation) {
            Write-Host "Playwright browsers installed successfully." -ForegroundColor Green
            exit 0
        }
    }

    Write-Host "Playwright installation completed with warnings." -ForegroundColor Yellow
    exit 1
}
catch {
    Write-Error-Message $_.Exception.Message
    exit 1
}
finally {
    Pop-Location
}
