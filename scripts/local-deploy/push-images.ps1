<#
.SYNOPSIS
  Build Docker images locally and push to GHCR.

.DESCRIPTION
  Replaces the GitHub Actions CI/CD build-and-push step when Actions credits
  are exhausted. Builds backend and/or scraper images, tags them with :latest
  and :sha, and pushes to ghcr.io. Watchtower on the server will pick up the
  new images automatically (typically within 5 minutes).

.PARAMETER Backend
  Only build and push the backend image.

.PARAMETER Scraper
  Only build and push the scraper image.

.PARAMETER NoPush
  Build images locally but skip pushing to GHCR. Useful for testing builds.

.PARAMETER Force
  Skip the confirmation prompt.

.EXAMPLE
  .\push-images.ps1
  .\push-images.ps1 -Backend
  .\push-images.ps1 -Scraper -NoPush
  .\push-images.ps1 -Force
#>
param(
  [switch]$Backend,
  [switch]$Scraper,
  [switch]$NoPush,
  [switch]$Force
)

$ErrorActionPreference = "Continue"

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
function Write-Step  { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }
function Write-Ok    { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Green }
function Write-Warn  { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Yellow }
function Write-Err   { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Red }

function Read-EnvValue {
  param([string]$Path, [string]$Key)
  if (-not (Test-Path $Path)) { return "" }
  foreach ($line in (Get-Content $Path -Encoding UTF8)) {
    $trimmed = $line.Trim()
    if (-not $trimmed -or $trimmed.StartsWith("#")) { continue }
    $idx = $trimmed.IndexOf("=")
    if ($idx -le 0) { continue }
    $k = $trimmed.Substring(0, $idx).Trim()
    $v = $trimmed.Substring($idx + 1).Trim()
    if (($v.StartsWith('"') -and $v.EndsWith('"')) -or ($v.StartsWith("'") -and $v.EndsWith("'"))) {
      $v = $v.Substring(1, $v.Length - 2)
    }
    if ($k -eq $Key) { return $v }
  }
  return ""
}

