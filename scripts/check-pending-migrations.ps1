#!/usr/bin/env pwsh
# Fails the build if either EF context has pending model changes.

$ErrorActionPreference = "Stop"
$contexts = @("SailboatNexusContext", "IdentityContext")
$failed = $false

foreach ($ctx in $contexts) {
    Write-Host "Checking $ctx for pending model changes..."

    # dotnet ef migrations has-pending-model-changes was added in EF Core 8
    # Returns exit code 0 if no pending changes, non-zero if there are
    $output = dotnet ef migrations has-pending-model-changes --context $ctx 2>&1

    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: $ctx has pending model changes. Run:" -ForegroundColor Red
        Write-Host "  dotnet ef migrations add <Name> --context $ctx --output-dir Migrations/$($ctx -replace 'Context','')" -ForegroundColor Yellow
        $failed = $true
    } else {
        Write-Host "OK: $ctx is up to date." -ForegroundColor Green
    }
}

if ($failed) {
    Write-Host "`nPending model changes detected. Add migrations before committing." -ForegroundColor Red
    exit 1
}

Write-Host "`nAll contexts up to date." -ForegroundColor Green
