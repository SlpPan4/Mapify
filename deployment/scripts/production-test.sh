#!/usr/bin/env bash
set -Eeuo pipefail

ROOT_DIR=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
WORK_DIR=$(mktemp -d "${TMPDIR:-/tmp}/mapify-production-test.XXXXXX")
PROJECT_NAME=${MAPIFY_TEST_PROJECT_NAME:-mapify-production-test-$$}
HTTP_PORT=${MAPIFY_TEST_HTTP_PORT:-18080}
BACKEND_PORT=${MAPIFY_TEST_BACKEND_PORT:-15000}
ADMIN_KEY=${MAPIFY_TEST_ADMIN_KEY:-local-production-smoke-key-0123456789abcdef0123456789abcdef}
ENV_FILE="${WORK_DIR}/production.env"
COMPOSE_FILE="${ROOT_DIR}/docker-compose.production.yaml"

compose() {
    docker compose --env-file "${ENV_FILE}" -f "${COMPOSE_FILE}" --project-name "${PROJECT_NAME}" "$@"
}

cleanup() {
    status=$?
    if [[ -f ${ENV_FILE} ]]; then
        compose down --remove-orphans >/dev/null 2>&1 || true
    fi
    rm -r -- "${WORK_DIR}"
    exit "${status}"
}
trap cleanup EXIT

fail() {
    printf 'Production test failed: %s\n' "$*" >&2
    exit 1
}

mkdir -p "${WORK_DIR}/data" "${WORK_DIR}/backups"
cat >"${ENV_FILE}" <<EOF
ADMIN_API_KEY=${ADMIN_KEY}
CORS_PUBLIC_ORIGIN=http://127.0.0.1:${HTTP_PORT}
CORS_ADMIN_ORIGIN=http://localhost:5173
MAPIFY_DATA_DIR=${WORK_DIR}/data
MAPIFY_BACKUP_DIR=${WORK_DIR}/backups
MAPIFY_HTTP_PORT=${HTTP_PORT}
MAPIFY_BACKEND_PORT=${BACKEND_PORT}
BACKUP_RETENTION_COUNT=2
TUNNEL_TOKEN=
EOF
chmod 600 "${ENV_FILE}"

printf '%s\n' 'Validating production service selection and host bindings...'
SERVICES=$(compose config --services)
for service in backend gateway; do
    grep -qx "${service}" <<<"${SERVICES}" || fail "${service} is missing"
done
for excluded in admin-panel telegram-bot discord-bot; do
    ! grep -qx "${excluded}" <<<"${SERVICES}" || fail "${excluded} is in the production service list"
done
RENDERED=$(compose config)
[[ $(grep -c 'host_ip: 127.0.0.1' <<<"${RENDERED}") -eq 2 ]] \
    || fail "backend and gateway host ports are not bound to loopback"
grep -v '^ADMIN_API_KEY=' "${ENV_FILE}" >"${WORK_DIR}/missing-key.env"
if docker compose --env-file "${WORK_DIR}/missing-key.env" -f "${COMPOSE_FILE}" config >/dev/null 2>&1; then
    fail "Compose accepted a missing admin key"
fi
! grep -q 'vite' <<<"${RENDERED}" || fail "production command uses Vite"
! grep -Eq 'source: .*/(Front|Back)(/|$)' <<<"${RENDERED}" || fail "production has a development source mount"
grep -q 'target: /app/data' <<<"${RENDERED}" || fail "production data mount is missing"

printf '%s\n' 'Building production images...'
compose build
# Only this disposable fixture uses root to make its host mount writable by app.
compose run --rm --no-deps --user root --entrypoint chown backend -R app:app //app/data

printf '%s\n' 'Checking rejection of the development admin key...'
if compose run --rm --no-deps -e AdminApi__Key=mapify-dev-admin-key backend >"${WORK_DIR}/invalid-key.log" 2>&1; then
    fail "backend accepted the development admin key"
