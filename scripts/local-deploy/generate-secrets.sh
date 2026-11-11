#!/bin/bash
# SailboatNexus Interactive Setup Script
# Generates all secrets and collects required configuration interactively.
# Run this ONCE to set up your .env file - no manual editing needed.
#
# Usage: ./generate-secrets.sh
set -e

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
CYAN='\033[0;36m'
NC='\033[0m' # No Color

clear
echo -e "${BLUE}"
echo "=============================================="
echo "    SailboatNexus Interactive Setup"
echo "=============================================="
echo -e "${NC}"
echo ""
echo "This script will collect all required information and generate"
echo "a complete .env file for your deployment."
echo ""

# FUNCTIONS
# Generate a secure random string
generate_password() {
    local length=$1
    LC_ALL=C tr -dc 'A-Za-z0-9!@#%^&*()_+=' < /dev/urandom | head -c "$length"
}

# Generate alphanumeric only
generate_alphanum() {
    local length=$1
    LC_ALL=C tr -dc 'A-Za-z0-9' < /dev/urandom | head -c "$length"
}

# Generate SQL Server compatible password
generate_sql_password() {
    local upper=$(LC_ALL=C tr -dc 'A-Z' < /dev/urandom | head -c 4)
    local lower=$(LC_ALL=C tr -dc 'a-z' < /dev/urandom | head -c 4)
    local number=$(LC_ALL=C tr -dc '0-9' < /dev/urandom | head -c 4)
    local special=$(LC_ALL=C tr -dc '!@#%^&*' < /dev/urandom | head -c 4)
    local rest=$(LC_ALL=C tr -dc 'A-Za-z0-9!@#%^&*' < /dev/urandom | head -c 16)
    echo "${upper}${lower}${number}${special}${rest}" | fold -w1 | shuf | tr -d '\n'
}

# Prompt for required input
prompt_required() {
    local prompt="$1"
    local var_name="$2"
    local default="$3"
    local value=""

    while [[ -z "$value" ]]; do
        if [[ -n "$default" ]]; then
            echo -en "${CYAN}$prompt ${YELLOW}[$default]${NC}: "
            read value
            value="${value:-$default}"
        else
            echo -en "${CYAN}$prompt${NC}: "
            read value
        fi

        if [[ -z "$value" ]]; then
            echo -e "${RED}This field is required.${NC}"
        fi
    done

    eval "$var_name='$value'"
}

