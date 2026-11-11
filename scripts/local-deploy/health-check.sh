#!/bin/bash
# SailboatNexus Health Check Script
# Checks the health of all SailboatNexus services
#
# Usage: ./health-check.sh [--json] [--alert]
#
# Options:
#   --json   Output in JSON format (for monitoring systems)
#   --alert  Send alerts on failures (requires configuration)
set -e

# Colors
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m'

# Configuration
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(dirname "$(dirname "$SCRIPT_DIR")")"
ENV_FILE="$PROJECT_DIR/.env"
COMPOSE_VARS_FILE="$PROJECT_DIR/config/local-deploy.env"

# Parse arguments
JSON_OUTPUT=false
SEND_ALERTS=false

for arg in "$@"; do
    case $arg in
        --json)
            JSON_OUTPUT=true
            shift
            ;;
        --alert)
            SEND_ALERTS=true
            shift
            ;;
    esac
done

# Load environment (non-secrets first, then secrets)
if [[ -f "$COMPOSE_VARS_FILE" ]]; then
    source "$COMPOSE_VARS_FILE"
fi
if [[ -f "$ENV_FILE" ]]; then
    source "$ENV_FILE"
fi

# Initialize results
declare -A HEALTH_STATUS
OVERALL_HEALTHY=true
TIMESTAMP=$(date -u +"%Y-%m-%dT%H:%M:%SZ")

# Check Functions
check_container() {
    local name=$1
    local container_name=$2

    if docker ps --format '{{.Names}}' | grep -q "^${container_name}$"; then
        local health=$(docker inspect --format='{{.State.Health.Status}}' "$container_name" 2>/dev/null || echo "none")
        local status=$(docker inspect --format='{{.State.Status}}' "$container_name" 2>/dev/null)

        if [[ "$health" == "healthy" ]] || [[ "$health" == "none" && "$status" == "running" ]]; then
            HEALTH_STATUS["$name"]="healthy"
            return 0
        else
            HEALTH_STATUS["$name"]="unhealthy"
            OVERALL_HEALTHY=false
            return 1
        fi
    else
        HEALTH_STATUS["$name"]="not_running"
        OVERALL_HEALTHY=false
        return 1
    fi
}

check_http_endpoint() {
    local name=$1
    local url=$2
    local expected_code=${3:-200}

    local response_code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 10 "$url" 2>/dev/null || echo "000")

    if [[ "$response_code" == "$expected_code" ]]; then
        HEALTH_STATUS["$name"]="healthy"
        return 0
    else
        HEALTH_STATUS["$name"]="unhealthy ($response_code)"
        OVERALL_HEALTHY=false
        return 1
    fi
}

check_disk_space() {
    local threshold=${1:-90}
    local usage=$(df -h / | awk 'NR==2 {print $5}' | sed 's/%//')

    if [[ "$usage" -lt "$threshold" ]]; then
        HEALTH_STATUS["disk_space"]="healthy (${usage}%)"
        return 0
    else
        HEALTH_STATUS["disk_space"]="warning (${usage}%)"
        if [[ "$usage" -ge 95 ]]; then
            OVERALL_HEALTHY=false
        fi
        return 1
    fi
}

check_memory() {
    local threshold=${1:-90}
    local usage=$(free | awk '/Mem:/ {printf("%.0f", $3/$2 * 100)}')

    if [[ "$usage" -lt "$threshold" ]]; then
        HEALTH_STATUS["memory"]="healthy (${usage}%)"
        return 0
    else
        HEALTH_STATUS["memory"]="warning (${usage}%)"
        if [[ "$usage" -ge 95 ]]; then
            OVERALL_HEALTHY=false
        fi
        return 1
    fi
}

# Run Health Checks
if [[ "$JSON_OUTPUT" != true ]]; then
    echo -e "${BLUE}"
    echo "=============================================="
    echo "    SailboatNexus Health Check"
    echo "=============================================="
    echo -e "${NC}"
    echo "Timestamp: $TIMESTAMP"
    echo ""
fi

