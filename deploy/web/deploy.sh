#!/usr/bin/env bash
# Deploy the Billing web bundle on an EC2 host. Based on Everinn's deploy/web/deploy.sh.
#
# Expects the following layout in the directory this script is run from:
#   ./dist/index.html       (vite build output)
#   ./release.env           (RELEASE_ID, SOURCE_COMMIT, BUILT_AT)
#   ./nginx/<site>.conf     (installed on the first deploy)
#
# Environment variables (set by the CI workflow or operator):
#   WEB_DEPLOY_PATH   nginx document root             (default: /var/www/billing-staging)
#   WEB_NGINX_SITE    path of the nginx site          (default: /etc/nginx/sites-available/billing-beta.everinn.io.conf)
#   WEB_HOSTNAME      domain checked after deploying  (default: billing-beta.everinn.io)
#   WEB_RUN_USER      user for the live files         (default: www-data)
#   WEB_RUN_GROUP     group for the live files        (default: www-data)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

DIST_SOURCE="${SCRIPT_DIR}/dist"
LIVE_DIR="${WEB_DEPLOY_PATH:-/var/www/billing-staging}"
PREVIOUS_DIR="${LIVE_DIR}.previous"
NGINX_SITE="${WEB_NGINX_SITE:-/etc/nginx/sites-available/billing-beta.everinn.io.conf}"
NGINX_CONF_NAME="$(basename "${NGINX_SITE}")"
BUNDLE_CONF="${SCRIPT_DIR}/nginx/${NGINX_CONF_NAME}"
HOSTNAME_TO_CHECK="${WEB_HOSTNAME:-billing-beta.everinn.io}"

if [[ ! -f release.env ]]; then
  echo "release.env not found in ${SCRIPT_DIR}"
  exit 1
fi

if [[ ! -f "${DIST_SOURCE}/index.html" ]]; then
  echo "Web build artifacts not found in ${DIST_SOURCE}"
  exit 1
fi

set -a
# shellcheck disable=SC1091
source release.env
set +a

echo "Deploying web release ${RELEASE_ID} to ${LIVE_DIR}"

if [[ -d "${LIVE_DIR}" ]]; then
  sudo rm -rf "${PREVIOUS_DIR}"
  sudo cp -a "${LIVE_DIR}" "${PREVIOUS_DIR}"
fi

rollback() {
  if sudo test -f "${PREVIOUS_DIR}/index.html"; then
    echo "Rolling back web to previous release..."
    sudo rm -rf "${LIVE_DIR}"
    sudo mv "${PREVIOUS_DIR}" "${LIVE_DIR}"
    sudo nginx -t
    sudo systemctl reload nginx
  fi
}

trap 'if [[ $? -ne 0 ]]; then rollback; fi' EXIT

sudo mkdir -p "${LIVE_DIR}"
sudo rm -rf "${LIVE_DIR:?}"/*
sudo cp -a "${DIST_SOURCE}/." "${LIVE_DIR}/"
sudo chown -R "${WEB_RUN_USER:-www-data}:${WEB_RUN_GROUP:-www-data}" "${LIVE_DIR}"

if [[ ! -f "${NGINX_SITE}" ]] && [[ -f "${BUNDLE_CONF}" ]]; then
  echo "Installing nginx site config from release bundle to ${NGINX_SITE}"
  sudo cp "${BUNDLE_CONF}" "${NGINX_SITE}"
fi

if [[ ! -f "${NGINX_SITE}" ]]; then
  echo "nginx site config not found at ${NGINX_SITE}"
  exit 1
fi

if [[ ! -e "/etc/nginx/sites-enabled/${NGINX_CONF_NAME}" ]]; then
  echo "Enabling nginx site ${NGINX_CONF_NAME}"
  sudo ln -sf "${NGINX_SITE}" "/etc/nginx/sites-enabled/${NGINX_CONF_NAME}"
fi

sudo nginx -t
sudo systemctl reload nginx

# Asks this server's nginx directly, so the check does not depend on DNS or Cloudflare.
# -k: a Cloudflare Origin Certificate is trusted by Cloudflare only.
for attempt in $(seq 1 30); do
  if curl -fsSk --resolve "${HOSTNAME_TO_CHECK}:443:127.0.0.1" "https://${HOSTNAME_TO_CHECK}/" >/dev/null; then
    echo "${RELEASE_ID}" > .previous_release
    echo "Web deploy successful (${RELEASE_ID})"
    trap - EXIT
    exit 0
  fi
  echo "Waiting for web health check (${attempt}/30)..."
  sleep 2
done

echo "Web health check failed."
exit 1
