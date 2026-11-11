#!/bin/bash
# Production entrypoint script for SailNexus Scraper Service
# Handles startup, health checks, graceful shutdown, and monitoring

set -euo pipefail

# Configuration
APP_NAME="SailNexus Scraper Service"
APP_PORT=${PYTHON_SERVICE_PORT:-8001}
APP_HOST=${PYTHON_SERVICE_HOST:-0.0.0.0}
LOG_LEVEL=${LOG_LEVEL:-WARNING}
ENVIRONMENT=${ENVIRONMENT:-production}
MAX_WORKERS=${MAX_WORKERS:-4}
WORKER_TIMEOUT=${WORKER_TIMEOUT:-300}
GRACEFUL_TIMEOUT=${GRACEFUL_TIMEOUT:-30}

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

# Logging function
log() {
    local level=$1
    shift
    local message="$*"
    local timestamp=$(date -u +"%Y-%m-%dT%H:%M:%S.%3NZ")
    
    case $level in
        INFO)  echo -e "${timestamp} ${GREEN}[INFO]${NC} ${message}" ;;
        WARN)  echo -e "${timestamp} ${YELLOW}[WARN]${NC} ${message}" ;;
        ERROR) echo -e "${timestamp} ${RED}[ERROR]${NC} ${message}" >&2 ;;
        DEBUG) [[ $LOG_LEVEL == "DEBUG" ]] && echo -e "${timestamp} ${BLUE}[DEBUG]${NC} ${message}" ;;
    esac
}

# Function to check if service is running
is_service_running() {
    local pid_file="/tmp/scraper_service.pid"
    if [[ -f "$pid_file" ]]; then
        local pid=$(cat "$pid_file")
        if kill -0 "$pid" 2>/dev/null; then
            return 0
        else
            rm -f "$pid_file"
            return 1
        fi
    fi
    return 1
}

# Function to wait for dependencies
wait_for_dependencies() {
    log INFO "Checking dependencies..."

    # NOTE: Service URLs (Redis, Qdrant, FlareSolverr, LLM server) come from the DATABASE
    # via the .NET API, NOT from environment variables. The Python service will
    # load these after startup via load_from_database().
    #
    # We only need to verify the .NET backend is reachable since that's where
    # ALL configuration comes from.

    # Check ASP.NET Backend (REQUIRED - this is where ALL config comes from)
    if [[ -n "${ASPNET_BASE_URL:-}" ]]; then
        local backend_host=$(echo "$ASPNET_BASE_URL" | sed -E 's|https?://([^:/]+).*|\1|')
        local backend_port=$(echo "$ASPNET_BASE_URL" | sed -E 's|https?://[^:]+:([0-9]+).*|\1|')

        # Default port if not specified
        if [[ -z "$backend_port" || "$backend_port" == "$ASPNET_BASE_URL" ]]; then
            backend_port=80
        fi

        log INFO "Waiting for ASP.NET backend at $backend_host:$backend_port..."
        timeout 120 bash -c "until nc -z $backend_host $backend_port 2>/dev/null; do sleep 2; done" || {
            log ERROR "ASP.NET backend is not available after 120 seconds"
            log ERROR "The Python service CANNOT start without the backend (configuration source)"
            return 1
        }
        log INFO "✅ ASP.NET backend is available"
    else
        log ERROR "ASPNET_BASE_URL is not set - cannot start without configuration source"
        return 1
    fi

    log INFO "Dependency check completed - service URLs will be loaded from database"
}