fi
if ! grep -q 'dev admin API key' "${WORK_DIR}/invalid-key.log"; then
    cat "${WORK_DIR}/invalid-key.log" >&2
    fail "development key rejection was not explicit"
fi

printf '%s\n' 'Starting with empty runtime data...'
compose up -d
MAPIFY_SMOKE_BASE_URL="http://127.0.0.1:${HTTP_PORT}" \
    MAPIFY_SMOKE_EXPECT_EMPTY_DATABASE=true "${ROOT_DIR}/deployment/scripts/smoke-test.sh"

printf '%s\n' 'Checking database and media persistence across restart...'
CATEGORY_NAME="Persistence $(date -u +%s)-$$"
curl -fsS -H "X-Api-Key: ${ADMIN_KEY}" -H 'Content-Type: application/json' \
    -d "{\"name\":\"${CATEGORY_NAME}\",\"side\":\"Attack\"}" \
    "http://127.0.0.1:${HTTP_PORT}/api/categories" -o "${WORK_DIR}/category.json"

BANK_LAYOUT="${ROOT_DIR}/Back/MapifyBackend/MapifyBackend/Assets/Defaults/maps/bank-v1.png"
if command -v cygpath >/dev/null 2>&1; then
    BANK_LAYOUT=$(cygpath -m "${BANK_LAYOUT}")
fi
curl -fsS -D "${WORK_DIR}/upload-headers.txt" \
    -H "X-Api-Key: ${ADMIN_KEY}" \
    -F "file=@${BANK_LAYOUT};type=image/png" \
    "http://127.0.0.1:${HTTP_PORT}/api/admin/maps/3/layout" -o "${WORK_DIR}/upload.json"
ASSET_URL=$(tr -d '\r' <"${WORK_DIR}/upload-headers.txt" | sed -n 's/^[Ll]ocation: //p')
[[ ${ASSET_URL} == /api/assets/*/content ]] || fail "layout upload did not return an asset URL"
ORIGINAL_ASSET_HASH=$(curl -fsS "http://127.0.0.1:${HTTP_PORT}${ASSET_URL}" | sha256sum | cut -d' ' -f1)

compose restart backend gateway
MAPIFY_SMOKE_BASE_URL="http://127.0.0.1:${HTTP_PORT}" "${ROOT_DIR}/deployment/scripts/smoke-test.sh"
curl -fsS "http://127.0.0.1:${HTTP_PORT}/api/categories" -o "${WORK_DIR}/categories-after.json"
grep -q "${CATEGORY_NAME}" "${WORK_DIR}/categories-after.json" || fail "database record did not survive restart"
RESTARTED_ASSET_HASH=$(curl -fsS "http://127.0.0.1:${HTTP_PORT}${ASSET_URL}" | sha256sum | cut -d' ' -f1)
[[ ${ORIGINAL_ASSET_HASH} == "${RESTARTED_ASSET_HASH}" ]] || fail "referenced media did not survive restart"
grep -q "${ASSET_URL}" <(curl -fsS "http://127.0.0.1:${HTTP_PORT}/api/reference") \
    || fail "database no longer references the uploaded media"

printf '%s\n' 'Checking optional Tunnel and development service selection...'
grep -qx 'cloudflared' < <(compose --profile tunnel config --services) \
    || fail "Tunnel profile is missing"
DEVELOPMENT_SERVICES=$(docker compose -f "${ROOT_DIR}/docker-compose.yaml" config --services)
grep -qx 'telegram-bot' <<<"${DEVELOPMENT_SERVICES}" || fail "development Telegram service is missing"
grep -qx 'admin-panel' <<<"${DEVELOPMENT_SERVICES}" || fail "development admin panel is missing"
grep -q 'target: development' < <(docker compose -f "${ROOT_DIR}/docker-compose.yaml" config) \
    || fail "development PWA no longer uses its Vite target"

printf '%s\n' 'All production deployment checks passed.'