# Container health checks
# Note: Frontend is served by backend container (no separate frontend container)
check_container "backend" "sailnexus-backend" || true
check_container "scraper" "sailnexus-scraper" || true
check_container "sqlserver" "sailnexus-sqlserver" || true
check_container "redis" "sailnexus-redis" || true
check_container "qdrant" "sailnexus-qdrant" || true
check_container "tunnel" "sailnexus-tunnel" || true
check_container "flaresolverr" "sailnexus-flaresolverr" || true
check_container "watchtower" "sailnexus-watchtower" || true

# HTTP endpoint checks (internal - these may not be exposed externally)
# Backend runs on port 80 inside container, may be mapped differently
check_http_endpoint "backend_health" "http://localhost:80/health" || true
check_http_endpoint "scraper_health" "http://localhost:8001/api/v1/health" || true

# System resource checks
check_disk_space 90 || true
check_memory 90 || true

# Output Results
if [[ "$JSON_OUTPUT" == true ]]; then
    # JSON output for monitoring systems
    echo "{"
    echo "  \"timestamp\": \"$TIMESTAMP\","
    echo "  \"overall_healthy\": $OVERALL_HEALTHY,"
    echo "  \"services\": {"

    first=true
    for key in "${!HEALTH_STATUS[@]}"; do
        if [[ "$first" != true ]]; then
            echo ","
        fi
        first=false
        echo -n "    \"$key\": \"${HEALTH_STATUS[$key]}\""
    done

    echo ""
    echo "  }"
    echo "}"
else
    # Human-readable output
    echo -e "${BLUE}Container Status:${NC}"
    for service in backend scraper sqlserver redis qdrant tunnel flaresolverr watchtower; do
        status="${HEALTH_STATUS[$service]:-unknown}"
        if [[ "$status" == "healthy" ]]; then
            echo -e "  $service: ${GREEN}$status${NC}"
        elif [[ "$status" == "not_running" ]]; then
            echo -e "  $service: ${RED}$status${NC}"
        else
            echo -e "  $service: ${YELLOW}$status${NC}"
        fi
    done

    echo ""
    echo -e "${BLUE}Endpoint Status:${NC}"
    for endpoint in backend_health scraper_health; do
        status="${HEALTH_STATUS[$endpoint]:-unknown}"
        if [[ "$status" == "healthy" ]]; then
            echo -e "  $endpoint: ${GREEN}$status${NC}"
        else
            echo -e "  $endpoint: ${YELLOW}$status${NC}"
        fi
    done

    echo ""
    echo -e "${BLUE}System Resources:${NC}"
    for resource in disk_space memory; do
        status="${HEALTH_STATUS[$resource]:-unknown}"
        if [[ "$status" == *"healthy"* ]]; then
            echo -e "  $resource: ${GREEN}$status${NC}"
        else
            echo -e "  $resource: ${YELLOW}$status${NC}"
        fi
    done

    echo ""
    if [[ "$OVERALL_HEALTHY" == true ]]; then
        echo -e "${GREEN}=============================================="
        echo "    Overall Status: HEALTHY"
        echo "==============================================${NC}"
    else
        echo -e "${RED}=============================================="
        echo "    Overall Status: UNHEALTHY"
        echo "==============================================${NC}"
        echo ""
        echo "Run the following to see container logs:"
        echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml logs -f"
    fi
fi

# Send Alerts (if configured)
if [[ "$SEND_ALERTS" == true ]] && [[ "$OVERALL_HEALTHY" != true ]]; then
    # Check if SendGrid is configured
    if [[ -n "$SENDGRID_API_KEY" ]]; then
        echo ""
        echo -e "${YELLOW}Sending health alert email...${NC}"

        # Construct alert message
        ALERT_BODY="SailboatNexus Health Check Alert\n\nTimestamp: $TIMESTAMP\n\nUnhealthy Services:\n"
        for key in "${!HEALTH_STATUS[@]}"; do
            if [[ "${HEALTH_STATUS[$key]}" != "healthy"* ]]; then
                ALERT_BODY="$ALERT_BODY- $key: ${HEALTH_STATUS[$key]}\n"
            fi
        done

        # This would integrate with your email service
        # For now, just log it
        echo "$ALERT_BODY"
    fi
fi

# Exit with appropriate code
if [[ "$OVERALL_HEALTHY" == true ]]; then
    exit 0
else
    exit 1
fi
