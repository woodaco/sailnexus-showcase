# Production-ready Dockerfile for Python Scraper Service
FROM python:3.11-slim

# Set environment variables
ENV PYTHONPATH=/app
ENV PYTHONUNBUFFERED=1
ENV PYTHONDONTWRITEBYTECODE=1

# Install system dependencies
RUN apt-get update && apt-get install -y \
    # Required for Crawl4AI and Playwright
    wget \
    gnupg \
    ca-certificates \
    fonts-liberation \
    libappindicator3-1 \
    libasound2 \
    libasound2-dev \
    libatk-bridge2.0-0 \
    libatk1.0-0 \
    libatspi2.0-0 \
    libcairo-gobject2 \
    libcups2 \
    libdrm2 \
    libgdk-pixbuf-xlib-2.0-0 \
    libgtk-3-0 \
    libnspr4 \
    libnss3 \
    libpangocairo-1.0-0 \
    libx11-xcb1 \
    libxcomposite1 \
    libxdamage1 \
    libxrandr2 \
    libxss1 \
    libxtst6 \
    xdg-utils \
    # Utilities
    curl \
    git \
    # For entrypoint user switching (gosu for Debian-based images)
    gosu \
    && rm -rf /var/lib/apt/lists/*

# Create app directory
WORKDIR /app

# Create non-root user with home directory
RUN groupadd -r scraper && useradd -r -g scraper -m scraper

# Copy requirements first for better caching
COPY requirements.txt .

# Install Python dependencies (this layer caches well)
RUN pip install --no-cache-dir -r requirements.txt

# Install Playwright browsers and run Crawl4AI setup in one layer
RUN playwright install chromium && crawl4ai-setup

# Copy browsers to scraper user's home directory
RUN mkdir -p /home/scraper/.cache && cp -r /root/.cache/ms-playwright /home/scraper/.cache/ 2>/dev/null || true
RUN chown -R scraper:scraper /home/scraper/.cache

# Copy entrypoint script first (needs to be executable by root)
COPY entrypoint.sh /entrypoint.sh
RUN chmod +x /entrypoint.sh

# Cache busting - placed AFTER expensive dependency installs so that
# pip/playwright/crawl4ai layers stay cached even when CACHEBUST changes.
# Only the COPY . . layer below is invalidated.
ARG CACHEBUST=1

# Copy application code (logs/ directory is excluded in .dockerignore)
COPY . .

# Remove any accidentally copied large directories
RUN rm -rf data/ __pycache__/ .git/ node_modules/ **/__pycache__/ || true

# Create logs, data, and fixture directories with proper permissions AFTER copying code
RUN mkdir -p /app/logs /app/data /app/data/seed_data /app/tests/integration/fixtures && chown -R scraper:scraper /app/logs /app/data /app/tests/integration/fixtures

# Set proper permissions for entire app
RUN chown -R scraper:scraper /app

# NOTE: Do NOT switch to scraper user here - entrypoint.sh handles the user switch
# after fixing permissions on mounted volumes

# Expose port
EXPOSE 8001

# Health check with longer start period for dependencies
# Uses shell form so $PYTHON_SCRAPER_API_KEY is expanded at runtime
HEALTHCHECK --interval=30s --timeout=10s --start-period=30s --retries=5 \
  CMD sh -c 'curl -f -H "X-API-Key: $PYTHON_SCRAPER_API_KEY" http://localhost:8001/api/v1/health || exit 1'

# Set entrypoint to fix permissions and then run the command
ENTRYPOINT ["/entrypoint.sh"]

# Start command with delay to ensure dependencies are ready
CMD ["sh", "-c", "sleep 10 && python -m uvicorn main:app --host 0.0.0.0 --port 8001"]
