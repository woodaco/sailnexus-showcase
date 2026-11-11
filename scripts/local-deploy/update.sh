#!/bin/bash
# SailboatNexus Update Script
# Pulls latest code and redeploys SailboatNexus
#
# Usage: ./update.sh [--no-backup] [--force]
#
# Options:
#   --no-backup  Skip pre-update backup
#   --force      Skip confirmation prompts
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
COMPOSE_FILE="$PROJECT_DIR/docker-compose.local.yml"
ENV_FILE="$PROJECT_DIR/.env"
COMPOSE_VARS_FILE="$PROJECT_DIR/config/local-deploy.env"

# Parse arguments
SKIP_BACKUP=false
FORCE=false

for arg in "$@"; do
    case $arg in
        --no-backup)
            SKIP_BACKUP=true
            shift
            ;;
        --force)
            FORCE=true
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

echo -e "${BLUE}"
echo "=============================================="
echo "    SailboatNexus Update"
echo "=============================================="
echo -e "${NC}"

# Pre-flight Checks
echo -e "${YELLOW}Running pre-flight checks...${NC}"

# Check if we're in a git repository
cd "$PROJECT_DIR"
if ! git rev-parse --is-inside-work-tree > /dev/null 2>&1; then
    echo -e "${RED}Error: Not a git repository. Cannot update.${NC}"
    exit 1
fi

# Check for uncommitted changes
if [[ -n $(git status --porcelain) ]]; then
    echo -e "${YELLOW}Warning: You have uncommitted changes.${NC}"
    git status --short
    echo ""
    if [[ "$FORCE" != true ]]; then
        read -p "Continue anyway? (y/N) " -n 1 -r
        echo
        if [[ ! $REPLY =~ ^[Yy]$ ]]; then
            echo -e "${RED}Update cancelled.${NC}"
            exit 1
        fi
    fi
fi

# Get current and remote versions
CURRENT_COMMIT=$(git rev-parse --short HEAD)
git fetch origin main 2>/dev/null || git fetch origin master 2>/dev/null || true
REMOTE_COMMIT=$(git rev-parse --short origin/main 2>/dev/null || git rev-parse --short origin/master 2>/dev/null)

echo -e "${GREEN}Pre-flight checks passed.${NC}"
echo ""
echo "Current version: $CURRENT_COMMIT"
echo "Latest version:  $REMOTE_COMMIT"
echo ""

if [[ "$CURRENT_COMMIT" == "$REMOTE_COMMIT" ]]; then
    echo -e "${GREEN}Already up to date!${NC}"
    exit 0
fi

# Confirmation
if [[ "$FORCE" != true ]]; then
    echo -e "${YELLOW}This will:${NC}"
    echo "  1. Create a backup of current data (unless --no-backup)"
    echo "  2. Pull the latest code from git"
    echo "  3. Rebuild and restart all containers"
    echo ""
    read -p "Continue with update? (y/N) " -n 1 -r
    echo
    if [[ ! $REPLY =~ ^[Yy]$ ]]; then
        echo -e "${RED}Update cancelled.${NC}"
        exit 1
    fi
fi

# Create Backup
if [[ "$SKIP_BACKUP" != true ]]; then
    echo -e "${BLUE}Creating pre-update backup...${NC}"
    "$SCRIPT_DIR/backup.sh" --quick 2>/dev/null || echo -e "${YELLOW}Warning: Backup failed, continuing anyway...${NC}"
else
    echo -e "${YELLOW}Skipping backup (--no-backup flag used)${NC}"
fi

# Pull Latest Code
echo -e "${BLUE}Pulling latest code...${NC}"

# Stash any local changes
git stash 2>/dev/null || true

# Pull latest
git pull origin main 2>/dev/null || git pull origin master 2>/dev/null

# Restore stashed changes (if any)
git stash pop 2>/dev/null || true

NEW_COMMIT=$(git rev-parse --short HEAD)
echo -e "${GREEN}Updated to: $NEW_COMMIT${NC}"

# Show Changes
echo ""
echo -e "${BLUE}Changes since last update:${NC}"
git log --oneline "$CURRENT_COMMIT..$NEW_COMMIT" | head -10
echo ""

# Rebuild and Deploy
echo -e "${BLUE}Rebuilding containers...${NC}"

# Pull latest base images
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" pull --ignore-pull-failures 2>/dev/null || true

# Rebuild and restart
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" up -d --build

# Wait for Services
echo -e "${YELLOW}Waiting for services to be healthy...${NC}"

# Services and their timeouts in seconds
declare -A SERVICE_TIMEOUTS
SERVICE_TIMEOUTS=(
    ["sailnexus-sqlserver"]=180
    ["sailnexus-redis"]=60
    ["sailnexus-backend"]=180
    ["sailnexus-scraper"]=120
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

        if [[ "$status" == "created" && $elapsed -gt 20 ]]; then
            docker start "$service" 2>/dev/null || true
        fi

        sleep 5
        elapsed=$((elapsed + 5))
    done

    if [[ $elapsed -ge $timeout ]]; then
        echo -e " ${YELLOW}timeout after ${timeout}s${NC}"
    fi
done

# Run Migrations (if needed)
echo ""
echo -e "${BLUE}Checking for database migrations...${NC}"

# Run migrations
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" exec -T backend \
    dotnet ef database update --context SailboatNexusContext 2>/dev/null || \
    echo -e "${YELLOW}No pending migrations or migration failed.${NC}"

docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" exec -T backend \
    dotnet ef database update --context IdentityContext 2>/dev/null || \
    echo -e "${YELLOW}No pending identity migrations or migration failed.${NC}"

# Health Check
echo ""
echo -e "${BLUE}Running health check...${NC}"
"$SCRIPT_DIR/health-check.sh" || true

# Done!
echo ""
echo -e "${GREEN}=============================================="
echo "    Update Complete!"
echo "==============================================${NC}"
echo ""
echo "Updated from $CURRENT_COMMIT to $NEW_COMMIT"
echo ""
echo "Your application should now be accessible at:"
echo -e "  ${BLUE}https://$DOMAIN_NAME${NC}"
echo ""
echo "If you experience issues, you can rollback with:"
echo "  git checkout $CURRENT_COMMIT"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d --build"
