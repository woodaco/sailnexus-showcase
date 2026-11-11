#!/bin/bash
# Deploy SailboatNexus on a local server.
#
# Usage: ./deploy.sh [--build] [--migrate] [--force]
#   --build    Force rebuild of all images
#   --migrate  Run database migrations after deployment
#   --force    Skip confirmation prompts

set -e

# Colors
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m'

# Script directory
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(dirname "$(dirname "$SCRIPT_DIR")")"
COMPOSE_FILE="$PROJECT_DIR/docker-compose.local.yml"
ENV_FILE="$PROJECT_DIR/.env"
COMPOSE_VARS_FILE="$PROJECT_DIR/config/local-deploy.env"

# Parse arguments
BUILD_FLAG=""
MIGRATE=false
FORCE=false

for arg in "$@"; do
    case $arg in
        --build)
            BUILD_FLAG="--build"
            shift
            ;;
        --migrate)
            MIGRATE=true
            shift
            ;;
        --force)
            FORCE=true
            shift
            ;;
    esac
done

echo -e "${BLUE}"
echo "=============================================="
echo "    SailboatNexus Deployment"
echo "=============================================="
echo -e "${NC}"

# Pre-flight Checks
echo -e "${YELLOW}Running pre-flight checks...${NC}"

# Check if .env (secrets) exists
if [[ ! -f "$ENV_FILE" ]]; then
    echo -e "${RED}Error: .env file not found!${NC}"
    echo "Run: ./scripts/local-deploy/generate-secrets.sh"
    exit 1
fi

# Check if compose vars (non-secrets) exists
if [[ ! -f "$COMPOSE_VARS_FILE" ]]; then
    echo -e "${RED}Error: $COMPOSE_VARS_FILE not found!${NC}"
    echo "Run: ./scripts/local-deploy/generate-secrets.sh"
    exit 1
fi

# Load environment (non-secrets first, then secrets)
source "$COMPOSE_VARS_FILE"
source "$ENV_FILE"

# Check required variables
REQUIRED_VARS=(
    "GITHUB_USERNAME"
    "CLOUDFLARE_TUNNEL_TOKEN"
    "SQL_PASSWORD"
    "REDIS_PASSWORD"
    "JWT_SECRET_KEY"
    "PYTHON_SCRAPER_API_KEY"
    "PYTHON_SCRAPER_SIGNING_SECRET"
    "ADMIN_EMAIL"
    "ADMIN_PASSWORD"
)

MISSING_VARS=()
for var in "${REQUIRED_VARS[@]}"; do
    if [[ -z "${!var}" ]] || [[ "${!var}" == "your-"* ]] || [[ "${!var}" == "REPLACE_"* ]]; then
        MISSING_VARS+=("$var")
    fi
done