# Function to perform pre-start validations
validate_environment() {
    log INFO "Validating environment..."

    # Check required BOOTSTRAP environment variables
    # NOTE: All other configuration (LLM, service URLs, thresholds) comes from DATABASE
    local required_vars=(
        "PYTHON_SCRAPER_API_KEY"
        "REQUEST_SIGNING_SECRET"
        "ASPNET_BASE_URL"
    )
    
    local missing_vars=()
    for var in "${required_vars[@]}"; do
        if [[ -z "${!var:-}" ]]; then
            missing_vars+=("$var")
        fi
    done
    
    if [[ ${#missing_vars[@]} -gt 0 ]]; then
        log ERROR "Missing required environment variables: ${missing_vars[*]}"
        return 1
    fi
    
    # Validate directory permissions
    local dirs=("/app/logs" "/app/data" "/app/cache")
    for dir in "${dirs[@]}"; do
        if [[ ! -d "$dir" ]]; then
            log INFO "Creating directory: $dir"
            mkdir -p "$dir"
        fi
        
        if [[ ! -w "$dir" ]]; then
            log ERROR "Directory not writable: $dir"
            return 1
        fi
    done
    
    # Check Python dependencies
    log INFO "Validating Python dependencies..."
    python -c "
import sys
try:
    import fastapi, uvicorn, crawl4ai
    print('✅ Core dependencies available')
except ImportError as e:
    print(f'❌ Missing dependency: {e}')
    sys.exit(1)
" || return 1
    
    log INFO "✅ Environment validation passed"
}

# Function to setup signal handlers for graceful shutdown
setup_signal_handlers() {
    local pid_file="/tmp/scraper_service.pid"
    
    # Function to handle shutdown
    graceful_shutdown() {
        log INFO "Received shutdown signal, initiating graceful shutdown..."
        
        if [[ -f "$pid_file" ]]; then
            local pid=$(cat "$pid_file")
            log INFO "Sending SIGTERM to process $pid..."
            
            if kill -TERM "$pid" 2>/dev/null; then
                # Wait for graceful shutdown
                local count=0
                while kill -0 "$pid" 2>/dev/null && [[ $count -lt $GRACEFUL_TIMEOUT ]]; do
                    sleep 1
                    ((count++))
                done
                
                # Force kill if still running
                if kill -0 "$pid" 2>/dev/null; then
                    log WARN "Force killing process $pid after ${GRACEFUL_TIMEOUT}s timeout"
                    kill -KILL "$pid" 2>/dev/null || true
                fi
            fi
            
            rm -f "$pid_file"
        fi
        
        log INFO "Shutdown complete"
        exit 0
    }
    
    # Setup signal traps
    trap graceful_shutdown TERM INT QUIT
}

# Function to start the application
start_application() {
    log INFO "Starting $APP_NAME..."
    log INFO "Environment: $ENVIRONMENT"
    log INFO "Log Level: $LOG_LEVEL"
    log INFO "Host: $APP_HOST"
    log INFO "Port: $APP_PORT"
    log INFO "Workers: $MAX_WORKERS"
    log INFO "Worker Timeout: ${WORKER_TIMEOUT}s"
    
    # Setup signal handlers
    setup_signal_handlers
    
    # Start the application based on environment
    local uvicorn_args=(
        "main:app"
        "--host" "$APP_HOST"
        "--port" "$APP_PORT"
        "--log-level" "${LOG_LEVEL,,}"
    )
    
    if [[ "$ENVIRONMENT" == "production" ]]; then
        # Production configuration
        uvicorn_args+=(
            "--workers" "$MAX_WORKERS"
            "--worker-class" "uvicorn.workers.UvicornWorker"
            "--timeout-keep-alive" "75"
            "--timeout-graceful-shutdown" "$GRACEFUL_TIMEOUT"
            "--limit-concurrency" "1000"
            "--limit-max-requests" "10000"
            "--limit-max-requests-jitter" "1000"
            "--no-access-log"
        )
        
        # Enable SSL if certificates are provided
        if [[ -f "/app/ssl/cert.pem" && -f "/app/ssl/key.pem" ]]; then
            uvicorn_args+=(
                "--ssl-certfile" "/app/ssl/cert.pem"
                "--ssl-keyfile" "/app/ssl/key.pem"
            )
            log INFO "SSL certificates found, enabling HTTPS"
        fi
    else
        # Development configuration
        uvicorn_args+=(
            "--reload"
            "--reload-dir" "/app"
            "--access-log"
        )
    fi
    
    log INFO "Starting uvicorn with args: ${uvicorn_args[*]}"
    
    # Start uvicorn and capture PID
    python -m uvicorn "${uvicorn_args[@]}" &
    local app_pid=$!
    echo "$app_pid" > "/tmp/scraper_service.pid"
    
    log INFO "Application started with PID: $app_pid"
    
    # Wait for the application process
    wait "$app_pid"
    local exit_code=$?
    
    log INFO "Application exited with code: $exit_code"
    rm -f "/tmp/scraper_service.pid"
    
    return $exit_code
}

# Health check function
health_check() {
    local health_url="http://localhost:$APP_PORT/api/v1/health"
    local timeout=10
    local max_retries=3
    
    for ((i=1; i<=max_retries; i++)); do
        if curl -f -s --max-time "$timeout" "$health_url" >/dev/null 2>&1; then
            log INFO "Health check passed (attempt $i/$max_retries)"
            return 0
        else
            log WARN "Health check failed (attempt $i/$max_retries)"
            if [[ $i -lt $max_retries ]]; then
                sleep 2
            fi
        fi
    done
    
    log ERROR "Health check failed after $max_retries attempts"
    return 1
}

# Function to run pre-flight checks
preflight_checks() {
    log INFO "Running pre-flight checks..."
    
    # Check system resources
    local available_memory=$(free -m | awk 'NR==2{printf "%.0f", $7}')
    local required_memory=512
    
    if [[ $available_memory -lt $required_memory ]]; then
        log WARN "Low available memory: ${available_memory}MB (recommended: ${required_memory}MB+)"
    else
        log INFO "✅ Memory check passed: ${available_memory}MB available"
    fi
    
    # Check disk space
    local available_disk=$(df /app | awk 'NR==2 {print $4}')
    local required_disk=1048576  # 1GB in KB
    
    if [[ $available_disk -lt $required_disk ]]; then
        log WARN "Low disk space: $(($available_disk/1024))MB available"
    else
        log INFO "✅ Disk space check passed: $(($available_disk/1024))MB available"
    fi
    
    # Test network connectivity
    if command -v ping >/dev/null 2>&1; then
        if ping -c 1 8.8.8.8 >/dev/null 2>&1; then
            log INFO "✅ Network connectivity check passed"
        else
            log WARN "Network connectivity test failed"
        fi
    fi
    
    log INFO "Pre-flight checks completed"
}

# Function to display system information
show_system_info() {
    log INFO "System Information:"
    log INFO "  OS: $(uname -s) $(uname -r)"
    log INFO "  Architecture: $(uname -m)"
    log INFO "  Python: $(python --version 2>&1)"
    log INFO "  Container: $(hostname)"
    log INFO "  User: $(whoami)"
    log INFO "  Working Directory: $(pwd)"
    log INFO "  Environment: $ENVIRONMENT"
    
    if command -v free >/dev/null 2>&1; then
        local memory_info=$(free -h | grep Mem)
        log INFO "  Memory: $memory_info"
    fi
    
    if command -v df >/dev/null 2>&1; then
        local disk_info=$(df -h /app | tail -1)
        log INFO "  Disk: $disk_info"
    fi
}

# Main execution logic
main() {
    case "${1:-start}" in
        "start")
            log INFO "=== Starting $APP_NAME ==="
            show_system_info
            preflight_checks
            validate_environment
            wait_for_dependencies
            start_application
            ;;
        
        "health")
            health_check
            ;;
        
        "check")
            validate_environment && wait_for_dependencies
            ;;
        
        "info")
            show_system_info
            ;;
        
        "test")
            log INFO "Running connection tests..."
            validate_environment
            wait_for_dependencies
            log INFO "All tests passed"
            ;;
        
        "stop")
            if is_service_running; then
                log INFO "Stopping service..."
                kill -TERM "$(cat /tmp/scraper_service.pid)"
                log INFO "Stop signal sent"
            else
                log INFO "Service is not running"
            fi
            ;;
        
        "restart")
            $0 stop
            sleep 2
            $0 start
            ;;
        
        "status")
            if is_service_running; then
                log INFO "Service is running (PID: $(cat /tmp/scraper_service.pid))"
                exit 0
            else
                log INFO "Service is not running"
                exit 1
            fi
            ;;
        
        *)
            echo "Usage: $0 {start|health|check|info|test|stop|restart|status}"
            echo ""
            echo "Commands:"
            echo "  start   - Start the scraper service (default)"
            echo "  health  - Perform health check"
            echo "  check   - Validate environment and dependencies"
            echo "  info    - Show system information"
            echo "  test    - Run connection tests"
            echo "  stop    - Stop the service"
            echo "  restart - Restart the service"
            echo "  status  - Check service status"
            exit 1
            ;;
    esac
}

# Execute main function with all arguments
main "$@"