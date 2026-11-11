param(
  [string]$EnvFile = ".env",
  [string]$Namespace = "sailnexus",
  [string]$SecretName = "sailnexus-secrets",
  [switch]$Raw
)

$ErrorActionPreference = "Stop"

function Get-DotEnvMap {
  param([string]$Path)
  $dict = @{}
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

function ConvertTo-Base64String {
  param([string]$Value)
  return [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($Value))
}

$envPath = Resolve-Path -Path $EnvFile -ErrorAction SilentlyContinue
if (-not $envPath) { throw "Env file not found: $EnvFile" }

$vars = Get-DotEnvMap $envPath.Path

# Minimal set; extend as needed.
$keys = @(
  "SQL_PASSWORD",
  "REDIS_PASSWORD",
  "JWT_SECRET_KEY",
  "PYTHON_SCRAPER_API_KEY",
  "PYTHON_SCRAPER_SIGNING_SECRET",
  "REQUEST_SIGNING_SECRET",
  "SENDGRID_API_KEY",
  "TWILIO_ACCOUNT_SID",
  "TWILIO_AUTH_TOKEN",
  "ADMIN_EMAIL",
  "ADMIN_PASSWORD",
  # Back-compat aliases
  "DEFAULT_ADMIN_EMAIL",
  "DEFAULT_ADMIN_PASSWORD",
  # Optional deployment secrets
  "CLOUDFLARE_TUNNEL_TOKEN",
  "GITHUB_PAT"
)

$data = @{}
foreach ($k in $keys) {
  if ($vars.ContainsKey($k) -and -not [string]::IsNullOrWhiteSpace($vars[$k])) {
    $data[$k] = $vars[$k]
  }
}

if ($data.Count -eq 0) {
  throw "No matching keys found in $($envPath.Path)."
}

Write-Output "apiVersion: v1"
Write-Output "kind: Secret"
Write-Output "metadata:"
Write-Output "  name: $SecretName"
Write-Output "  namespace: $Namespace"
Write-Output "type: Opaque"
Write-Output "data:"
foreach ($k in ($data.Keys | Sort-Object)) {
  $v = $data[$k]
  if (-not $Raw) { $v = ConvertTo-Base64String $v }
  Write-Output ("  {0}: {1}" -f $k, $v)
}