if [[ ${#MISSING_VARS[@]} -gt 0 ]]; then
    echo -e "${RED}Error: Missing or unconfigured required variables:${NC}"
    for var in "${MISSING_VARS[@]}"; do
        echo "  - $var"
    done
    echo ""
    echo "Please configure these in:"
    echo "  - $COMPOSE_VARS_FILE (non-secrets)"
    echo "  - $ENV_FILE (secrets)"
    exit 1
fi

# Check Docker is running
if ! docker info > /dev/null 2>&1; then
    echo -e "${RED}Error: Docker is not running!${NC}"
    echo "Start Docker with: sudo systemctl start docker"
    exit 1
fi

echo -e "${GREEN}Pre-flight checks passed.${NC}"
echo ""

# Password Change Detection
ENV_HASH_FILE="$PROJECT_DIR/.env.passwords.hash"

# Create hash of current passwords
CURRENT_HASH=$(echo "${SQL_PASSWORD}${REDIS_PASSWORD}" | sha256sum | cut -d' ' -f1)

if [[ -f "$ENV_HASH_FILE" ]]; then
    STORED_HASH=$(cat "$ENV_HASH_FILE")
    if [[ "$CURRENT_HASH" != "$STORED_HASH" ]]; then
        echo -e "${RED}WARNING: Database passwords have changed since last deployment!${NC}"
        echo ""
        echo "SQL Server and Redis store passwords at initialization time."
        echo "You must delete their volumes for the new passwords to work."
        echo ""
        if [[ "$FORCE" != true ]]; then
            read -p "Delete database volumes and start fresh? (y/N) " -n 1 -r
            echo
            if [[ $REPLY =~ ^[Yy]$ ]]; then
                echo -e "${YELLOW}Stopping services and removing volumes...${NC}"
                docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" down -v 2>/dev/null || true
                echo -e "${GREEN}Volumes removed. Databases will be reinitialized.${NC}"
            else
                echo -e "${YELLOW}Continuing with old passwords in volumes.${NC}"
                echo "If you get auth errors, run: docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml down -v"
            fi
        fi
    fi
fi

# Save current password hash
echo "$CURRENT_HASH" > "$ENV_HASH_FILE"

# Confirmation
if [[ "$FORCE" != true ]]; then
    echo -e "${YELLOW}Deployment Configuration:${NC}"
    echo "  Domain: $DOMAIN_NAME"
    echo "  Compose file: $COMPOSE_FILE"
    echo "  Build flag: ${BUILD_FLAG:-'(use cached)'}"
    echo "  Run migrations: $MIGRATE"
    echo ""
    read -p "Continue with deployment? (y/N) " -n 1 -r
    echo
    if [[ ! $REPLY =~ ^[Yy]$ ]]; then
        echo -e "${RED}Deployment cancelled.${NC}"
        exit 1
    fi
fi

# Backup existing database (if running)
if docker ps | grep -q sailnexus-sqlserver; then
    echo -e "${YELLOW}Creating database backup before deployment...${NC}"
    "$SCRIPT_DIR/backup.sh" --quick 2>/dev/null || true
fi

# Pull latest images
echo -e "${BLUE}Pulling latest base images...${NC}"
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" pull --ignore-pull-failures 2>/dev/null || true

# Build and Deploy
echo -e "${BLUE}Building and deploying services...${NC}"
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" up -d $BUILD_FLAG

# Wait for services to be healthy
echo -e "${YELLOW}Waiting for services to be healthy...${NC}"
echo "(First deployment may take 3-5 minutes for SQL Server initialization)"
echo ""

# Services and their timeouts in seconds (SQL Server needs longest on first boot)
declare -A SERVICE_TIMEOUTS
SERVICE_TIMEOUTS=(
    ["sailnexus-sqlserver"]=300
    ["sailnexus-redis"]=120
    ["sailnexus-backend"]=180
    ["sailnexus-scraper"]=180
)

for service in "${!SERVICE_TIMEOUTS[@]}"; do
    timeout=${SERVICE_TIMEOUTS[$service]}
    elapsed=0
    echo -n "  Waiting for $service..."

    while [[ $elapsed -lt $timeout ]]; do
        status=$(docker inspect --format='{{.State.Status}}' "$service" 2>/dev/null || echo "not_found")
        health=$(docker inspect --format='{{.State.Health.Status}}' "$service" 2>/dev/null || echo "none")

        if [[ "$health" == "healthy" ]]; then
            echo -e " ${GREEN}healthy${NC} (${elapsed}s)"
            break
        fi

        if [[ "$status" == "running" && "$health" == "none" ]]; then
            echo -e " ${GREEN}running${NC} (${elapsed}s)"
            break
        fi

        if [[ "$health" == "unhealthy" ]]; then
            echo -e " ${RED}unhealthy${NC}"
            break
        fi

        # Container stuck waiting for dependencies - try to start it
        if [[ "$status" == "created" && $elapsed -gt 30 ]]; then
            docker start "$service" 2>/dev/null || true
        fi

        sleep 5
        elapsed=$((elapsed + 5))
    done

    if [[ $elapsed -ge $timeout ]]; then
        echo -e " ${YELLOW}timeout after ${timeout}s${NC}"
    fi
done

# Kick compose again to start any remaining dependent services
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" up -d --no-recreate 2>/dev/null || true

# Run Migrations (if requested)
if [[ "$MIGRATE" == true ]]; then
    echo -e "${BLUE}Running database migrations...${NC}"

    # Wait a bit more for SQL Server to be fully ready
    sleep 10

    docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" exec -T backend \
        dotnet ef database update --context SailboatNexusContext 2>/dev/null || \
        echo -e "${YELLOW}Migration may have already been applied or failed.${NC}"

    docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" exec -T backend \
        dotnet ef database update --context IdentityContext 2>/dev/null || \
        echo -e "${YELLOW}Identity migration may have already been applied or failed.${NC}"
fi

# Health Check
echo -e "${BLUE}Running health checks...${NC}"

# Check backend health
BACKEND_HEALTH=$(docker inspect --format='{{.State.Health.Status}}' sailnexus-backend 2>/dev/null || echo "unknown")
echo "  Backend: $BACKEND_HEALTH"

# Check tunnel is running
TUNNEL_STATUS=$(docker inspect --format='{{.State.Status}}' sailnexus-tunnel 2>/dev/null || echo "not running")
echo "  Cloudflare Tunnel: $TUNNEL_STATUS"

# Done!
echo ""
echo -e "${GREEN}=============================================="
echo "    Deployment Complete!"
echo "==============================================${NC}"
echo ""
echo -e "Your application should now be accessible at:"
echo -e "  ${BLUE}https://$DOMAIN_NAME${NC}"
echo ""
echo "Check service status with:"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml ps"
echo ""
echo "View logs with:"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml logs -f"
echo ""
echo "If you're seeing issues, check:"
echo "  1. Cloudflare Tunnel is configured correctly"
echo "  2. DNS is pointing to Cloudflare"
echo "  3. Backend logs: docker logs sailnexus-backend"
