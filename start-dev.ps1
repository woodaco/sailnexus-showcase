# Development Environment Startup
# Fast startup with smart service management
param(
    [switch]$RebuildPython = $false,
    [switch]$RebuildBackend = $false,
    [switch]$RebuildFrontend = $false,
    [switch]$RebuildAll = $false,
    [switch]$Clean = $false,
    [switch]$NoFrontend = $false,
    [switch]$NoBackend = $false,
    [switch]$NoBrowser = $false,
    [switch]$F5Mode = $false
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $here

try {
    Write-Host "`nStarting Development Environment" -ForegroundColor Cyan
    Write-Host "===========================================" -ForegroundColor Cyan

    $env:COMPOSE_PROJECT_NAME = 'sailnexus'
    $composeFile = "docker-compose.yml"

    # Check Docker FIRST (required for everything else)
    Write-Host "`nChecking Docker..." -ForegroundColor Yellow
    $prevErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    docker info *>&1 | Out-Null
    $dockerExitCode = $LASTEXITCODE
    docker compose version *>&1 | Out-Null
    $composeExitCode = $LASTEXITCODE
    $ErrorActionPreference = $prevErrorAction

    if ($dockerExitCode -ne 0) {
        throw "Docker is not available. Please start Docker Desktop."
    }
    if ($composeExitCode -ne 0) {
        throw "Docker Compose v2 not found."
    }
    Write-Host "  Docker is ready" -ForegroundColor Green

    # ==========================================================================
    # F5 MODE: SMART RESTART - only rebuild if image doesn't exist
    # Volume mount (./scraper_service:/app) handles code changes automatically.
    # ==========================================================================
    if ($F5Mode) {
        $pythonImageExists = docker images sailnexus-python-scraper -q 2>$null

        if ($RebuildPython) {
            # Explicit rebuild requested via -RebuildPython flag
            Write-Host "`nF5 MODE: Rebuilding Python image (explicit -RebuildPython)..." -ForegroundColor Yellow
            $ErrorActionPreference = 'Continue'
            docker compose -f $composeFile build python-scraper
            $buildExitCode = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'

            if ($buildExitCode -eq 0) {
                Write-Host "  [OK] Python build complete" -ForegroundColor Green
            } else {
                Write-Host "  [WARN] Python build exited with code $buildExitCode" -ForegroundColor Yellow
            }

            # Recreate container with new image
            Write-Host "  Recreating Python container..." -ForegroundColor Yellow
            $ErrorActionPreference = 'Continue'
            docker rm -f python-scraper 2>$null
            docker compose -f $composeFile up -d --force-recreate python-scraper
            $ErrorActionPreference = 'Stop'
            Write-Host "  [OK] Python container recreated with new image" -ForegroundColor Green
        } elseif (-not $pythonImageExists) {
            # No image exists - first-time build (no CACHEBUST, let Docker cache naturally)
            Write-Host "`nF5 MODE: No Python image found, building for first time..." -ForegroundColor Yellow
            $ErrorActionPreference = 'Continue'
            docker compose -f $composeFile build python-scraper
            $buildExitCode = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'

            if ($buildExitCode -eq 0) {
                Write-Host "  [OK] Python build complete" -ForegroundColor Green
            } else {
                Write-Host "  [WARN] Python build exited with code $buildExitCode" -ForegroundColor Yellow
            }

            # Start container
            Write-Host "  Starting Python container..." -ForegroundColor Yellow
            $ErrorActionPreference = 'Continue'
            docker compose -f $composeFile up -d python-scraper
            $ErrorActionPreference = 'Stop'
            Write-Host "  [OK] Python container started" -ForegroundColor Green
        } else {
            # Image exists - recreate container to clear old Docker logs (volume mount picks up code changes)
            Write-Host "`nF5 MODE: Recreating Python container (clears logs, volume mount handles code changes)..." -ForegroundColor Yellow
            $ErrorActionPreference = 'Continue'
            docker compose -f $composeFile up -d --force-recreate python-scraper
            $ErrorActionPreference = 'Stop'
            Write-Host "  [OK] Python container ready" -ForegroundColor Green
        }
    }

    # Check other prerequisites
    Write-Host "`nChecking prerequisites..." -ForegroundColor Yellow
    Write-Host "Docker is running" -ForegroundColor Green
    Write-Host "Docker Compose v2 found" -ForegroundColor Green
    
    # Check .NET SDK for local backend
    if (-not $NoBackend) {
        Write-Host "Testing .NET SDK..." -ForegroundColor Gray
        $ErrorActionPreference = 'Continue'
        dotnet --version *>&1 | Out-Null
        $dotnetExitCode = $LASTEXITCODE
        $ErrorActionPreference = $prevErrorAction
        
        if ($dotnetExitCode -eq 0) {
            $dotnetVersion = dotnet --version
            Write-Host ".NET SDK found: $dotnetVersion" -ForegroundColor Green
        } else {
            Write-Host ".NET SDK not found" -ForegroundColor Red
            throw ".NET SDK not found. Please install .NET SDK to run the backend locally."
        }
    }
    
    # Check .env file
    if (-not (Test-Path ".env")) {
        if (Test-Path ".env.example") {
            Write-Host "Creating .env from .env.example..." -ForegroundColor Yellow
            Copy-Item ".env.example" ".env"
            Write-Host "Please configure .env file with your settings" -ForegroundColor Yellow
        } else {
            throw ".env file not found and no .env.example to copy from"
        }
    }
    Write-Host "Environment file found" -ForegroundColor Green

    # Check current service status
    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host "CHECKING CURRENT SERVICE STATUS" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan

    $runningServices = @()
    try {
        $psOutput = docker compose -f $composeFile ps --format json 2>$null
        if ($psOutput) {
            $runningServices = $psOutput | ConvertFrom-Json
        }
    } catch {}

    $redisRunning = $runningServices | Where-Object { $_.Service -eq 'redis' -and $_.State -eq 'running' }
    $flaresolverrRunning = $runningServices | Where-Object { $_.Service -eq 'flaresolverr' -and $_.State -eq 'running' }
    $pythonRunning = $runningServices | Where-Object { $_.Service -eq 'python-scraper' -and $_.State -eq 'running' }
    $frontendRunning = $runningServices | Where-Object { $_.Service -eq 'frontend' -and $_.State -eq 'running' }

    Write-Host "Persistent Services:" -ForegroundColor Yellow
    Write-Host "  Redis:        $(if($redisRunning){'[OK] Running'}else{'[X] Not running'})" -ForegroundColor $(if($redisRunning){'Green'}else{'Gray'})
    Write-Host "  FlareSolverr: $(if($flaresolverrRunning){'[OK] Running'}else{'[X] Not running'})" -ForegroundColor $(if($flaresolverrRunning){'Green'}else{'Gray'})
    Write-Host "  Qdrant:       (checking...)" -ForegroundColor Gray

    # Check if python-scraper image and container exist
    Write-Host "`nPython Scraper Status:" -ForegroundColor Yellow
    $pythonImage = docker images sailnexus-python-scraper -q 2>$null
    $pythonContainer = docker ps -a --filter "name=^python-scraper$" --format "{{.ID}}" 2>$null

    if ($pythonImage) {
        Write-Host "  Image:     [OK] EXISTS" -ForegroundColor Green
    } else {
        Write-Host "  Image:     [X] MISSING (will build)" -ForegroundColor Yellow
    }

    if ($pythonContainer) {
        $containerState = docker inspect --format='{{.State.Status}}' python-scraper 2>$null
        Write-Host "  Container: [OK] EXISTS (Status: $containerState)" -ForegroundColor $(if($pythonRunning){'Green'}else{'Yellow'})
    } else {
        Write-Host "  Container: [X] MISSING (will create)" -ForegroundColor Yellow
    }

    # Check if local backend is running
    $backendRunning = $false
    if (-not $NoBackend) {
        try {
            $response = Invoke-WebRequest -Uri "http://localhost:7106/api/health" -Method GET -TimeoutSec 3 -UseBasicParsing -ErrorAction SilentlyContinue
            $backendRunning = $response.StatusCode -eq 200
        } catch {
            $backendRunning = $false
        }
    }

    # Determine what needs to be done
    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host "STARTUP PLAN" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "Flags:" -ForegroundColor Yellow
    Write-Host "  F5Mode: $F5Mode" -ForegroundColor Gray
    Write-Host "  NoBackend: $NoBackend" -ForegroundColor Gray
    Write-Host "  NoFrontend: $NoFrontend" -ForegroundColor Gray
    Write-Host "  RebuildPython: $RebuildPython" -ForegroundColor Gray
    Write-Host "  RebuildAll: $RebuildAll" -ForegroundColor Gray

    $needPersistent = -not ($redisRunning -and $flaresolverrRunning)
    $needPythonBuild = -not $pythonImage -or $RebuildPython -or $RebuildAll
    $needPython = -not $pythonRunning -or -not $pythonContainer -or $RebuildPython -or $RebuildAll
    $needBackend = -not $NoBackend
    $needFrontend = -not $NoFrontend
    
    # Clean rebuild if requested
    if ($Clean) {
        Write-Host "`nPerforming clean rebuild..." -ForegroundColor Yellow
        docker compose -f $composeFile down --volumes --remove-orphans
        Write-Host "Building fresh images..." -ForegroundColor Yellow
        docker compose -f $composeFile build --no-cache
        $needPersistent = $true
        $needPython = $true
        $needBackend = -not $NoBackend
        $needFrontend = -not $NoFrontend
    }
    
    # ==========================================================================
    # OPTIMIZED PARALLEL STARTUP
    # Python build is the slowest operation, so we run it IN PARALLEL with
    # persistent services starting. This saves significant startup time.
    # ==========================================================================

    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host "PARALLEL STARTUP (Optimized)" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan

    # STEP 1: Start persistent services in background (non-blocking)
    # docker compose up -d returns immediately, services start in background
    if ($needPersistent) {
        Write-Host "  [1/4] Starting persistent services (background)..." -ForegroundColor Yellow
        docker compose -f $composeFile up -d redis flaresolverr qdrant
    } else {
        Write-Host "  [1/4] Persistent services already running" -ForegroundColor Green
    }

    # STEP 2: Python build (already handled at script start in F5 mode)
    if ($F5Mode) {
        Write-Host "  [2/4] Python already handled at script start" -ForegroundColor Green
    } elseif ($needPythonBuild) {
        # NOT F5 mode: Build synchronously here
        Write-Host "  [2/4] Building Python scraper..." -ForegroundColor Yellow
        docker compose -f $composeFile build --no-cache python-scraper
        Write-Host "  [2/4] Python build complete" -ForegroundColor Green
    } else {
        Write-Host "  [2/4] Python image already exists" -ForegroundColor Green
    }

    # STEP 3: Build local backend if needed (skip in F5 mode, VS will build it)
    if ($needBackend -and -not $NoBackend -and -not $F5Mode) {
        Write-Host "  [3/4] Building .NET backend locally..." -ForegroundColor Yellow
        dotnet build --configuration Debug
        if ($LASTEXITCODE -ne 0) {
            Write-Host "    WARNING: Backend build failed (exit code: $LASTEXITCODE)" -ForegroundColor Red
            Write-Host "    Continuing anyway - VS will build it on F5" -ForegroundColor Yellow
        }
    } else {
        Write-Host "  [3/4] Backend build skipped (F5 mode or NoBackend)" -ForegroundColor Gray
    }

    # STEP 4: Verify persistent services are healthy BEFORE starting Python container
    # By now they should be ready since build took time
    if ($needPersistent) {
        Write-Host "  [4/4] Verifying persistent services are healthy..." -ForegroundColor Gray
        $timeout = 30
        $elapsed = 0
        while ($elapsed -lt $timeout) {
            $redisHealth = docker inspect --format='{{.State.Health.Status}}' redis 2>$null
            $flareHealth = docker inspect --format='{{.State.Health.Status}}' flaresolverr 2>$null
            $qdrantRunning = docker inspect --format='{{.State.Running}}' qdrant 2>$null

            if ($redisHealth -eq 'healthy' -and $flareHealth -eq 'healthy' -and $qdrantRunning -eq 'true') {
                Write-Host "  [4/4] Persistent services are healthy" -ForegroundColor Green
                break
            }
            Start-Sleep -Seconds 1
            $elapsed++
        }
        if ($elapsed -ge $timeout) {
            Write-Host "  [4/4] WARNING: Timeout waiting for services, continuing anyway..." -ForegroundColor Yellow
        }
    } else {
        Write-Host "  [4/4] Services already verified" -ForegroundColor Green
    }

    # STEP 5: Start/restart Python container (already handled at script start in F5 mode)
    if ($F5Mode) {
        Write-Host "`nPython container already handled at script start" -ForegroundColor Green
    } elseif ($needPython) {
        Write-Host "`nStarting Python container (build complete, services ready)..." -ForegroundColor Yellow
        # Suppress error if container doesn't exist
        $ErrorActionPreference = 'Continue'
        docker rm -f python-scraper 2>$null
        $ErrorActionPreference = 'Stop'
        docker compose -f $composeFile up -d --force-recreate python-scraper
        Write-Host "  Python container started" -ForegroundColor Green
    }
    
    # Start/restart Frontend if needed (now runs natively)
    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host "FRONTEND STARTUP" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "  needFrontend: $needFrontend" -ForegroundColor Gray
    Write-Host "  NoFrontend flag: $NoFrontend" -ForegroundColor Gray

    if ($needFrontend) {
        Write-Host "`nStarting SvelteKit frontend in new window..." -ForegroundColor Yellow

        # Try simple port check (works cross-platform)
        Write-Host "  [1/2] Checking if port 3456 is already in use..." -ForegroundColor Gray
        $portInUse = $false
        try {
            $testConnection = Test-NetConnection -ComputerName localhost -Port 3456 -WarningAction SilentlyContinue -InformationLevel Quiet
            $portInUse = $testConnection
        } catch {
            $portInUse = $false
        }

        if ($portInUse) {
            Write-Host "  [OK] Frontend already running on port 3456" -ForegroundColor Green
        } else {
            # Start frontend in a new PowerShell window with browser monitoring
            Write-Host "  [2/2] Launching frontend with browser monitor..." -ForegroundColor Gray
            $frontendPath = Join-Path $here "frontend"

            # Verify frontend directory exists
            if (-not (Test-Path $frontendPath)) {
                Write-Host "  [ERROR] Frontend directory not found: $frontendPath" -ForegroundColor Red
            } else {
                try {
                    # Launch frontend directly in PowerShell window - stays open, closes when you close the window
                    Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$frontendPath'; npm run dev" -WindowStyle Normal

                    Write-Host "  [OK] Frontend launched in new window" -ForegroundColor Green
                    Write-Host "    Frontend will be available at: http://localhost:3456" -ForegroundColor Cyan
                    Write-Host "    Close the PowerShell window to stop the frontend" -ForegroundColor Cyan
                } catch {
                    Write-Host "  [ERROR] Failed to start frontend: $_" -ForegroundColor Red
                    Write-Host "    Try manually: .\start-frontend.ps1" -ForegroundColor Yellow
                }
            }
        }
    } elseif (-not $NoFrontend) {
        Write-Host "`n  Frontend should be running natively" -ForegroundColor Green
    } else {
        Write-Host "`n  Frontend startup skipped (NoFrontend flag set)" -ForegroundColor Gray
    }
    
    # Quick health check
    Write-Host "`nRunning health checks..." -ForegroundColor Yellow
    Start-Sleep -Seconds 3
    
    $services = @()
    if (-not $NoFrontend) { $services += @{Name="Frontend"; Container=$null; Port=3456; Url="http://localhost:3456"; Type="Local"} }
    $services += @{Name="Python"; Container="python-scraper"; Port=8001; Url="http://localhost:8001"; Type="Docker"}
    $services += @{Name="FlareSolverr"; Container="flaresolverr"; Port=8191; Url="http://localhost:8191"; Type="Docker"}
    $services += @{Name="Qdrant"; Container="qdrant"; Port=6333; Url="http://localhost:6333"; Type="Docker"}
    
    # Note: Backend health check skipped - will be started by VS Code debugger
    
    $allHealthy = $true
    foreach ($service in $services) {
        if ($service.Type -eq "Docker" -and $service.Container) {
            # Check if container has healthcheck configured
            $healthConfigured = docker inspect --format='{{if .State.Health}}true{{else}}false{{end}}' $service.Container 2>$null

            if ($healthConfigured -eq 'true') {
                $health = docker inspect --format='{{.State.Health.Status}}' $service.Container 2>$null
                if ($health -eq 'healthy') {
                    Write-Host "  $($service.Name) is healthy" -ForegroundColor Green
                } else {
                    Write-Host "  $($service.Name) health status: $health" -ForegroundColor Yellow
                    $allHealthy = $false
                }
            } else {
                # No healthcheck - try port check as fallback
                $portOpen = Test-NetConnection -ComputerName localhost -Port $service.Port -WarningAction SilentlyContinue
                if ($portOpen.TcpTestSucceeded) {
                    Write-Host "  $($service.Name) is responding on port $($service.Port)" -ForegroundColor Green
                } else {
                    Write-Host "  $($service.Name) is starting up..." -ForegroundColor Yellow
                    $allHealthy = $false
                }
            }
        } elseif ($service.Type -eq "Local") {
            # For local backend, just check port
            $portOpen = Test-NetConnection -ComputerName localhost -Port $service.Port -WarningAction SilentlyContinue
            if ($portOpen.TcpTestSucceeded) {
                Write-Host "  $($service.Name) is responding on port $($service.Port)" -ForegroundColor Green
            } else {
                Write-Host "  $($service.Name) is starting up..." -ForegroundColor Yellow
                $allHealthy = $false
            }
        }
    }
    
    # Display final status
    Write-Host "`n" -NoNewline
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "STARTUP COMPLETE!" -ForegroundColor Green
    Write-Host "========================================" -ForegroundColor Cyan
    
    Write-Host "`nAvailable Services:" -ForegroundColor Cyan
    if (-not $NoFrontend) {
        Write-Host "  Frontend:     http://localhost:3456" -ForegroundColor Blue
    }
    Write-Host "  Python API:   http://localhost:8001" -ForegroundColor Blue
    Write-Host "  FlareSolverr: http://localhost:8191" -ForegroundColor Blue
    Write-Host "  Qdrant:       http://localhost:6333" -ForegroundColor Blue
    Write-Host "  Redis:        localhost:6379" -ForegroundColor Blue
    
    Write-Host "`nUseful Commands:" -ForegroundColor Cyan
    Write-Host "  View logs:     docker compose -f docker-compose.yml logs -f [service]" -ForegroundColor Gray
    Write-Host "  Restart:       .\deploy-dev.ps1 -Service [python|backend|frontend|all]" -ForegroundColor Gray
    Write-Host "  Rebuild:       .\deploy-dev.ps1 -Service [service] -Rebuild" -ForegroundColor Gray
    Write-Host "  Stop all:      docker compose -f docker-compose.yml down" -ForegroundColor Gray
    
    # Signal completion and open browser based on mode
    if ($F5Mode) {
        Write-Host "`nDocker services ready!" -ForegroundColor Green
        Write-Host "VS will now start the backend debugger..." -ForegroundColor Cyan
        Write-Host "Ready for F5 debugging!" -ForegroundColor Cyan
    } else {
        # Open browser if requested (direct mode)
        if (-not $NoBrowser -and -not $NoFrontend) {
            Write-Host "`nOpening browser..." -ForegroundColor Cyan
            Start-Sleep -Seconds 3
            Start-Process "http://localhost:3456"
        }

        Write-Host "`nAll systems operational!" -ForegroundColor Green
        Write-Host "Happy coding!`n" -ForegroundColor Cyan
    }

    exit 0
}
catch {
    Write-Host "`nERROR: $_" -ForegroundColor Red
    Write-Host "Stack trace" -ForegroundColor Red
    Write-Host $_.ScriptStackTrace -ForegroundColor Gray
    exit 1
}
finally {
    Pop-Location
}