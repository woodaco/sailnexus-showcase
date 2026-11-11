<#
.SYNOPSIS
  Quick redeploy of SailNexus containers on Windows Server.

.DESCRIPTION
  Automates the manual redeploy workflow:
    1. Stop and remove application containers (backend, scraper, watchtower)
    2. Log into GHCR using credentials from .env
    3. Pull latest images
    4. Tear down and recreate all containers
    5. Wait for health checks
    6. Tail backend logs (optional)

.PARAMETER Force
  Skip confirmation prompts.

.PARAMETER NoLogs
  Skip tailing backend logs at the end.

.PARAMETER Full
  Also recreate infrastructure containers (sqlserver, redis, qdrant, flaresolverr).
  By default only app containers are cycled.

.EXAMPLE
  .\redeploy.ps1
  .\redeploy.ps1 -Force
  .\redeploy.ps1 -Force -NoLogs
  .\redeploy.ps1 -Force -Full
#>
param(
  [switch]$Force,
  [switch]$NoLogs,
  [switch]$Full
)

$ErrorActionPreference = "Continue"

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
function Write-Step  { param([string]$Msg) Write-Host "`n  >> $Msg" -ForegroundColor Cyan }
function Write-Ok    { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Green }
function Write-Warn  { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Yellow }
function Write-Err   { param([string]$Msg) Write-Host "     $Msg" -ForegroundColor Red }

function Invoke-Compose {
  param([string[]]$ComposeArgs)
  $allArgs = @()
  if (Test-Path $composeVars) { $allArgs += "--env-file"; $allArgs += $composeVars }
  if (Test-Path $envFile)     { $allArgs += "--env-file"; $allArgs += $envFile }
  $allArgs += "-f"; $allArgs += $composeFile
  $allArgs += $ComposeArgs
  & docker compose @allArgs
  if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) {
    throw "docker compose $($ComposeArgs -join ' ') failed (exit code $LASTEXITCODE)"
  }
}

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

$scriptDir   = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir  = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
$composeFile = Join-Path $projectDir "docker-compose.local.yml"
$envFile     = Join-Path $projectDir ".env"
$composeVars = Join-Path $projectDir "config\local-deploy.env"

# ---------------------------------------------------------------------------
# Banner
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "  ==============================================" -ForegroundColor Cyan
Write-Host "      SailboatNexus Redeploy (Windows)" -ForegroundColor Cyan
Write-Host "  ==============================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# Validate prerequisites
# ---------------------------------------------------------------------------
Write-Step "Checking prerequisites"

if (-not (Test-Path $composeFile)) {
  throw "Compose file not found: $composeFile"
}

if (-not (Test-Path $envFile)) {
  throw ".env file not found: $envFile - Run scripts\secrets\update-env.ps1 first."
}

# Read GHCR credentials from env files
$ghcrUser = Read-EnvValue $envFile "GITHUB_USERNAME"
if (-not $ghcrUser) { $ghcrUser = Read-EnvValue $composeVars "GITHUB_USERNAME" }
$ghcrPat = Read-EnvValue $envFile "GITHUB_PAT"

if (-not $ghcrUser) {
  Write-Warn "GITHUB_USERNAME not set in .env or config/local-deploy.env"
}
if (-not $ghcrPat) {
  Write-Warn "GITHUB_PAT not set in .env - GHCR pull may fail for private images"
}

Write-Ok "Compose file: $composeFile"
Write-Ok "Environment:  $envFile"
if ($ghcrUser) { Write-Ok "GHCR user:    $ghcrUser" }

# ---------------------------------------------------------------------------
# Confirmation
# ---------------------------------------------------------------------------
if (-not $Force) {
  Write-Host ""
  Write-Host "  This will:" -ForegroundColor Yellow
  Write-Host "    1. Stop and remove app containers (backend, scraper, watchtower)"
  Write-Host "    2. Log into GHCR (ghcr.io)"
  Write-Host "    3. Pull latest images"
  if ($Full) {
    Write-Host "    4. Tear down ALL containers (including DB, Redis) and recreate" -ForegroundColor Red
  } else {
    Write-Host "    4. Recreate containers (data volumes preserved)"
  }
  Write-Host "    5. Wait for health checks"
  if (-not $NoLogs) {
    Write-Host "    6. Tail backend logs (Ctrl+C to stop)"
  }
  Write-Host ""
  $reply = Read-Host "  Continue? (y/N)"
  if ($reply -notmatch "^[Yy]") { Write-Warn "Cancelled by user."; return }
}

# ---------------------------------------------------------------------------
# Step 1: Stop app containers
# ---------------------------------------------------------------------------
Write-Step "Stopping application containers"

