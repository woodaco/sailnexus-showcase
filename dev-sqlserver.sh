#!/bin/bash
# =============================================================================
# SailNexus Development SQL Server Container Manager
# =============================================================================
# Manages a shared SQL Server 2022 container for local development.
#
# Usage: ./dev-sqlserver.sh start|stop|status|logs
#
# Environment variables:
#   DEV_SA_PASSWORD  - SA password (default: DevPassword123!)
#   DEV_SQL_PORT     - Host port to map (default: 1433)
# =============================================================================
set -euo pipefail

CONTAINER_NAME="dev-sqlserver"
SA_PASSWORD="${DEV_SA_PASSWORD:-DevPassword123!}"
PORT="${DEV_SQL_PORT:-1433}"
IMAGE="mcr.microsoft.com/mssql/server:2022-latest"
VOLUME_NAME="dev-sqlserver-data"
HEALTH_TIMEOUT=60

GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m'

wait_for_healthy() {
  echo -e "${YELLOW}Waiting for SQL Server to be ready (up to ${HEALTH_TIMEOUT}s)...${NC}"
  for i in $(seq 1 "$HEALTH_TIMEOUT"); do
    if docker exec "$CONTAINER_NAME" /opt/mssql-tools18/bin/sqlcmd \
        -S localhost -U sa -P "$SA_PASSWORD" -C -Q "SELECT 1" -b -o /dev/null 2>/dev/null; then
      echo -e "${GREEN}SQL Server is ready on localhost:${PORT}${NC}"
      return 0
    fi
    sleep 1
  done
  echo -e "${RED}Timeout waiting for SQL Server after ${HEALTH_TIMEOUT}s${NC}"
  echo -e "${YELLOW}Container may still be starting. Check: $0 status${NC}"
  return 1
}

cmd_start() {
  if docker ps -q -f "name=^${CONTAINER_NAME}$" | grep -q .; then
    echo -e "${GREEN}SQL Server already running on port ${PORT}${NC}"
    return 0
  fi

  # Container exists but is stopped -- just start it
  if docker ps -aq -f "name=^${CONTAINER_NAME}$" | grep -q .; then
    echo -e "${YELLOW}Starting existing SQL Server container...${NC}"
    docker start "$CONTAINER_NAME"
    wait_for_healthy
    return $?
  fi

  # Create and run a new container
  echo -e "${YELLOW}Creating SQL Server dev container...${NC}"
  docker run -d \
    --name "$CONTAINER_NAME" \
    -e "ACCEPT_EULA=Y" \
    -e "MSSQL_SA_PASSWORD=${SA_PASSWORD}" \
    -e "MSSQL_PID=Express" \
    -p "${PORT}:1433" \
    -v "${VOLUME_NAME}:/var/opt/mssql" \
    --restart unless-stopped \
    --health-cmd "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"\${MSSQL_SA_PASSWORD}\" -C -Q \"SELECT 1\" -b -o /dev/null" \
    --health-interval 30s \
    --health-timeout 10s \
    --health-retries 5 \
    --health-start-period 30s \
    "$IMAGE"

  wait_for_healthy
}

cmd_stop() {
  if docker ps -q -f "name=^${CONTAINER_NAME}$" | grep -q .; then
    echo -e "${YELLOW}Stopping SQL Server...${NC}"
    docker stop "$CONTAINER_NAME"
    echo -e "${GREEN}Stopped. Data preserved in '${VOLUME_NAME}' volume.${NC}"
  else
    echo -e "${YELLOW}SQL Server is not running.${NC}"
  fi
}

cmd_status() {
  if docker ps -q -f "name=^${CONTAINER_NAME}$" | grep -q .; then
    local health
    health=$(docker inspect --format='{{.State.Health.Status}}' "$CONTAINER_NAME" 2>/dev/null || echo "unknown")
    echo -e "${GREEN}SQL Server is RUNNING on port ${PORT} (health: ${health})${NC}"
  elif docker ps -aq -f "name=^${CONTAINER_NAME}$" | grep -q .; then
    echo -e "${YELLOW}SQL Server is STOPPED (container exists, data preserved)${NC}"
  else
    echo -e "${RED}SQL Server container does not exist (run 'start' to create)${NC}"
  fi
}

cmd_logs() {
  docker logs "$CONTAINER_NAME" --tail 50 -f
}

case "${1:-start}" in
  start)  cmd_start  ;;
  stop)   cmd_stop   ;;
  status) cmd_status ;;
  logs)   cmd_logs   ;;
  *)
    echo "Usage: $0 {start|stop|status|logs}"
    echo ""
    echo "Commands:"
    echo "  start   Start the dev SQL Server container (creates if needed)"
    echo "  stop    Stop the container (data is preserved)"
    echo "  status  Show container status"
    echo "  logs    Tail container logs"
    exit 1
    ;;
esac