try {

$scriptDir  = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
$envFile    = Join-Path $projectDir ".env"

# If neither -Backend nor -Scraper specified, build both
$buildBackend = $Backend -or (-not $Backend -and -not $Scraper)
$buildScraper = $Scraper -or (-not $Backend -and -not $Scraper)

# ---------------------------------------------------------------------------
# Banner
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "  ==============================================" -ForegroundColor Cyan
Write-Host "      SailboatNexus Push Images to GHCR" -ForegroundColor Cyan
Write-Host "  ==============================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# Read config
# ---------------------------------------------------------------------------
Write-Step "Reading configuration"

if (-not (Test-Path $envFile)) {
  throw ".env file not found: $envFile - Create it with GITHUB_USERNAME and GITHUB_PAT."
}

$ghcrUser = Read-EnvValue $envFile "GITHUB_USERNAME"
$ghcrPat  = Read-EnvValue $envFile "GITHUB_PAT"

if (-not $ghcrUser) { throw "GITHUB_USERNAME not set in .env" }
if (-not $ghcrPat)  { throw "GITHUB_PAT not set in .env" }

# Read build args (same defaults as deploy-local.yml)
$viteApiUrl     = Read-EnvValue $envFile "VITE_PUBLIC_API_URL"
$viteImageUrl   = Read-EnvValue $envFile "VITE_IMAGE_SERVICE_URL"
if (-not $viteImageUrl) { $viteImageUrl = "/images" }

$ghcrUserLower  = $ghcrUser.ToLower()
$backendImage   = "ghcr.io/$ghcrUserLower/sailnexus-backend"
$scraperImage   = "ghcr.io/$ghcrUserLower/sailnexus-scraper"

Write-Ok "GHCR user:    $ghcrUser"
Write-Ok "Backend image: $backendImage"
Write-Ok "Scraper image: $scraperImage"

# ---------------------------------------------------------------------------
# Verify Docker is running
# ---------------------------------------------------------------------------
Write-Step "Checking Docker"

docker info > $null 2>&1
if ($LASTEXITCODE -ne 0) {
  throw "Docker is not running. Start Docker Desktop and try again."
}
Write-Ok "Docker is running"

# ---------------------------------------------------------------------------
# Login to GHCR
# ---------------------------------------------------------------------------
Write-Step "Logging into GHCR"

$ghcrPat | docker login ghcr.io -u $ghcrUser --password-stdin 2>&1 | ForEach-Object {
  if ($_ -match "Login Succeeded") {
    Write-Ok "GHCR login successful"
  } elseif ($_ -match "error|denied|unauthorized") {
    throw "GHCR login failed: $_"
  }
}

# ---------------------------------------------------------------------------
# Get git SHA for tagging
# ---------------------------------------------------------------------------
Write-Step "Reading git info"

Push-Location $projectDir
try {
  $gitSha = git rev-parse --short HEAD 2>$null
  if ($LASTEXITCODE -ne 0) { throw "Failed to get git SHA. Not a git repository?" }
  $gitBranch = git rev-parse --abbrev-ref HEAD 2>$null
  $gitDirty  = git status --porcelain 2>$null
} finally {
  Pop-Location
}

Write-Ok "Branch: $gitBranch"
Write-Ok "SHA:    $gitSha"
if ($gitDirty) {
  Write-Warn "Working tree has uncommitted changes"
}

# ---------------------------------------------------------------------------
# Confirmation
# ---------------------------------------------------------------------------
if (-not $Force) {
  Write-Host ""
  Write-Host "  This will:" -ForegroundColor Yellow
  if ($buildBackend) {
    Write-Host "    - Build backend image  ($backendImage`:latest, :$gitSha)"
  }
  if ($buildScraper) {
    Write-Host "    - Build scraper image  ($scraperImage`:latest, :$gitSha)"
  }
  if ($NoPush) {
    Write-Host "    - LOCAL BUILD ONLY (no push)" -ForegroundColor Yellow
  } else {
    Write-Host "    - Push images to GHCR"
    Write-Host "    - Watchtower will auto-deploy within ~5 minutes"
  }
  Write-Host ""
  $reply = Read-Host "  Continue? (y/N)"
  if ($reply -notmatch "^[Yy]") { Write-Warn "Cancelled by user."; return }
}

# ---------------------------------------------------------------------------
# Build backend image
# ---------------------------------------------------------------------------
if ($buildBackend) {
  Write-Step "Building backend image"
  Write-Host "     Context: $projectDir" -ForegroundColor Gray
  Write-Host "     Dockerfile: $projectDir\Dockerfile" -ForegroundColor Gray
  Write-Host "     VITE_PUBLIC_API_URL=$viteApiUrl" -ForegroundColor Gray
  Write-Host "     VITE_IMAGE_SERVICE_URL=$viteImageUrl" -ForegroundColor Gray

  $backendTags = @(
    "-t", "${backendImage}:latest",
    "-t", "${backendImage}:${gitSha}"
  )

  & docker build `
    @backendTags `
    --build-arg "VITE_PUBLIC_API_URL=$viteApiUrl" `
    --build-arg "VITE_IMAGE_SERVICE_URL=$viteImageUrl" `
    -f "$projectDir/Dockerfile" `
    "$projectDir"

  if ($LASTEXITCODE -ne 0) { throw "Backend image build failed (exit code $LASTEXITCODE)" }
  Write-Ok "Backend image built successfully"
}

# ---------------------------------------------------------------------------
# Build scraper image
# ---------------------------------------------------------------------------
if ($buildScraper) {
  Write-Step "Building scraper image"
  Write-Host "     Context: $projectDir\scraper_service" -ForegroundColor Gray
  Write-Host "     Dockerfile: $projectDir\scraper_service\Dockerfile" -ForegroundColor Gray

  $scraperTags = @(
    "-t", "${scraperImage}:latest",
    "-t", "${scraperImage}:${gitSha}"
  )

  & docker build `
    @scraperTags `
    -f "$projectDir/scraper_service/Dockerfile" `
    "$projectDir/scraper_service"

  if ($LASTEXITCODE -ne 0) { throw "Scraper image build failed (exit code $LASTEXITCODE)" }
  Write-Ok "Scraper image built successfully"
}

# ---------------------------------------------------------------------------
# Push images to GHCR
# ---------------------------------------------------------------------------
if (-not $NoPush) {
  Write-Step "Pushing images to GHCR"

  if ($buildBackend) {
    Write-Host "     Pushing ${backendImage}:latest ..."
    docker push "${backendImage}:latest"
    if ($LASTEXITCODE -ne 0) { throw "Failed to push ${backendImage}:latest" }
    Write-Ok "Pushed ${backendImage}:latest"

    Write-Host "     Pushing ${backendImage}:${gitSha} ..."
    docker push "${backendImage}:${gitSha}"
    if ($LASTEXITCODE -ne 0) { throw "Failed to push ${backendImage}:${gitSha}" }
    Write-Ok "Pushed ${backendImage}:${gitSha}"
  }

  if ($buildScraper) {
    Write-Host "     Pushing ${scraperImage}:latest ..."
    docker push "${scraperImage}:latest"
    if ($LASTEXITCODE -ne 0) { throw "Failed to push ${scraperImage}:latest" }
    Write-Ok "Pushed ${scraperImage}:latest"

    Write-Host "     Pushing ${scraperImage}:${gitSha} ..."
    docker push "${scraperImage}:${gitSha}"
    if ($LASTEXITCODE -ne 0) { throw "Failed to push ${scraperImage}:${gitSha}" }
    Write-Ok "Pushed ${scraperImage}:${gitSha}"
  }
} else {
  Write-Step "Skipping push (--NoPush)"
  Write-Warn "Images built locally but NOT pushed to GHCR"
}

# ---------------------------------------------------------------------------
# Summary
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "  ==============================================" -ForegroundColor Green
if ($NoPush) {
  Write-Host "      Build Complete (local only)" -ForegroundColor Green
} else {
  Write-Host "      Build & Push Complete!" -ForegroundColor Green
}
Write-Host "  ==============================================" -ForegroundColor Green
Write-Host ""

if ($buildBackend) {
  Write-Host "  Backend:  ${backendImage}:latest" -ForegroundColor Gray
  Write-Host "            ${backendImage}:${gitSha}" -ForegroundColor Gray
}
if ($buildScraper) {
  Write-Host "  Scraper:  ${scraperImage}:latest" -ForegroundColor Gray
  Write-Host "            ${scraperImage}:${gitSha}" -ForegroundColor Gray
}
Write-Host ""

if (-not $NoPush) {
  Write-Host "  Watchtower will auto-deploy within ~5 minutes." -ForegroundColor Cyan
  Write-Host "  Or run redeploy.ps1 on the server for immediate deployment." -ForegroundColor Gray
}
Write-Host ""

# ---------------------------------------------------------------------------
} catch {
  Write-Host ""
  Write-Host "  ==============================================" -ForegroundColor Red
  Write-Host "  ERROR: $($_.Exception.Message)" -ForegroundColor Red
  Write-Host "  ==============================================" -ForegroundColor Red
  Write-Host ""
  Write-Host "  At: $($_.InvocationInfo.ScriptName):$($_.InvocationInfo.ScriptLineNumber)" -ForegroundColor DarkRed
  Write-Host "  $($_.InvocationInfo.Line.Trim())" -ForegroundColor DarkRed
  Write-Host ""
} finally {
  Write-Host "  Press Enter to exit..." -ForegroundColor DarkGray
  Read-Host | Out-Null
}
