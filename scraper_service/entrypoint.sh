#!/bin/bash
set -e

# This script runs as root initially to fix permissions on mounted volumes,
# then switches to the scraper user to run the application.

echo "Starting entrypoint script as $(whoami)..."

# Create directories if they don't exist
mkdir -p /app/logs /app/data

# Fix permissions for mounted volumes (runs as root so this will work)
chown -R scraper:scraper /app/logs /app/data
chmod -R 755 /app/logs /app/data

echo "✓ Directory permissions configured"
echo "  - Logs: /app/logs (owned by scraper)"
echo "  - Data: /app/data (owned by scraper)"

# Switch to scraper user and execute the main command
echo "Switching to scraper user..."
exec gosu scraper "$@"
