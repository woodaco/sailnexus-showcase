#!/bin/bash
# SailboatNexus Restore Script
# Restores SailboatNexus data from a backup
#
# Usage: ./restore.sh <backup_file_or_directory>
#
# Examples:
#   ./restore.sh /opt/sailnexus/backups/sailnexus_backup_20241215_120000.tar.gz
#   ./restore.sh /opt/sailnexus/backups/20241215_120000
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
BACKUP_DIR="${BACKUP_DIR:-/opt/sailnexus/backups}"

# Check arguments
if [[ -z "$1" ]]; then
    echo -e "${RED}Error: No backup file or directory specified.${NC}"
    echo ""
    echo "Usage: $0 <backup_file_or_directory>"
    echo ""
    echo "Available backups:"
    ls -la "$BACKUP_DIR" 2>/dev/null || echo "  No backups found in $BACKUP_DIR"
    exit 1
fi

BACKUP_SOURCE="$1"

# Load environment (non-secrets first, then secrets)
if [[ -f "$COMPOSE_VARS_FILE" ]]; then
    source "$COMPOSE_VARS_FILE"
fi
if [[ -f "$ENV_FILE" ]]; then
    source "$ENV_FILE"
fi

echo -e "${BLUE}"
echo "=============================================="
echo "    SailboatNexus Restore"
echo "=============================================="
echo -e "${NC}"

# Validate Backup Source
echo -e "${YELLOW}Validating backup source...${NC}"

RESTORE_DIR=""

if [[ -f "$BACKUP_SOURCE" ]]; then
    # It's a compressed backup file
    if [[ "$BACKUP_SOURCE" == *.tar.gz ]]; then
        echo "Extracting compressed backup..."
        RESTORE_DIR=$(mktemp -d)
        tar -xzf "$BACKUP_SOURCE" -C "$RESTORE_DIR"
        # Find the extracted directory
        RESTORE_DIR="$RESTORE_DIR/$(ls "$RESTORE_DIR" | head -n1)"
    else
        echo -e "${RED}Error: Unknown backup file format. Expected .tar.gz${NC}"
        exit 1
    fi
elif [[ -d "$BACKUP_SOURCE" ]]; then
    RESTORE_DIR="$BACKUP_SOURCE"
else
    echo -e "${RED}Error: Backup source not found: $BACKUP_SOURCE${NC}"
    exit 1
fi

echo -e "${GREEN}Backup source validated: $RESTORE_DIR${NC}"
echo ""

# Show what will be restored
echo -e "${YELLOW}Backup contents:${NC}"
ls -la "$RESTORE_DIR"
echo ""

# Confirmation
echo -e "${RED}WARNING: This will overwrite existing data!${NC}"
echo ""
read -p "Are you sure you want to restore from this backup? (yes/no) " -r
echo
if [[ ! "$REPLY" == "yes" ]]; then
    echo -e "${RED}Restore cancelled.${NC}"
    exit 1
fi

# Stop Services (except databases)
echo -e "${BLUE}Stopping application services...${NC}"
# Note: Frontend is served by backend container (no separate frontend container)
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" stop backend scraper 2>/dev/null || true

# Restore SQL Server Databases
echo -e "${BLUE}[1/4] Restoring SQL Server databases...${NC}"

