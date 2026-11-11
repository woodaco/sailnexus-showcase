#!/bin/bash
# F5 Docker Smart Restart - Called by dotnet build pre-build event
# Restarts the Python container (~2s) instead of rebuilding the image.
# Volume mount (./scraper_service:/app) picks up code changes automatically.
echo "============================================"
echo "F5 DOCKER RESTART STARTING"
echo "============================================"

cd "$(dirname "$0")"
./start-dev.sh --f5 --no-backend

EXIT_CODE=$?

if [ $EXIT_CODE -ne 0 ]; then
  echo "============================================"
  echo "RESTART FAILED WITH EXIT CODE $EXIT_CODE"
  echo "============================================"
  exit $EXIT_CODE
fi

echo "============================================"
echo "F5 DOCKER RESTART COMPLETE"
echo "============================================"
exit 0
