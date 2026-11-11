param(
  [string]$OutputPath = ".env",
  [switch]$Force
)

$ErrorActionPreference = "Stop"

function New-RandomBase64Url {
  param([int]$ByteLength)
  $bytes = New-Object byte[] $ByteLength
  [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
  $b64 = [Convert]::ToBase64String($bytes)
  # base64url (no padding)
  return ($b64.TrimEnd('=') -replace '\+','-' -replace '/','_')
}

function New-RandomAlphaNum {
  param([int]$Length)
  $chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"
  $bytes = New-Object byte[] $Length
  [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
  $sb = New-Object System.Text.StringBuilder
  for ($i = 0; $i -lt $Length; $i++) {
    $idx = $bytes[$i] % $chars.Length
    [void]$sb.Append($chars[$idx])
  }
  return $sb.ToString()
}

function Read-Required {
  param([string]$Prompt, [string]$Default = "")
  while ($true) {
    if ($Default) {
      $value = Read-Host "$Prompt [$Default]"
      if (-not $value) { $value = $Default }
    } else {
      $value = Read-Host $Prompt
    }
    if ($value) { return $value }
    Write-Host "This field is required." -ForegroundColor Red
  }
}

function Read-Secret {
  param([string]$Prompt)
  while ($true) {
    $s1 = Read-Host $Prompt -AsSecureString
    $s2 = Read-Host "Confirm" -AsSecureString
    $p1 = [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s1))
    $p2 = [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s2))
    if ($p1 -and ($p1 -eq $p2) -and ($p1.Length -ge 8)) { return $p1 }
    Write-Host "Passwords must match and be at least 8 characters." -ForegroundColor Red
  }
}

if ((Test-Path $OutputPath) -and (-not $Force)) {
  throw "Refusing to overwrite '$OutputPath'. Re-run with -Force to overwrite."
}

Write-Host "SailNexus secrets generator (PowerShell)" -ForegroundColor Cyan
Write-Host "This will write a gitignored .env file. Do NOT commit it." -ForegroundColor Yellow
Write-Host ""

$adminEmail = Read-Required "Default admin email"
$adminPassword = Read-Secret "Default admin password"

# Generated secrets
$sqlPassword = New-RandomBase64Url 36
$redisPassword = New-RandomAlphaNum 32
$jwtKey = New-RandomBase64Url 64
$pythonApiKey = New-RandomBase64Url 48
$pythonSigningSecret = New-RandomBase64Url 54

$sendgridApiKey = Read-Host "SendGrid API Key (optional)"
$twilioAccountSid = Read-Host "Twilio Account SID (optional)"
$twilioAuthToken = Read-Host "Twilio Auth Token (optional)"
$cloudflareTunnelToken = Read-Host "Cloudflare Tunnel token (optional; deployment only)"

Write-Host ""
Write-Host "=== Payment Processing (Stripe) ===" -ForegroundColor Cyan
Write-Host "Get your keys from: https://dashboard.stripe.com/apikeys" -ForegroundColor Gray
Write-Host "Use TEST keys (sk_test_, pk_test_) for development" -ForegroundColor Gray
Write-Host "Use LIVE keys (sk_live_, pk_live_) for production" -ForegroundColor Gray
$stripeSecretKey = Read-Host "Stripe Secret Key (optional)"
$stripePublishableKey = Read-Host "Stripe Publishable Key (optional)"
Write-Host "Webhook secret: Developers -> Webhooks -> Your endpoint -> Signing secret" -ForegroundColor Gray
$stripeWebhookSecret = Read-Host "Stripe Webhook Secret (optional)"

Write-Host ""
Write-Host "=== Proxy Provider (IPRoyal) ===" -ForegroundColor Cyan
Write-Host "Residential proxies help bypass IP blocks from boat listing websites." -ForegroundColor Gray
Write-Host "Get credentials from: https://iproyal.com/dashboard" -ForegroundColor Gray
$iproyalUsername = Read-Host "IPRoyal Username (optional)"
$iproyalPassword = Read-Host "IPRoyal Password (optional)"
$iproyalHost = Read-Host "IPRoyal Host (default: geo.iproyal.com)"
if (-not $iproyalHost) { $iproyalHost = "geo.iproyal.com" }
$iproyalPort = Read-Host "IPRoyal Port (default: 12321)"
if (-not $iproyalPort) { $iproyalPort = "12321" }
$iproyalCountry = Read-Host "IPRoyal Country (default: us)"
if (-not $iproyalCountry) { $iproyalCountry = "us" }

$lines = @(
  "# =============================================================================",
  "# SailNexus secrets (generated)",
  "# Generated: $(Get-Date -AsUTC -Format 'yyyy-MM-dd HH:mm:ss UTC')",
  "# SECURITY WARNING: Never commit this file to git!",
  "# =============================================================================",
  "",
  "ADMIN_EMAIL=$adminEmail",
  "ADMIN_PASSWORD=$adminPassword",
  "",
  "# If you use docker-compose.local.yml (SQL Server container), SQL_PASSWORD is required:",
  "SQL_PASSWORD=$sqlPassword",
  "",
  "REDIS_PASSWORD=$redisPassword",
  "",
  "JWT_SECRET_KEY=$jwtKey",
  "PYTHON_SCRAPER_API_KEY=$pythonApiKey",
  "# Use either name; backend maps both:",
  "PYTHON_SCRAPER_SIGNING_SECRET=$pythonSigningSecret",
  "",
  "SENDGRID_API_KEY=$sendgridApiKey",
  "",
  "TWILIO_ACCOUNT_SID=$twilioAccountSid",
  "TWILIO_AUTH_TOKEN=$twilioAuthToken",
  "",
  "CLOUDFLARE_TUNNEL_TOKEN=$cloudflareTunnelToken",
  "",
  "# Payment Processing (Stripe)",
  "STRIPE_SECRET_KEY=$stripeSecretKey",
  "STRIPE_PUBLISHABLE_KEY=$stripePublishableKey",
  "STRIPE_WEBHOOK_SECRET=$stripeWebhookSecret",
  "",
  "# Proxy Provider (IPRoyal) - for bypassing IP blocks",
  "IPROYAL_USERNAME=$iproyalUsername",
  "IPROYAL_PASSWORD=$iproyalPassword",
  "IPROYAL_HOST=$iproyalHost",
  "IPROYAL_PORT=$iproyalPort",
  "IPROYAL_COUNTRY=$iproyalCountry"
)

$outDir = Split-Path -Parent (Resolve-Path -Path $OutputPath -ErrorAction SilentlyContinue)
if (-not $outDir) { $outDir = (Get-Location).Path }
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }

[IO.File]::WriteAllLines((Join-Path (Get-Location) $OutputPath), $lines, [System.Text.Encoding]::UTF8)

Write-Host ""
Write-Host "Wrote $OutputPath" -ForegroundColor Green
Write-Host "Next:" -ForegroundColor Cyan
Write-Host "  - docker compose up (uses .env automatically)" -ForegroundColor Gray
Write-Host "  - or set SAILNEXUS_ENV_FILE to point to this file for dotnet run" -ForegroundColor Gray
