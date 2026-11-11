param(
  [string]$EnvFile = ".env"
)

$ErrorActionPreference = "Stop"

function Get-DotEnvMap {
  param([string]$Path)
  $dict = @{}
  if (-not (Test-Path $Path)) { return $dict }
  Get-Content $Path | ForEach-Object {
    $line = $_.Trim()
    if (-not $line) { return }
    if ($line.StartsWith("#")) { return }
    if ($line.StartsWith("export ")) { $line = $line.Substring(7).Trim() }
    $idx = $line.IndexOf("=")
    if ($idx -le 0) { return }
    $k = $line.Substring(0, $idx).Trim()
    $v = $line.Substring($idx + 1).Trim()
    if (($v.StartsWith('"') -and $v.EndsWith('"')) -or ($v.StartsWith("'") -and $v.EndsWith("'"))) {
      $v = $v.Substring(1, $v.Length - 2)
    }
    if ($k) { $dict[$k] = $v }
  }
  return $dict
}

$envPath = Resolve-Path -Path $EnvFile -ErrorAction SilentlyContinue
if (-not $envPath) {
  throw "Env file not found: $EnvFile"
}

$vars = Get-DotEnvMap $envPath.Path

$required = @(
  "SQL_PASSWORD",
  "REDIS_PASSWORD",
  "JWT_SECRET_KEY",
  "PYTHON_SCRAPER_API_KEY",
  # Accept either name (Docker uses REQUEST_SIGNING_SECRET)
  "PYTHON_SCRAPER_SIGNING_SECRET|REQUEST_SIGNING_SECRET",
  "ADMIN_EMAIL",
  "ADMIN_PASSWORD"
)

$missing = @()
foreach ($k in $required) {
  if ($k -like "*|*") {
    $parts = $k.Split("|")
    $ok = $false
    foreach ($p in $parts) {
      if ($vars.ContainsKey($p) -and -not [string]::IsNullOrWhiteSpace($vars[$p])) { $ok = $true; break }
    }
    if (-not $ok) { $missing += $k }
  } else {
    if (-not $vars.ContainsKey($k) -or [string]::IsNullOrWhiteSpace($vars[$k])) {
      $missing += $k
    }
  }
}

if ($missing.Count -gt 0) {
  Write-Host "Missing required keys in $($envPath.Path):" -ForegroundColor Red
  $missing | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
  exit 1
}

Write-Host "OK: required secrets are present in $($envPath.Path)" -ForegroundColor Green

# Optional: Check Stripe configuration (warning only, not required)
$stripeKeys = @("STRIPE_SECRET_KEY", "STRIPE_PUBLISHABLE_KEY", "STRIPE_WEBHOOK_SECRET")
$missingStripe = @()
foreach ($k in $stripeKeys) {
  if (-not $vars.ContainsKey($k) -or [string]::IsNullOrWhiteSpace($vars[$k])) {
    $missingStripe += $k
  }
}

if ($missingStripe.Count -gt 0) {
  Write-Host ""
  Write-Host "WARNING: Stripe payment keys not configured:" -ForegroundColor Yellow
  $missingStripe | ForEach-Object { Write-Host "  - $_" -ForegroundColor Yellow }
  Write-Host "Payment processing will be disabled until these are set." -ForegroundColor Yellow
  Write-Host "Get keys from: https://dashboard.stripe.com/apikeys" -ForegroundColor Gray
} else {
  Write-Host "OK: Stripe payment keys are configured" -ForegroundColor Green
}

# Optional: Check IPRoyal proxy configuration (warning only, not required)
$proxyKeys = @("IPROYAL_USERNAME", "IPROYAL_PASSWORD")
$missingProxy = @()
foreach ($k in $proxyKeys) {
  if (-not $vars.ContainsKey($k) -or [string]::IsNullOrWhiteSpace($vars[$k])) {
    $missingProxy += $k
  }
}

if ($missingProxy.Count -gt 0) {
  Write-Host ""
  Write-Host "WARNING: IPRoyal proxy not configured:" -ForegroundColor Yellow
  $missingProxy | ForEach-Object { Write-Host "  - $_" -ForegroundColor Yellow }
  Write-Host "Some websites may block scraping from cloud/datacenter IPs." -ForegroundColor Yellow
  Write-Host "Get credentials from: https://iproyal.com/dashboard" -ForegroundColor Gray
} else {
  $proxyHost = if ($vars.ContainsKey("IPROYAL_HOST")) { $vars["IPROYAL_HOST"] } else { "geo.iproyal.com" }
  $proxyPort = if ($vars.ContainsKey("IPROYAL_PORT")) { $vars["IPROYAL_PORT"] } else { "12321" }
  Write-Host "OK: IPRoyal proxy configured ($proxyHost`:$proxyPort)" -ForegroundColor Green
}
