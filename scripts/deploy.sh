#!/usr/bin/env bash
# Local Deployment Script for InteractHub (self-hosted runner)
# This script is intended to be used with a self-hosted GitHub Actions runner.
# Usage: bash deploy.sh [IMAGE_TAG]
# Example: bash deploy.sh sha-a1b2c3d
set -euo pipefail

TARGET_TAG="${1:-latest}"
APP_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/InteractHub_API"
HEALTH_CHECK_URL="http://localhost:5153/health"
HEALTH_MAX_RETRIES=12
HEALTH_RETRY_INTERVAL=5
LOG_LINES=50

RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
CYAN='\033[0;36m'
NC='\033[0m'

echo -e "${CYAN}[Local Deploy] =============================================${NC}"
echo -e "${CYAN}[Local Deploy] Target Tag : ${TARGET_TAG}${NC}"
echo -e "${CYAN}[Local Deploy] App Dir    : ${APP_DIR}${NC}"
echo -e "${CYAN}[Local Deploy] =============================================${NC}"

cd "${APP_DIR}"

if [ ! -f .env ]; then
    echo -e "${RED}[ERROR] .env not found. Copy .env.example to .env first.${NC}"
    exit 1
fi

echo -e "\n${YELLOW}[1/3] Building and starting containers (tag: ${TARGET_TAG})...${NC}"
IMAGE_TAG="${TARGET_TAG}" docker compose up -d --build api worker

echo -e "\n${YELLOW}[2/3] Probing health endpoint: ${HEALTH_CHECK_URL}${NC}"
HEALTH_PASSED=false

for i in $(seq 1 ${HEALTH_MAX_RETRIES}); do
    HTTP_STATUS=$(curl -s -o /dev/null -w "%{http_code}" "${HEALTH_CHECK_URL}" || echo "000")

    if [ "${HTTP_STATUS}" -eq 200 ]; then
        HEALTH_PASSED=true
        echo -e "${GREEN}[OK] Health check passed (HTTP 200) on attempt ${i}/${HEALTH_MAX_RETRIES}${NC}"
        break
    fi

    echo -e "${YELLOW}Attempt ${i}/${HEALTH_MAX_RETRIES}: HTTP ${HTTP_STATUS}. Waiting ${HEALTH_RETRY_INTERVAL}s...${NC}"
    sleep "${HEALTH_RETRY_INTERVAL}"
done

if [ "${HEALTH_PASSED}" = false ]; then
    echo -e "\n${RED}[CRITICAL] Health check failed after ${HEALTH_MAX_RETRIES} attempts!${NC}"
    echo -e "${RED}[CRITICAL] Dumping container logs:${NC}"
    docker compose logs --tail=${LOG_LINES} api
    exit 1
fi

echo -e "\n${YELLOW}[3/3] Cleaning up stale Docker images (older than 24h)...${NC}"
docker image prune -f --filter "until=24h"

echo -e "\n${GREEN}============================================================${NC}"
echo -e "${GREEN}[SUCCESS] InteractHub release '${TARGET_TAG}' is LIVE!${NC}"
echo -e "${GREEN}============================================================${NC}"