$appContainers = @("sailnexus-backend", "sailnexus-scraper", "sailnexus-watchtower")
foreach ($container in $appContainers) {
  $running = docker ps -q -f "name=$container" 2>$null
  if ($running) {
    Write-Host "     Stopping $container..." -NoNewline
    docker stop $container 2>$null | Out-Null
    docker rm $container 2>$null | Out-Null
    Write-Host " done" -ForegroundColor Green
  } else {
    $exists = docker ps -aq -f "name=$container" 2>$null
    if ($exists) {
      docker rm $container 2>$null | Out-Null
      Write-Ok "$container removed (was stopped)"
    } else {
      Write-Ok "$container not running"
    }
  }
}

# ---------------------------------------------------------------------------
# Step 2: GHCR login
# ---------------------------------------------------------------------------
Write-Step "Logging into GHCR"

if ($ghcrUser -and $ghcrPat) {
  $ghcrPat | docker login ghcr.io -u $ghcrUser --password-stdin 2>&1 | ForEach-Object {
    if ($_ -match "Login Succeeded") {
      Write-Ok "GHCR login successful"
    } elseif ($_ -match "error|denied|unauthorized") {
      Write-Err "GHCR login failed: $_"
    }
  }
} else {
  Write-Warn "Skipping GHCR login (missing GITHUB_USERNAME or GITHUB_PAT)"
  Write-Warn "Pull will only work for public images"
}

# ---------------------------------------------------------------------------
# Step 3: Pull latest images
# ---------------------------------------------------------------------------
Write-Step "Pulling latest images"

Invoke-Compose @("pull", "--ignore-pull-failures")

Write-Ok "Image pull complete"

# ---------------------------------------------------------------------------
# Step 4: Recreate containers
# ---------------------------------------------------------------------------
if ($Full) {
  Write-Step "Tearing down all containers (full redeploy)"
  Invoke-Compose @("down", "-v")
} else {
  Write-Step "Recreating containers"
  Invoke-Compose @("down")
}

Write-Step "Starting containers"
Invoke-Compose @("up", "-d")

# ---------------------------------------------------------------------------
# Step 5: Health checks
# ---------------------------------------------------------------------------
Write-Step "Waiting for services to be healthy"

$services = @(
  @{ Name="sailnexus-sqlserver"; Timeout=180 }
  @{ Name="sailnexus-redis";     Timeout=60 }
  @{ Name="sailnexus-backend";   Timeout=180 }
  @{ Name="sailnexus-scraper";   Timeout=120 }
)

$allHealthy = $true
foreach ($svc in $services) {
  $elapsed = 0
  Write-Host "     $($svc.Name)..." -NoNewline
  while ($elapsed -lt $svc.Timeout) {
    $health = docker inspect --format '{{.State.Health.Status}}' $svc.Name 2>$null
    $status = docker inspect --format '{{.State.Status}}' $svc.Name 2>$null

    if ($health -eq "healthy") {
      Write-Host " healthy (${elapsed}s)" -ForegroundColor Green
      break
    }
    if ($status -eq "running" -and (-not $health -or $health -eq "none" -or $health -eq "")) {
      Write-Host " running (${elapsed}s)" -ForegroundColor Green
      break
    }
    if ($health -eq "unhealthy") {
      Write-Host " UNHEALTHY" -ForegroundColor Red
      $allHealthy = $false
      break
    }

    Start-Sleep -Seconds 5
    $elapsed += 5
  }
  if ($elapsed -ge $svc.Timeout) {
    Write-Host " timeout after $($svc.Timeout)s" -ForegroundColor Yellow
    $allHealthy = $false
  }
}

# ---------------------------------------------------------------------------
# Done
# ---------------------------------------------------------------------------
Write-Host ""
if ($allHealthy) {
  Write-Host "  ==============================================" -ForegroundColor Green
  Write-Host "      Redeploy Complete!" -ForegroundColor Green
  Write-Host "  ==============================================" -ForegroundColor Green
} else {
  Write-Host "  ==============================================" -ForegroundColor Yellow
  Write-Host "      Redeploy Complete (with warnings)" -ForegroundColor Yellow
  Write-Host "  ==============================================" -ForegroundColor Yellow
  Write-Host ""
  Write-Host "  Check unhealthy services:" -ForegroundColor Yellow
  Write-Host "    docker logs sailnexus-backend" -ForegroundColor Gray
  Write-Host "    docker logs sailnexus-scraper" -ForegroundColor Gray
}
Write-Host ""
Write-Host "  Running containers:" -ForegroundColor Gray
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" --filter "name=sailboatnexus" --filter "name=sailnexus"
Write-Host ""

# ---------------------------------------------------------------------------
# Step 6: Tail logs (optional)
# ---------------------------------------------------------------------------
if (-not $NoLogs) {
  Write-Host "  Tailing backend logs (Ctrl+C to stop)..." -ForegroundColor Cyan
  Write-Host ""
  docker logs -f sailnexus-backend
}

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
