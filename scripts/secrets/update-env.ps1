<#
.SYNOPSIS
  Merges new template keys into an existing .env WITHOUT overwriting current values.

.DESCRIPTION
  Reads your current .env, compares against the canonical template, and:
    - Preserves every existing key/value untouched
    - Adds missing SECRET keys with auto-generated cryptographic values
    - Adds missing OPTIONAL keys with empty values (ready for you to fill in)
    - Creates a timestamped backup before writing
    - Reports exactly what changed

.PARAMETER EnvFile
  Path to the .env file. Defaults to <repo-root>\.env

.PARAMETER DryRun
  Show what would change without writing anything.

.PARAMETER NoBackup
  Skip creating a backup of the existing .env file.

.EXAMPLE
  .\update-env.ps1                     # Update .env in repo root
  .\update-env.ps1 -DryRun             # Preview changes only
  .\update-env.ps1 -EnvFile C:\deploy\.env
#>
param(
  [string]$EnvFile = "",
  [switch]$DryRun,
  [switch]$NoBackup
)

$ErrorActionPreference = "Continue"

try {

# ---------------------------------------------------------------------------
# Resolve paths
# ---------------------------------------------------------------------------
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot  = (Resolve-Path (Join-Path $scriptDir "..\..")).Path

if (-not $EnvFile) {
  $EnvFile = Join-Path $repoRoot ".env"
}

# ---------------------------------------------------------------------------
# Crypto helpers
# ---------------------------------------------------------------------------
function New-SecureAlphaNum {
  param([int]$Length)
  $chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"
  $bytes = New-Object byte[] $Length
  $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
  $rng.GetBytes($bytes)
  $rng.Dispose()
  $sb = New-Object System.Text.StringBuilder
  for ($i = 0; $i -lt $Length; $i++) {
    [void]$sb.Append($chars[$bytes[$i] % $chars.Length])
  }
  return $sb.ToString()
}

function New-SqlPassword {
  $upper   = New-SecureAlphaNum 4 | ForEach-Object { $_.ToUpper() }
  $lower   = New-SecureAlphaNum 4 | ForEach-Object { $_.ToLower() }
  $digits  = -join (1..4 | ForEach-Object { Get-Random -Minimum 0 -Maximum 10 })
  $specials = "!@#%^&*"
  $specialChars = -join (1..4 | ForEach-Object { $specials[(Get-Random -Minimum 0 -Maximum $specials.Length)] })
  $rest    = New-SecureAlphaNum 16
  $all = ($upper + $lower + $digits + $specialChars + $rest).ToCharArray() | Get-Random -Count 32
  return -join $all
}

function Read-EnvFile {
  param([string]$Path)
  $result = [ordered]@{}
  $lines  = @()
  if (-not (Test-Path $Path)) { return @{ Map=$result; Lines=$lines } }

  foreach ($raw in (Get-Content $Path -Encoding UTF8)) {
    $lines += $raw
    $line = $raw.Trim()
    if (-not $line -or $line.StartsWith("#")) { continue }
    if ($line.StartsWith("export ")) { $line = $line.Substring(7).Trim() }
    $idx = $line.IndexOf("=")
    if ($idx -le 0) { continue }
    $k = $line.Substring(0, $idx).Trim()
    $v = $line.Substring($idx + 1).Trim()
    if (($v.StartsWith('"') -and $v.EndsWith('"')) -or ($v.StartsWith("'") -and $v.EndsWith("'"))) {
      $v = $v.Substring(1, $v.Length - 2)
    }
    if ($k) { $result[$k] = $v }
  }
  return @{ Map=$result; Lines=$lines }
}

# ---------------------------------------------------------------------------
# Canonical template
# ---------------------------------------------------------------------------
$template = @(
  @{ Key="SQL_SA_PASSWORD";               Category="Database Credentials";   Type="secret-gen"; Gen={ New-SqlPassword } }
  @{ Key="REDIS_PASSWORD";                Category="Database Credentials";   Type="secret-gen"; Gen={ New-SecureAlphaNum 32 } }
  @{ Key="JWT_SECRET_KEY";                Category="Security Keys";          Type="secret-gen"; Gen={ New-SecureAlphaNum 64 } }
  @{ Key="PYTHON_SCRAPER_API_KEY";        Category="Security Keys";          Type="secret-gen"; Gen={ New-SecureAlphaNum 48 }; MinLength=32 }
  @{ Key="PYTHON_SCRAPER_SIGNING_SECRET"; Category="Security Keys";          Type="secret-gen"; Gen={ New-SecureAlphaNum 72 }; MinLength=64 }

  @{ Key="ADMIN_EMAIL";                   Category="Admin Credentials";      Type="optional";   Default="" }
  @{ Key="ADMIN_PASSWORD";                Category="Admin Credentials";      Type="optional";   Default="" }

  @{ Key="SENDGRID_API_KEY";              Category="Email Configuration";    Type="optional";   Default="" }

  @{ Key="TWILIO_ACCOUNT_SID";            Category="SMS / MFA (Twilio)";     Type="optional";   Default="" }
  @{ Key="TWILIO_AUTH_TOKEN";             Category="SMS / MFA (Twilio)";     Type="optional";   Default="" }

  @{ Key="STRIPE_SECRET_KEY";             Category="Payment (Stripe)";       Type="optional";   Default="" }
  @{ Key="STRIPE_PUBLISHABLE_KEY";        Category="Payment (Stripe)";       Type="optional";   Default="" }
  @{ Key="STRIPE_WEBHOOK_SECRET";         Category="Payment (Stripe)";       Type="optional";   Default="" }

  @{ Key="IPROYAL_USERNAME";              Category="Proxy (IPRoyal)";        Type="optional";   Default="" }
  @{ Key="IPROYAL_PASSWORD";              Category="Proxy (IPRoyal)";        Type="optional";   Default="" }
  @{ Key="IPROYAL_HOST";                  Category="Proxy (IPRoyal)";        Type="default";    Default="geo.iproyal.com" }
  @{ Key="IPROYAL_PORT";                  Category="Proxy (IPRoyal)";        Type="default";    Default="12321" }
  @{ Key="IPROYAL_COUNTRY";              Category="Proxy (IPRoyal)";        Type="default";    Default="us" }

  @{ Key="CLOUDFLARE_TUNNEL_TOKEN";       Category="Deployment";             Type="optional";   Default="" }
  @{ Key="GITHUB_USERNAME";               Category="Deployment";             Type="optional";   Default="" }
  @{ Key="GITHUB_PAT";                    Category="Deployment";             Type="optional";   Default="" }
  @{ Key="DOMAIN_NAME";                   Category="Deployment";             Type="default";    Default="sailboatnexus.com" }
  @{ Key="WATCHTOWER_NOTIFICATION_URL";   Category="Deployment";             Type="optional";   Default="" }

  @{ Key="AMADEUS_API_KEY";               Category="External APIs";          Type="optional";   Default="" }
  @{ Key="BOOKING_API_KEY";               Category="External APIs";          Type="optional";   Default="" }
  @{ Key="EXCHANGE_RATE_API_KEY";         Category="External APIs";          Type="optional";   Default="" }
  @{ Key="GOOGLE_MAPS_API_KEY";           Category="External APIs";          Type="optional";   Default="" }

  @{ Key="AZURE_STORAGE_CONNECTION";      Category="Cloud Storage";          Type="optional";   Default="" }
  @{ Key="AZURE_STORAGE_CONTAINER";       Category="Cloud Storage";          Type="optional";   Default="" }

  @{ Key="OPENAI_API_KEY";                Category="AI Providers";           Type="optional";   Default="" }
  @{ Key="ANTHROPIC_API_KEY";             Category="AI Providers";           Type="optional";   Default="" }
  @{ Key="AZURE_OPENAI_API_KEY";          Category="AI Providers";           Type="optional";   Default="" }
)

# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "  SailNexus .env Updater" -ForegroundColor Cyan
Write-Host "  ======================" -ForegroundColor Cyan
Write-Host ""

$exists = Test-Path $EnvFile
if ($exists) {
  Write-Host "  Reading: $EnvFile" -ForegroundColor Gray
} else {
  Write-Host "  No existing .env found - creating fresh: $EnvFile" -ForegroundColor Yellow
}

$parsed = Read-EnvFile $EnvFile
$existing = $parsed.Map
$originalLines = $parsed.Lines

$added    = @()
$fixed    = @()
$kept     = @()
$newLines = @()

$categories = $template | Group-Object { $_.Category } | Sort-Object Name

foreach ($group in $categories) {
  $categoryHasNew = $false

  foreach ($entry in $group.Group) {
    $key = $entry.Key
    if ($existing.Contains($key)) {
      # Check if existing secret is too short (security fix)
      $minLen = if ($entry.ContainsKey('MinLength')) { $entry.MinLength } else { 0 }
      if ($minLen -gt 0 -and $existing[$key].Length -lt $minLen) {
        $newValue = & $entry.Gen
        # Replace in-place in originalLines
        $replaced = $false
        for ($i = 0; $i -lt $originalLines.Count; $i++) {
          if ($originalLines[$i] -match "^(\s*$([regex]::Escape($key))\s*=)") {
            $originalLines[$i] = "$key=$newValue"
            $replaced = $true
            break
          }
        }
        $fixed += @{ Key=$key; OldLength=$existing[$key].Length; MinLength=$minLen }
      }
      $kept += $key
    } else {
      $value = ""
      switch ($entry.Type) {
        "secret-gen" { $value = & $entry.Gen }
        "default"    { $value = $entry.Default }
        "optional"   { $value = if ($entry.Default) { $entry.Default } else { "" } }
      }

      if (-not $categoryHasNew) {
        $newLines += ""
        $newLines += "# --- $($group.Name) (added $(Get-Date -Format 'yyyy-MM-dd')) ---"
        $categoryHasNew = $true
      }

      $newLines += "$key=$value"
      $added += @{ Key=$key; Type=$entry.Type; Category=$group.Name }
    }
  }
}

# ---------------------------------------------------------------------------
# Report
# ---------------------------------------------------------------------------
Write-Host ""
if ($added.Count -eq 0 -and $fixed.Count -eq 0) {
  Write-Host "  Your .env is up to date - all $($kept.Count) template keys present." -ForegroundColor Green
  Write-Host ""
  return
}

# Report fixed secrets
if ($fixed.Count -gt 0) {
  Write-Host "  Secrets regenerated (too short):" -ForegroundColor Red
  foreach ($f in $fixed) {
    Write-Host "    ! $($f.Key) was $($f.OldLength) chars, minimum $($f.MinLength) - REGENERATED" -ForegroundColor Red
  }
  Write-Host ""
}

Write-Host "  Existing keys preserved: $($kept.Count)" -ForegroundColor Green
Write-Host "  New keys to add:        $($added.Count)" -ForegroundColor Yellow
Write-Host ""

foreach ($item in $added) {
  $typeLabel = switch ($item.Type) {
    "secret-gen" { "[auto-generated]" }
    "default"    { "[default value]" }
    "optional"   { "[empty - fill in manually]" }
  }
  $color = switch ($item.Type) {
    "secret-gen" { "Cyan" }
    "default"    { "Gray" }
    "optional"   { "DarkYellow" }
  }
  Write-Host "    + $($item.Key) $typeLabel" -ForegroundColor $color
}

if ($DryRun) {
  Write-Host ""
  Write-Host "  DRY RUN - no files modified." -ForegroundColor Yellow
  Write-Host "  Re-run without -DryRun to apply." -ForegroundColor Yellow
  Write-Host ""
  return
}

# ---------------------------------------------------------------------------
# Backup
# ---------------------------------------------------------------------------
if ($exists -and (-not $NoBackup)) {
  $timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
  $backupPath = "$EnvFile.backup.$timestamp"
  Copy-Item $EnvFile $backupPath -ErrorAction Stop
  Write-Host ""
  Write-Host "  Backup: $backupPath" -ForegroundColor Gray
}

# ---------------------------------------------------------------------------
# Write merged file
# ---------------------------------------------------------------------------
$output = @()

if ($originalLines.Count -gt 0) {
  $output += $originalLines
} else {
  $output += "# ============================================================================="
  $output += "# SailNexus Environment Configuration"
  $output += "# ============================================================================="
  $output += "# Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
  $output += "# SECURITY WARNING: Never commit this file to git!"
  $output += "# ============================================================================="
}

$output += $newLines

[IO.File]::WriteAllLines($EnvFile, $output, [System.Text.Encoding]::UTF8)

Write-Host ""
Write-Host "  Updated: $EnvFile" -ForegroundColor Green
$parts = @()
if ($added.Count -gt 0) { $parts += "Added $($added.Count) new key(s)" }
if ($fixed.Count -gt 0) { $parts += "Regenerated $($fixed.Count) weak secret(s)" }
$summary = ($parts -join ". ") + "."
Write-Host "  $summary" -ForegroundColor Green

# Warn about required keys that are empty
$criticalEmpty = @("ADMIN_EMAIL", "ADMIN_PASSWORD")
$warnings = @()
$finalParsed = (Read-EnvFile $EnvFile).Map
foreach ($ck in $criticalEmpty) {
  if ($finalParsed.Contains($ck) -and [string]::IsNullOrWhiteSpace($finalParsed[$ck])) {
    $warnings += $ck
  }
}
if ($warnings.Count -gt 0) {
  Write-Host ""
  Write-Host "  ACTION REQUIRED - these keys need values:" -ForegroundColor Red
  foreach ($w in $warnings) {
    Write-Host "    - $w" -ForegroundColor Red
  }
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
