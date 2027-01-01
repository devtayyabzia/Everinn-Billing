#!/usr/bin/env bash
# Deploy the Billing API on an EC2 host. Based on Everinn's deploy/api/deploy.sh.
#
# Expects the following layout in the directory this script is run from:
#   ./app/Billing.WebApi.dll                  (published output)
#   ./release.env                             (RELEASE_ID, SOURCE_COMMIT, BUILT_AT)
#   ./systemd/billing-api-staging.service     (installed once by hand on first setup)
#
# Environment variables (set by the CI workflow or operator):
#   API_DEPLOY_PATH   live directory for the service   (default: /opt/billing-staging/api)
#   API_SERVICE_NAME  systemd unit name                (default: billing-api-staging)
#   API_ENV_FILE      persistent env file on the host  (default: ${API_DEPLOY_PATH%/api}/config/api.env)
#   API_RUN_USER      user for the live files          (default: www-data)
#   API_RUN_GROUP     group for the live files         (default: www-data)
#   API_HEALTH_URL    health check URL                 (default: http://127.0.0.1:5226/health)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

APP_SOURCE="${SCRIPT_DIR}/app"
LIVE_DIR="${API_DEPLOY_PATH:-/opt/billing-staging/api}"
PREVIOUS_DIR="${LIVE_DIR}.previous"
SERVICE_NAME="${API_SERVICE_NAME:-billing-api-staging}"
ENV_FILE="${API_ENV_FILE:-$(dirname "${LIVE_DIR}")/config/api.env}"

if [[ ! -f release.env ]]; then
  echo "release.env not found in ${SCRIPT_DIR}"
  exit 1
fi

if ! sudo test -f "${ENV_FILE}"; then
  echo "API env file not found at ${ENV_FILE}"
  echo "Create it from deploy/api/.env.example before the first deploy."
  exit 1
fi

if [[ ! -f "${APP_SOURCE}/Billing.WebApi.dll" ]]; then
  echo "Published API artifacts not found in ${APP_SOURCE}"
  exit 1
fi

if [[ ! -f "/etc/systemd/system/${SERVICE_NAME}.service" ]]; then
  echo "systemd unit ${SERVICE_NAME}.service is not installed."
  echo "See deploy/DEPLOYMENT.md for first-time setup."
  exit 1
fi

set -a
# shellcheck disable=SC1091
source release.env
set +a

echo "Deploying API release ${RELEASE_ID} to ${LIVE_DIR}"

if [[ -d "${LIVE_DIR}" ]]; then
  sudo rm -rf "${PREVIOUS_DIR}"
  sudo cp -a "${LIVE_DIR}" "${PREVIOUS_DIR}"
fi

rollback() {
  # An empty previous folder means this was the first deploy: there is nothing to go back to.
  if sudo test -f "${PREVIOUS_DIR}/Billing.WebApi.dll"; then
    echo "Rolling back API to previous release..."
    sudo rm -rf "${LIVE_DIR}"
    sudo mv "${PREVIOUS_DIR}" "${LIVE_DIR}"
    sudo systemctl restart "${SERVICE_NAME}"
  fi
}

trap 'if [[ $? -ne 0 ]]; then rollback; fi' EXIT

sudo mkdir -p "${LIVE_DIR}"
sudo rm -rf "${LIVE_DIR:?}"/*
sudo cp -a "${APP_SOURCE}/." "${LIVE_DIR}/"
# The environment and address come from systemd, never from the secrets file.
sudo bash -c "grep -v -E '^(ASPNETCORE_URLS|DOTNET_ENVIRONMENT|ASPNETCORE_ENVIRONMENT)=' '${ENV_FILE}' > '${LIVE_DIR}/.env'"
sudo chown -R "${API_RUN_USER:-www-data}:${API_RUN_GROUP:-www-data}" "${LIVE_DIR}"
sudo chmod 600 "${LIVE_DIR}/.env"

UPLOAD_PATH="$(sudo grep -i -E '^FileStorage__LocalStorage__UploadPath=' "${ENV_FILE}" | head -1 | cut -d= -f2- | tr -d "\"'\r" || true)"
if [[ -z "${UPLOAD_PATH}" ]]; then
  echo "FILESTORAGE__LOCALSTORAGE__UPLOADPATH is not set in ${ENV_FILE}."
  echo "Without it, uploaded files are deleted by the next deploy."
  exit 1
fi
sudo mkdir -p "${UPLOAD_PATH}"
sudo chown -R "${API_RUN_USER:-www-data}:${API_RUN_GROUP:-www-data}" "${UPLOAD_PATH}"

UNIT_SOURCE="${SCRIPT_DIR}/systemd/${SERVICE_NAME}.service"
if [[ -f "${UNIT_SOURCE}" ]]; then
  sudo cp "${UNIT_SOURCE}" "/etc/systemd/system/${SERVICE_NAME}.service"
  sudo systemctl daemon-reload
fi

sudo systemctl restart "${SERVICE_NAME}"

HEALTH_URL="${API_HEALTH_URL:-http://127.0.0.1:5226/health}"
for attempt in $(seq 1 30); do
  if curl -fsS "${HEALTH_URL}" >/dev/null; then
    echo "${RELEASE_ID}" > .previous_release
    echo "API deploy successful (${RELEASE_ID})"
    trap - EXIT
    exit 0
  fi
  echo "Waiting for API health check (${attempt}/30)..."
  sleep 2
done

echo "API health check failed. See: journalctl -u ${SERVICE_NAME} -n 100"
exit 1
