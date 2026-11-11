<#
.SYNOPSIS
  Pulls latest code and redeploys SailNexus on Windows Server.

.DESCRIPTION
  Windows-native equivalent of update.sh. Handles:
    1. Pre-flight checks (git status, remote changes)
    2. .env template sync (adds new keys without overwriting)
    3. Git pull
    4. Docker compose rebuild
    5. Health checks

.PARAMETER NoBackup
  Skip pre-update backup.

.PARAMETER Force
  Skip confirmation prompts.

.PARAMETER SkipEnvSync
  Skip the .env template sync step.

.EXAMPLE
  .\update.ps1
  .\update.ps1 -Force -NoBackup
#>
param(
  [switch]$NoBackup,
  [switch]$Force,
  [switch]$SkipEnvSync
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
Write-Host "      SailboatNexus Update (Windows)" -ForegroundColor Cyan
Write-Host "  ==============================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# Pre-flight
# ---------------------------------------------------------------------------
Write-Step "Pre-flight checks"

Push-Location $projectDir
try {
  $isGit = git rev-parse --is-inside-work-tree 2>$null
  if ($LASTEXITCODE -ne 0) {
    throw "Not a git repository at $projectDir"
  }

  $dirty = git status --porcelain 2>$null
  if ($dirty) {
    Write-Warn "Uncommitted changes detected:"
    git status --short
    if (-not $Force) {
      $reply = Read-Host "  Continue anyway? (y/N)"
      if ($reply -notmatch "^[Yy]") { Write-Warn "Cancelled by user."; return }
    }
  }

  $currentCommit = git rev-parse --short HEAD
  git fetch origin main 2>$null
  if ($LASTEXITCODE -ne 0) { git fetch origin master 2>$null }
  $remoteCommit = git rev-parse --short origin/main 2>$null
  if ($LASTEXITCODE -ne 0) { $remoteCommit = git rev-parse --short origin/master 2>$null }

  Write-Ok "Current: $currentCommit"
  Write-Ok "Remote:  $remoteCommit"

  if ($currentCommit -eq $remoteCommit) {
    Write-Ok "Already up to date!"
    return
  }

  # ---------------------------------------------------------------------------
  # Confirmation
  # ---------------------------------------------------------------------------
  if (-not $Force) {
    Write-Host ""
    Write-Host "  This will:" -ForegroundColor Yellow
    Write-Host "    1. Sync .env with latest template (preserving your values)"
    Write-Host "    2. Pull latest code from git"
    Write-Host "    3. Rebuild and restart all containers"
    Write-Host ""
    $reply = Read-Host "  Continue? (y/N)"
    if ($reply -notmatch "^[Yy]") { Write-Warn "Cancelled by user."; return }
  }

  # ---------------------------------------------------------------------------
  # .env template sync
  # ---------------------------------------------------------------------------
  if (-not $SkipEnvSync) {
    Write-Step "Syncing .env template"
    $updateEnvScript = Join-Path $scriptDir "..\secrets\update-env.ps1"
    if (Test-Path $updateEnvScript) {
      & $updateEnvScript -EnvFile $envFile
    } else {
      Write-Warn "update-env.ps1 not found, skipping env sync"
    }
  }

  # ---------------------------------------------------------------------------
  # Backup
  # ---------------------------------------------------------------------------
  if (-not $NoBackup) {
    Write-Step "Creating backup"
    $backupScript = Join-Path $scriptDir "backup.ps1"
    if (Test-Path $backupScript) {
      & $backupScript -Quick
    } else {
      Write-Warn "No backup.ps1 found - skipping backup"
    }
  }

  # ---------------------------------------------------------------------------
  # Pull latest
  # ---------------------------------------------------------------------------
  Write-Step "Pulling latest code"
  git stash 2>$null
  git pull origin main 2>$null
  if ($LASTEXITCODE -ne 0) { git pull origin master 2>$null }
  git stash pop 2>$null

  $newCommit = git rev-parse --short HEAD
  Write-Ok "Updated to: $newCommit"

  Write-Host ""
  Write-Host "  Changes:" -ForegroundColor Gray
  git log --oneline "$currentCommit..$newCommit" | Select-Object -First 10 | ForEach-Object { Write-Host "    $_" }

  # ---------------------------------------------------------------------------
  # Rebuild containers
  # ---------------------------------------------------------------------------
  Write-Step "Pulling container images"
  Invoke-Compose @("pull", "--ignore-pull-failures")

  Write-Step "Rebuilding containers"
  Invoke-Compose @("up", "-d", "--build")

  # ---------------------------------------------------------------------------
  # Wait for health
  # ---------------------------------------------------------------------------
  Write-Step "Waiting for services to be healthy"

  $services = @(
    @{ Name="sailnexus-sqlserver"; Timeout=180 }
    @{ Name="sailnexus-redis";     Timeout=60 }
    @{ Name="sailnexus-backend";   Timeout=180 }
    @{ Name="sailnexus-scraper";   Timeout=120 }
  )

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
        break
      }

      Start-Sleep -Seconds 5
      $elapsed += 5
    }
    if ($elapsed -ge $svc.Timeout) {
      Write-Host " timeout after $($svc.Timeout)s" -ForegroundColor Yellow
    }
  }

  # ---------------------------------------------------------------------------
  # Done
  # ---------------------------------------------------------------------------
  Write-Host ""
  Write-Host "  ==============================================" -ForegroundColor Green
  Write-Host "      Update Complete!" -ForegroundColor Green
  Write-Host "  ==============================================" -ForegroundColor Green
  Write-Host ""
  Write-Host "  $currentCommit -> $newCommit"
  Write-Host ""
  Write-Host "  Rollback:" -ForegroundColor Gray
  Write-Host "    git checkout $currentCommit" -ForegroundColor Gray
  Write-Host "    docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d --build" -ForegroundColor Gray
  Write-Host ""
}
finally {
  Pop-Location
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
