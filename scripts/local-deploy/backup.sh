#!/bin/bash
# Back up SailboatNexus data (databases, Redis, Qdrant, images, configs).
#
# Usage: ./backup.sh [--quick] [--databases-only]
#   --quick          Skip compression (faster, larger files)
#   --databases-only Back up databases only, skip images/configs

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
BACKUP_DIR="${BACKUP_DIR:-/opt/sailnexus/backups}"
COMPOSE_FILE="$PROJECT_DIR/docker-compose.local.yml"
TIMESTAMP=$(date +"%Y%m%d_%H%M%S")
RETENTION_DAYS=7

# Parse arguments
QUICK=false
DB_ONLY=false

for arg in "$@"; do
    case $arg in
        --quick)
            QUICK=true
            shift
            ;;
        --databases-only)
            DB_ONLY=true
            shift
            ;;
    esac
done

# Load environment
if [[ -f "$PROJECT_DIR/.env" ]]; then
    source "$PROJECT_DIR/.env"
fi

echo -e "${BLUE}SailboatNexus Backup${NC}"

# Create backup directory
CURRENT_BACKUP="$BACKUP_DIR/$TIMESTAMP"
mkdir -p "$CURRENT_BACKUP"

echo -e "${YELLOW}Backup directory: $CURRENT_BACKUP${NC}"
echo ""

echo -e "${BLUE}[1/4] Backing up SQL Server databases...${NC}"

if docker ps | grep -q sailnexus-sqlserver; then
    # Create backup inside container
    docker exec sailnexus-sqlserver /opt/mssql-tools18/bin/sqlcmd \
        -S localhost -U sa -P "$SQL_PASSWORD" -C \
        -Q "BACKUP DATABASE [SailboatNexus] TO DISK = N'/var/opt/mssql/backup/SailboatNexus_$TIMESTAMP.bak' WITH FORMAT, INIT, NAME = 'SailboatNexus-Full'" \
        2>/dev/null || echo -e "${YELLOW}Warning: SailboatNexus database backup failed (may not exist yet)${NC}"

    docker exec sailnexus-sqlserver /opt/mssql-tools18/bin/sqlcmd \
        -S localhost -U sa -P "$SQL_PASSWORD" -C \
        -Q "BACKUP DATABASE [SailboatNexus_Identity] TO DISK = N'/var/opt/mssql/backup/SailboatNexus_Identity_$TIMESTAMP.bak' WITH FORMAT, INIT, NAME = 'SailboatNexus_Identity-Full'" \
        2>/dev/null || echo -e "${YELLOW}Warning: Identity database backup failed (may not exist yet)${NC}"

    # Copy backups out of container
    docker cp sailnexus-sqlserver:/var/opt/mssql/backup/. "$CURRENT_BACKUP/databases/" 2>/dev/null || true

    echo -e "${GREEN}Database backups created.${NC}"
else
    echo -e "${YELLOW}SQL Server not running, skipping database backup.${NC}"
fi

# =============================================================================
# Backup Redis
# =============================================================================
echo -e "${BLUE}[2/4] Backing up Redis...${NC}"

if docker ps | grep -q sailnexus-redis; then
    # Trigger Redis save
    docker exec sailnexus-redis redis-cli -a "$REDIS_PASSWORD" BGSAVE 2>/dev/null || true
    sleep 2

    # Copy Redis data
    mkdir -p "$CURRENT_BACKUP/redis"
    docker cp sailnexus-redis:/data/. "$CURRENT_BACKUP/redis/" 2>/dev/null || true

    echo -e "${GREEN}Redis backup created.${NC}"
else
    echo -e "${YELLOW}Redis not running, skipping Redis backup.${NC}"
fi

# =============================================================================
# Backup Qdrant
# =============================================================================
echo -e "${BLUE}[3/4] Backing up Qdrant...${NC}"

if docker ps | grep -q sailnexus-qdrant; then
    mkdir -p "$CURRENT_BACKUP/qdrant"

    # Create snapshot
    curl -s -X POST "http://localhost:6333/snapshots" 2>/dev/null || true
    sleep 2

    # Copy Qdrant storage
    docker cp sailnexus-qdrant:/qdrant/storage/. "$CURRENT_BACKUP/qdrant/" 2>/dev/null || true

    echo -e "${GREEN}Qdrant backup created.${NC}"
else
    echo -e "${YELLOW}Qdrant not running, skipping Qdrant backup.${NC}"
fi

if [[ "$DB_ONLY" != true ]]; then
    echo -e "${BLUE}[4/4] Backing up images and configuration...${NC}"

    # Copy uploaded images from volume
    mkdir -p "$CURRENT_BACKUP/images"
    docker cp sailnexus-backend:/app/wwwroot/images/. "$CURRENT_BACKUP/images/" 2>/dev/null || true

    # Backup .env (without exposing in logs)
    if [[ -f "$PROJECT_DIR/.env" ]]; then
        cp "$PROJECT_DIR/.env" "$CURRENT_BACKUP/env.backup"
        chmod 600 "$CURRENT_BACKUP/env.backup"
    fi

    echo -e "${GREEN}Images and config backed up.${NC}"
else
    echo -e "${YELLOW}[4/4] Skipping images/config (--databases-only)${NC}"
fi

if [[ "$QUICK" != true ]]; then
    echo -e "${BLUE}Compressing backup...${NC}"
    cd "$BACKUP_DIR"
    tar -czf "sailnexus_backup_$TIMESTAMP.tar.gz" "$TIMESTAMP"
    rm -rf "$TIMESTAMP"
    BACKUP_FILE="$BACKUP_DIR/sailnexus_backup_$TIMESTAMP.tar.gz"
    BACKUP_SIZE=$(du -h "$BACKUP_FILE" | cut -f1)
    echo -e "${GREEN}Backup compressed: $BACKUP_FILE ($BACKUP_SIZE)${NC}"
else
    BACKUP_SIZE=$(du -sh "$CURRENT_BACKUP" | cut -f1)
    echo -e "${GREEN}Backup created: $CURRENT_BACKUP ($BACKUP_SIZE)${NC}"
fi

echo -e "${BLUE}Cleaning up old backups (keeping last $RETENTION_DAYS days)...${NC}"
find "$BACKUP_DIR" -name "sailnexus_backup_*.tar.gz" -mtime +$RETENTION_DAYS -delete 2>/dev/null || true
find "$BACKUP_DIR" -maxdepth 1 -type d -name "20*" -mtime +$RETENTION_DAYS -exec rm -rf {} \; 2>/dev/null || true

echo ""
echo -e "${GREEN}Backup complete.${NC}"
echo "Backup location: $BACKUP_DIR"
echo "To restore: ./scripts/local-deploy/restore.sh <backup_file>"