if [[ -d "$RESTORE_DIR/databases" ]]; then
    if docker ps | grep -q sailnexus-sqlserver; then
        # Copy backup files into container
        docker cp "$RESTORE_DIR/databases/." sailnexus-sqlserver:/var/opt/mssql/backup/

        # Find and restore each backup file
        for bakfile in "$RESTORE_DIR/databases"/*.bak; do
            if [[ -f "$bakfile" ]]; then
                filename=$(basename "$bakfile")

                # Determine database name from filename
                if [[ "$filename" == *"Identity"* ]]; then
                    dbname="SailboatNexus_Identity"
                else
                    dbname="SailboatNexus"
                fi

                echo "  Restoring $dbname from $filename..."

                # Restore with REPLACE option
                docker exec sailnexus-sqlserver /opt/mssql-tools18/bin/sqlcmd \
                    -S localhost -U sa -P "$SQL_PASSWORD" -C \
                    -Q "RESTORE DATABASE [$dbname] FROM DISK = N'/var/opt/mssql/backup/$filename' WITH REPLACE, RECOVERY" \
                    2>/dev/null || echo -e "${YELLOW}Warning: Failed to restore $dbname (may need manual intervention)${NC}"
            fi
        done

        echo -e "${GREEN}Database restore completed.${NC}"
    else
        echo -e "${YELLOW}SQL Server not running, skipping database restore.${NC}"
    fi
else
    echo -e "${YELLOW}No database backup found in this backup.${NC}"
fi

# Restore Redis
echo -e "${BLUE}[2/4] Restoring Redis...${NC}"

if [[ -d "$RESTORE_DIR/redis" ]]; then
    if docker ps | grep -q sailnexus-redis; then
        # Stop Redis to ensure clean restore
        docker stop sailnexus-redis

        # Copy Redis data
        docker cp "$RESTORE_DIR/redis/." sailnexus-redis:/data/

        # Start Redis
        docker start sailnexus-redis

        echo -e "${GREEN}Redis restore completed.${NC}"
    else
        echo -e "${YELLOW}Redis not running, skipping Redis restore.${NC}"
    fi
else
    echo -e "${YELLOW}No Redis backup found in this backup.${NC}"
fi

# Restore Qdrant
echo -e "${BLUE}[3/4] Restoring Qdrant...${NC}"

if [[ -d "$RESTORE_DIR/qdrant" ]]; then
    if docker ps | grep -q sailnexus-qdrant; then
        # Stop Qdrant
        docker stop sailnexus-qdrant

        # Copy Qdrant storage
        docker cp "$RESTORE_DIR/qdrant/." sailnexus-qdrant:/qdrant/storage/

        # Start Qdrant
        docker start sailnexus-qdrant

        echo -e "${GREEN}Qdrant restore completed.${NC}"
    else
        echo -e "${YELLOW}Qdrant not running, skipping Qdrant restore.${NC}"
    fi
else
    echo -e "${YELLOW}No Qdrant backup found in this backup.${NC}"
fi

# Restore Images
echo -e "${BLUE}[4/4] Restoring images...${NC}"

if [[ -d "$RESTORE_DIR/images" ]]; then
    if docker ps | grep -q sailnexus-backend; then
        docker cp "$RESTORE_DIR/images/." sailnexus-backend:/app/wwwroot/images/
        echo -e "${GREEN}Images restored.${NC}"
    else
        echo -e "${YELLOW}Backend not running, skipping image restore.${NC}"
    fi
else
    echo -e "${YELLOW}No image backup found in this backup.${NC}"
fi

# Restore Environment (optional)
if [[ -f "$RESTORE_DIR/env.backup" ]]; then
    echo ""
    echo -e "${YELLOW}Found environment backup.${NC}"
    read -p "Restore .env file from backup? (y/N) " -n 1 -r
    echo
    if [[ $REPLY =~ ^[Yy]$ ]]; then
        cp "$RESTORE_DIR/env.backup" "$PROJECT_DIR/.env"
        chmod 600 "$PROJECT_DIR/.env"
        echo -e "${GREEN}.env file restored.${NC}"
    fi
fi

# Restart Services
echo -e "${BLUE}Restarting application services...${NC}"
docker compose --env-file "$COMPOSE_VARS_FILE" --env-file "$ENV_FILE" -f "$COMPOSE_FILE" start backend scraper 2>/dev/null || true

# Wait for services to be healthy
echo -e "${YELLOW}Waiting for services to restart...${NC}"

declare -A SERVICE_TIMEOUTS
SERVICE_TIMEOUTS=(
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

        sleep 5
        elapsed=$((elapsed + 5))
    done

    if [[ $elapsed -ge $timeout ]]; then
        echo -e " ${YELLOW}timeout after ${timeout}s${NC}"
    fi
done

# Cleanup
if [[ "$BACKUP_SOURCE" == *.tar.gz ]]; then
    rm -rf "$(dirname "$RESTORE_DIR")"
fi

# Done!
echo ""
echo -e "${GREEN}=============================================="
echo "    Restore Complete!"
echo "==============================================${NC}"
echo ""
echo "Restored from: $BACKUP_SOURCE"
echo ""
echo "Verify the restore by:"
echo "  1. Checking the application: https://$DOMAIN_NAME"
echo "  2. Viewing logs: docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml logs -f"
echo ""
echo -e "${YELLOW}Note: You may need to restart all services if there are issues:${NC}"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml restart"
