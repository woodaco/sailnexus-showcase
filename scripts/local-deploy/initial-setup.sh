#!/bin/bash
# SailNexus Initial Setup Script
# Run this ONCE on your server to set up everything for CI/CD deployment
#
# Usage: ./initial-setup.sh
set -e

# Colors
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m'

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(dirname "$(dirname "$SCRIPT_DIR")")"

echo -e "${BLUE}"
echo "=============================================="
echo "    SailNexus Initial Setup"
echo "=============================================="
echo -e "${NC}"

# Step 1: Check prerequisites
echo -e "${YELLOW}[1/5] Checking prerequisites...${NC}"

if ! command -v docker &> /dev/null; then
    echo -e "${RED}Docker not installed. Run setup-server.sh first.${NC}"
    exit 1
fi

if ! command -v docker compose &> /dev/null; then
    echo -e "${RED}Docker Compose not installed. Run setup-server.sh first.${NC}"
    exit 1
fi

echo -e "${GREEN}Prerequisites OK.${NC}"

# Step 2: Generate secrets
echo -e "${YELLOW}[2/5] Generating secure secrets...${NC}"

if [[ -f "$PROJECT_DIR/.env" ]]; then
    echo -e "${YELLOW}.env already exists. Skipping secret generation.${NC}"
else
    "$SCRIPT_DIR/generate-secrets.sh"
fi

if [[ ! -f "$PROJECT_DIR/config/local-deploy.env" ]]; then
    echo -e "${YELLOW}config/local-deploy.env missing. Creating compose vars (non-secrets)...${NC}"
    mkdir -p "$PROJECT_DIR/config"

    read -p "Enter your GitHub username (for GHCR images): " GITHUB_USERNAME
    read -p "Enter your domain name [sailboatnexus.com]: " DOMAIN_NAME
    if [[ -z "$DOMAIN_NAME" ]]; then DOMAIN_NAME="sailboatnexus.com"; fi

    cat > "$PROJECT_DIR/config/local-deploy.env" << EOF
# SailNexus docker-compose.local.yml variables (NON-SECRETS)
GITHUB_USERNAME=$GITHUB_USERNAME
DOMAIN_NAME=$DOMAIN_NAME
EOF
fi

# Step 3: Get GitHub username
echo -e "${YELLOW}[3/5] Configuring GitHub Container Registry...${NC}"

# Load compose vars (non-secrets)
source "$PROJECT_DIR/config/local-deploy.env"

if [[ "$GITHUB_USERNAME" == "your-github-username" ]] || [[ -z "$GITHUB_USERNAME" ]]; then
    echo ""
    read -p "Enter your GitHub username: " GITHUB_USERNAME
    sed -i "s/GITHUB_USERNAME=.*/GITHUB_USERNAME=$GITHUB_USERNAME/" "$PROJECT_DIR/config/local-deploy.env"
    echo -e "${GREEN}GitHub username set to: $GITHUB_USERNAME${NC}"
fi

# Step 4: Login to GitHub Container Registry
echo ""
echo -e "${YELLOW}[4/5] Logging into GitHub Container Registry (ghcr.io)...${NC}"
echo ""
echo "You need a GitHub Personal Access Token (PAT) with 'read:packages' permission."
echo "Create one at: https://github.com/settings/tokens/new"
echo "Select scope: read:packages"
echo ""

# Check if already logged in
if docker pull ghcr.io/$GITHUB_USERNAME/sailnexus-backend:latest &>/dev/null 2>&1; then
    echo -e "${GREEN}Already logged in to GHCR.${NC}"
else
    echo "Enter your GitHub Personal Access Token (PAT):"
    read -s GITHUB_TOKEN
    echo ""

    echo "$GITHUB_TOKEN" | docker login ghcr.io -u "$GITHUB_USERNAME" --password-stdin

    if [[ $? -eq 0 ]]; then
        echo -e "${GREEN}Successfully logged into ghcr.io${NC}"
    else
        echo -e "${RED}Failed to login. Check your token and try again.${NC}"
        exit 1
    fi
fi

# Step 5: Configure Cloudflare Tunnel
echo ""
echo -e "${YELLOW}[5/5] Cloudflare Tunnel Configuration...${NC}"

source "$PROJECT_DIR/.env"

if [[ "$CLOUDFLARE_TUNNEL_TOKEN" == "your-tunnel-token-here" ]] || [[ -z "$CLOUDFLARE_TUNNEL_TOKEN" ]]; then
    echo ""
    echo "You need to create a Cloudflare Tunnel:"
    echo "1. Go to: https://one.dash.cloudflare.com/"
    echo "2. Navigate to: Networks → Tunnels"
    echo "3. Create a new tunnel named 'sailnexus-tunnel'"
    echo "4. Copy the tunnel token"
    echo ""
    read -p "Paste your Cloudflare Tunnel Token: " TUNNEL_TOKEN

    # Escape special characters for sed
    ESCAPED_TOKEN=$(printf '%s\n' "$TUNNEL_TOKEN" | sed -e 's/[\/&]/\\&/g')
    if grep -q "^CLOUDFLARE_TUNNEL_TOKEN=" "$PROJECT_DIR/.env"; then
        sed -i "s/CLOUDFLARE_TUNNEL_TOKEN=.*/CLOUDFLARE_TUNNEL_TOKEN=$ESCAPED_TOKEN/" "$PROJECT_DIR/.env"
    else
        echo "" >> "$PROJECT_DIR/.env"
        echo "CLOUDFLARE_TUNNEL_TOKEN=$TUNNEL_TOKEN" >> "$PROJECT_DIR/.env"
    fi

    echo -e "${GREEN}Tunnel token configured.${NC}"
    echo ""
    echo -e "${YELLOW}IMPORTANT: Configure your tunnel's public hostname in Cloudflare:${NC}"
    echo "  - Subdomain: (leave empty for root)"
    echo "  - Domain: $DOMAIN_NAME"
    echo "  - Type: HTTP"
    echo "  - URL: backend:80"
else
    echo -e "${GREEN}Cloudflare Tunnel already configured.${NC}"
fi

# Done!
echo ""
echo -e "${GREEN}=============================================="
echo "    Initial Setup Complete!"
echo "==============================================${NC}"
echo ""
echo -e "Your server is ready for CI/CD deployment!"
echo ""
echo -e "${YELLOW}How it works:${NC}"
echo "  1. Push code to GitHub"
echo "  2. GitHub Actions builds and pushes images to ghcr.io"
echo "  3. Watchtower (running on your server) detects new images"
echo "  4. Your app updates automatically!"
echo ""
echo -e "${YELLOW}To start the app now:${NC}"
echo "  cd $PROJECT_DIR"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d"
echo ""
echo -e "${YELLOW}To view logs:${NC}"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml logs -f"
echo ""