# Prompt for password (hidden input)
prompt_password() {
    local prompt="$1"
    local var_name="$2"
    local value=""
    local confirm=""

    while true; do
        echo -en "${CYAN}$prompt${NC}: "
        read -s value
        echo ""

        if [[ -z "$value" ]]; then
            echo -e "${RED}Password is required.${NC}"
            continue
        fi

        if [[ ${#value} -lt 8 ]]; then
            echo -e "${RED}Password must be at least 8 characters.${NC}"
            continue
        fi

        if ! [[ "$value" =~ [A-Z] ]]; then
            echo -e "${RED}Password must contain an uppercase letter.${NC}"
            continue
        fi

        if ! [[ "$value" =~ [a-z] ]]; then
            echo -e "${RED}Password must contain a lowercase letter.${NC}"
            continue
        fi

        if ! [[ "$value" =~ [0-9] ]]; then
            echo -e "${RED}Password must contain a digit.${NC}"
            continue
        fi

        echo -en "${CYAN}Confirm password${NC}: "
        read -s confirm
        echo ""

        if [[ "$value" != "$confirm" ]]; then
            echo -e "${RED}Passwords do not match. Try again.${NC}"
            continue
        fi

        break
    done

    eval "$var_name='$value'"
}

# Prompt for optional input
prompt_optional() {
    local prompt="$1"
    local var_name="$2"
    local default="$3"

    if [[ -n "$default" ]]; then
        echo -en "${CYAN}$prompt ${YELLOW}[$default]${NC}: "
    else
        echo -en "${CYAN}$prompt ${YELLOW}(press Enter to skip)${NC}: "
    fi
    read value
    value="${value:-$default}"

    eval "$var_name='$value'"
}

# COLLECT USER INPUT
echo -e "${GREEN}=== GitHub Configuration ===${NC}"
echo "Your GitHub username is used to pull container images from GHCR."
echo ""
prompt_required "GitHub username (lowercase)" GITHUB_USERNAME

echo ""
echo -e "${GREEN}=== Domain Configuration ===${NC}"
echo ""
prompt_required "Domain name" DOMAIN_NAME "sailboatnexus.com"

echo ""
echo -e "${GREEN}=== Cloudflare Tunnel ===${NC}"
echo "Get your tunnel token from: https://one.dash.cloudflare.com/"
echo "Go to: Networks -> Tunnels -> Create a tunnel -> Copy token"
echo ""
prompt_required "Cloudflare Tunnel Token" CLOUDFLARE_TUNNEL_TOKEN

echo ""
echo -e "${GREEN}=== Admin Account ===${NC}"
echo "This creates the initial SuperAdmin user for your application."
echo ""
prompt_required "Admin email address" ADMIN_EMAIL
prompt_password "Admin password (8+ chars, uppercase, lowercase, digit)" ADMIN_PASSWORD

echo ""
echo -e "${GREEN}=== Optional: Email Notifications ===${NC}"
echo "SendGrid is used for sending email notifications (optional)."
echo ""
prompt_optional "SendGrid API Key" SENDGRID_API_KEY ""

echo ""
echo -e "${GREEN}=== Optional: Watchtower Notifications ===${NC}"
echo "Get notified when containers are updated."
echo "Examples: discord://token@id, slack://token@workspace/channel"
echo ""
prompt_optional "Notification URL (shoutrrr format)" WATCHTOWER_NOTIFICATION_URL ""

echo ""
echo -e "${GREEN}=== Payment Processing (Stripe) ===${NC}"
echo "Get your keys from: https://dashboard.stripe.com/apikeys"
echo "Use TEST keys for development (sk_test_, pk_test_)"
echo "Use LIVE keys for production (sk_live_, pk_live_)"
echo ""
prompt_optional "Stripe Secret Key (sk_test_... or sk_live_...)" STRIPE_SECRET_KEY ""
prompt_optional "Stripe Publishable Key (pk_test_... or pk_live_...)" STRIPE_PUBLISHABLE_KEY ""
echo ""
echo "Webhook secret is found in: Developers -> Webhooks -> Your endpoint -> Signing secret"
prompt_optional "Stripe Webhook Secret (whsec_...)" STRIPE_WEBHOOK_SECRET ""

echo ""
echo -e "${GREEN}=== Proxy Provider (IPRoyal) ===${NC}"
echo "Residential proxies help bypass IP blocks from boat listing websites."
echo "Get credentials from: https://iproyal.com/dashboard"
echo ""
prompt_optional "IPRoyal Username" IPROYAL_USERNAME ""
prompt_optional "IPRoyal Password" IPROYAL_PASSWORD ""
prompt_optional "IPRoyal Host" IPROYAL_HOST "geo.iproyal.com"
prompt_optional "IPRoyal Port" IPROYAL_PORT "12321"
prompt_optional "IPRoyal Country" IPROYAL_COUNTRY "us"

# GENERATE SECRETS
echo ""
echo -e "${YELLOW}Generating cryptographically secure secrets...${NC}"

SQL_PASSWORD=$(generate_sql_password)
REDIS_PASSWORD=$(generate_alphanum 32)
JWT_SECRET_KEY=$(generate_alphanum 64)
PYTHON_SCRAPER_API_KEY=$(generate_alphanum 48)
PYTHON_SCRAPER_SIGNING_SECRET=$(generate_alphanum 72)

# DETERMINE OUTPUT PATH
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
OUTPUT_FILE="${PROJECT_ROOT}/.env"
COMPOSE_VARS_FILE="${PROJECT_ROOT}/config/local-deploy.env"

# Check if .env already exists
if [[ -f "$OUTPUT_FILE" ]]; then
    echo ""
    echo -e "${YELLOW}Warning: $OUTPUT_FILE already exists.${NC}"
    echo -en "Overwrite? (y/N) "
    read -n 1 -r
    echo
    if [[ ! $REPLY =~ ^[Yy]$ ]]; then
        echo -e "${RED}Aborted.${NC}"
        exit 1
    fi
fi

# Check if compose vars file already exists
if [[ -f "$COMPOSE_VARS_FILE" ]]; then
    echo ""
    echo -e "${YELLOW}Warning: $COMPOSE_VARS_FILE already exists.${NC}"
    echo -en "Overwrite? (y/N) "
    read -n 1 -r
    echo
    if [[ ! $REPLY =~ ^[Yy]$ ]]; then
        echo -e "${RED}Aborted.${NC}"
        exit 1
    fi
fi

# WRITE SECRETS FILE (.env)  (secrets only)
cat > "$OUTPUT_FILE" << EOF
# SailNexus Secrets (Local Deployment)
# Generated: $(date -u +"%Y-%m-%d %H:%M:%S UTC")
# SECURITY WARNING: Never commit this file to git!
# CLOUDFLARE
CLOUDFLARE_TUNNEL_TOKEN=${CLOUDFLARE_TUNNEL_TOKEN}

# ADMIN CREDENTIALS
ADMIN_EMAIL=${ADMIN_EMAIL}
ADMIN_PASSWORD=${ADMIN_PASSWORD}

# DATABASE CREDENTIALS (Auto-generated)
SQL_PASSWORD=${SQL_PASSWORD}
REDIS_PASSWORD=${REDIS_PASSWORD}

# SECURITY KEYS (Auto-generated)
JWT_SECRET_KEY=${JWT_SECRET_KEY}
PYTHON_SCRAPER_API_KEY=${PYTHON_SCRAPER_API_KEY}
PYTHON_SCRAPER_SIGNING_SECRET=${PYTHON_SCRAPER_SIGNING_SECRET}

# EMAIL CONFIGURATION
SENDGRID_API_KEY=${SENDGRID_API_KEY}

# WATCHTOWER NOTIFICATIONS
WATCHTOWER_NOTIFICATION_URL=${WATCHTOWER_NOTIFICATION_URL}

# PAYMENT PROCESSING (Stripe)
STRIPE_SECRET_KEY=${STRIPE_SECRET_KEY}
STRIPE_PUBLISHABLE_KEY=${STRIPE_PUBLISHABLE_KEY}
STRIPE_WEBHOOK_SECRET=${STRIPE_WEBHOOK_SECRET}

# PROXY PROVIDER (IPRoyal) - for bypassing IP blocks
IPROYAL_USERNAME=${IPROYAL_USERNAME}
IPROYAL_PASSWORD=${IPROYAL_PASSWORD}
IPROYAL_HOST=${IPROYAL_HOST}
IPROYAL_PORT=${IPROYAL_PORT}
IPROYAL_COUNTRY=${IPROYAL_COUNTRY}
EOF

# WRITE COMPOSE VARS FILE (non-secrets)
mkdir -p "${PROJECT_ROOT}/config"

cat > "$COMPOSE_VARS_FILE" << EOF
# SailNexus Compose Variables (NON-SECRETS)
# Generated: $(date -u +"%Y-%m-%d %H:%M:%S UTC")
#
# This file is intentionally non-secret and is only used for docker compose
# variable interpolation (e.g., image names).
GITHUB_USERNAME=${GITHUB_USERNAME}
DOMAIN_NAME=${DOMAIN_NAME}
EOF

# DOCKER GHCR LOGIN
echo ""
echo -e "${GREEN}=== Docker Registry Authentication ===${NC}"
echo "Watchtower needs to authenticate with GHCR to pull your private images."
echo ""
echo "Do you have a GitHub Personal Access Token with 'read:packages' scope?"
echo "Create one at: https://github.com/settings/tokens (Classic token)"
echo ""
echo -en "Enter your GitHub PAT (or press Enter to skip for now): "
read -s GITHUB_PAT
echo ""

if [[ -n "$GITHUB_PAT" ]]; then
    # Persist for Watchtower (docker-compose.local.yml uses ${GITHUB_PAT})
    echo "" >> "$OUTPUT_FILE"
    echo "# GHCR authentication for Watchtower (secret)" >> "$OUTPUT_FILE"
    echo "GITHUB_PAT=${GITHUB_PAT}" >> "$OUTPUT_FILE"

    echo "$GITHUB_PAT" | docker login ghcr.io -u "$GITHUB_USERNAME" --password-stdin
    if [[ $? -eq 0 ]]; then
        echo -e "${GREEN}Successfully logged into GHCR!${NC}"
    else
        echo -e "${RED}Failed to login to GHCR. You'll need to do this manually.${NC}"
    fi
else
    echo -e "${YELLOW}Skipped. You'll need to run this before Watchtower can pull updates:${NC}"
    echo -e "  echo 'YOUR_PAT' | docker login ghcr.io -u ${GITHUB_USERNAME} --password-stdin"
fi

# SUMMARY
echo ""
echo -e "${GREEN}=============================================="
echo "    Setup Complete!"
echo "==============================================${NC}"
echo ""
echo -e "Configuration saved to: ${BLUE}$OUTPUT_FILE${NC}"
echo -e "Compose vars saved to: ${BLUE}$COMPOSE_VARS_FILE${NC}"
echo ""
echo -e "${YELLOW}Cloudflare Tunnel Configuration:${NC}"
echo "In your Cloudflare dashboard, configure your tunnel with:"
echo "  - Public hostname: ${DOMAIN_NAME}"
echo "  - Service: http://backend:80"
echo ""
echo -e "${YELLOW}To start the application:${NC}"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d"
echo ""
echo -e "${YELLOW}To view logs:${NC}"
echo "  docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml logs -f"
echo ""
echo -e "${RED}IMPORTANT: Keep .env secure and never commit it to git!${NC}"
