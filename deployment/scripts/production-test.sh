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
        compose run --rm --no-deps --user root --entrypoint chown backend \
            -R "$(id -u):$(id -g)" //app/data >/dev/null 2>&1 || true
    fi
    rm -r -- "${WORK_DIR}"
    exit "${status}"
}
trap cleanup EXIT

report_error() {
    local status=$?
    printf '::error file=deployment/scripts/production-test.sh,line=%s::Command failed with exit code %s: %s\n' \
        "${BASH_LINENO[0]}" "${status}" "${BASH_COMMAND}" >&2
    return "${status}"
}
trap report_error ERR

fail() {
    printf '::error file=deployment/scripts/production-test.sh,line=%s::%s\n' \
        "${BASH_LINENO[0]}" "$*" >&2
    exit 1
}

assert_status() {
    local expected=$1 actual=$2 description=$3 body_file=$4
    if [[ ${actual} != "${expected}" ]]; then
        [[ ! -s ${body_file} ]] || cat "${body_file}" >&2
        fail "${description} returned HTTP ${actual}; expected ${expected}"
    fi
}

write_padded_json() {
    local file=$1 prefix=$2 suffix=$3 target_size=$4 padding_length actual_size
    padding_length=$((target_size - ${#prefix} - ${#suffix}))
    (( padding_length >= 0 )) || fail "JSON prefix exceeds the requested body size"
    printf '%s' "${prefix}" >"${file}"
    printf '%*s' "${padding_length}" '' | tr ' ' 'x' >>"${file}"
    printf '%s' "${suffix}" >>"${file}"
    actual_size=$(wc -c <"${file}")
    [[ ${actual_size} -eq ${target_size} ]] || fail "could not create a ${target_size}-byte JSON fixture"
}

repeat_ids() {
    local count=$1 index ids=''
    for (( index = 0; index < count; index++ )); do
        ids+=',1'
    done
    printf '%s' "${ids:1}"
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
compose exec -T gateway caddy validate --config //etc/caddy/Caddyfile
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

printf '%s\n' 'Checking the complete public submission and moderation workflow...'
BASE_URL="http://127.0.0.1:${HTTP_PORT}"
BACKEND_URL="http://127.0.0.1:${BACKEND_PORT}"
STRATEGY_NAME="Production workflow $(date -u +%s)-$$"
MAX_SUBMISSION_BYTES=$((512 * 1024))
STRATEGY_PREFIX="{\"name\":\"${STRATEGY_NAME}\",\"videoUrl\":\"https://example.com/production-test\",\"mapId\":1,\"side\":\"Attack\",\"categoryIds\":[1],\"operatorIds\":[1],\"padding\":\""
write_padded_json "${WORK_DIR}/submission.json" "${STRATEGY_PREFIX}" '"}' "${MAX_SUBMISSION_BYTES}"
STATUS=$(curl -sS -o "${WORK_DIR}/submission-response.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' --data-binary "@${WORK_DIR}/submission.json" \
    "${BASE_URL}/api/submissions/strats")
assert_status 201 "${STATUS}" 'maximum-size valid strategy submission' "${WORK_DIR}/submission-response.json"
SUBMISSION_ID=$(sed -n 's/.*"submissionId":\([0-9][0-9]*\).*/\1/p' "${WORK_DIR}/submission-response.json")
[[ ${SUBMISSION_ID} =~ ^[0-9]+$ ]] || fail "strategy submission did not return a numeric ID"

curl -fsS "${BASE_URL}/api/strats" -o "${WORK_DIR}/public-before-moderation.json"
if grep -q "${STRATEGY_NAME}" "${WORK_DIR}/public-before-moderation.json"; then
    fail "pending strategy is publicly visible"
fi
curl -fsS -H "X-Api-Key: ${ADMIN_KEY}" \
    "${BASE_URL}/api/submissions/admin/strats/${SUBMISSION_ID}" -o "${WORK_DIR}/pending-strategy.json"
grep -q "${STRATEGY_NAME}" "${WORK_DIR}/pending-strategy.json" || fail "submitted strategy is not pending"

curl -fsS -X POST -H "X-Api-Key: ${ADMIN_KEY}" \
    "${BASE_URL}/api/submissions/admin/strats/${SUBMISSION_ID}/approve" -o "${WORK_DIR}/approval.json"
STRAT_ID=$(sed -n 's/.*"stratId":\([0-9][0-9]*\).*/\1/p' "${WORK_DIR}/approval.json")
[[ ${STRAT_ID} =~ ^[0-9]+$ ]] || fail "strategy approval did not return a numeric ID"
curl -fsS "${BASE_URL}/api/strats/${STRAT_ID}" -o "${WORK_DIR}/public-after-moderation.json"
grep -q "${STRATEGY_NAME}" "${WORK_DIR}/public-after-moderation.json" || fail "approved strategy is not public"

printf '%s\n' 'Checking production request-size and relation-count rejection...'
write_padded_json "${WORK_DIR}/oversized-strategy.json" "${STRATEGY_PREFIX}" '"}' "$((MAX_SUBMISSION_BYTES + 1))"
STATUS=$(curl -sS -o "${WORK_DIR}/oversized-strategy-response.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' --data-binary "@${WORK_DIR}/oversized-strategy.json" \
    "${BASE_URL}/api/submissions/strats")
assert_status 413 "${STATUS}" 'oversized strategy submission' "${WORK_DIR}/oversized-strategy-response.json"
write_padded_json "${WORK_DIR}/oversized-category.json" \
    '{"name":"Oversized category","side":"Attack","padding":"' '"}' "$((MAX_SUBMISSION_BYTES + 1))"
STATUS=$(curl -sS -o "${WORK_DIR}/oversized-category-response.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' --data-binary "@${WORK_DIR}/oversized-category.json" \
    "${BASE_URL}/api/submissions/categories")
assert_status 413 "${STATUS}" 'oversized category submission' "${WORK_DIR}/oversized-category-response.json"
EXCESS_IDS=$(repeat_ids 65)
for field in categoryIds operatorIds; do
    if [[ ${field} == categoryIds ]]; then
        RELATION_BODY="{\"name\":\"Excess categories\",\"videoUrl\":\"https://example.com\",\"mapId\":1,\"side\":\"Attack\",\"categoryIds\":[${EXCESS_IDS}],\"operatorIds\":[1]}"
    else
        RELATION_BODY="{\"name\":\"Excess operators\",\"videoUrl\":\"https://example.com\",\"mapId\":1,\"side\":\"Attack\",\"categoryIds\":[1],\"operatorIds\":[${EXCESS_IDS}]}"
    fi
    printf '%s' "${RELATION_BODY}" >"${WORK_DIR}/excess-relations.json"
    STATUS=$(curl -sS -o "${WORK_DIR}/excess-relations-response.json" -w '%{http_code}' \
        -H 'Content-Type: application/json' --data-binary "@${WORK_DIR}/excess-relations.json" \
        "${BASE_URL}/api/submissions/strats")
    assert_status 400 "${STATUS}" "${field} count rejection" "${WORK_DIR}/excess-relations-response.json"
    grep -q 'at most 64 IDs' "${WORK_DIR}/excess-relations-response.json" \
        || fail "${field} count rejection did not explain the limit"
done

printf '%s\n' 'Checking independent proxy clients and forged direct-header rejection...'
for (( attempt = 1; attempt <= 10; attempt++ )); do
    STATUS=$(curl -sS -o "${WORK_DIR}/rate-limit.json" -w '%{http_code}' \
        -H 'Content-Type: application/json' -H 'CF-Connecting-IP: 198.51.100.10' \
        -H 'X-Forwarded-Proto: https' -d '{}' "${BASE_URL}/api/submissions/strats")
    assert_status 400 "${STATUS}" "first client request ${attempt}" "${WORK_DIR}/rate-limit.json"
done
STATUS=$(curl -sS -o "${WORK_DIR}/rate-limit.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' -H 'CF-Connecting-IP: 198.51.100.10' \
    -H 'X-Forwarded-Proto: https' -d '{}' "${BASE_URL}/api/submissions/strats")
assert_status 429 "${STATUS}" 'first client over-limit request' "${WORK_DIR}/rate-limit.json"
STATUS=$(curl -sS -o "${WORK_DIR}/rate-limit.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' -H 'CF-Connecting-IP: 198.51.100.20' \
    -H 'X-Forwarded-Proto: https' -d '{}' "${BASE_URL}/api/submissions/strats")
assert_status 400 "${STATUS}" 'independent second client request' "${WORK_DIR}/rate-limit.json"

for (( attempt = 1; attempt <= 10; attempt++ )); do
    STATUS=$(curl -sS -o "${WORK_DIR}/direct-rate-limit.json" -w '%{http_code}' \
        -H 'Content-Type: application/json' -H "X-Forwarded-For: 203.0.113.${attempt}" \
        -d '{}' "${BACKEND_URL}/api/submissions/strats")
    assert_status 400 "${STATUS}" "direct request ${attempt}" "${WORK_DIR}/direct-rate-limit.json"
done
for forged_address in 203.0.113.20 203.0.113.30; do
    STATUS=$(curl -sS -o "${WORK_DIR}/direct-rate-limit.json" -w '%{http_code}' \
        -H 'Content-Type: application/json' -H "X-Forwarded-For: ${forged_address}" \
        -d '{}' "${BACKEND_URL}/api/submissions/strats")
    assert_status 429 "${STATUS}" "forged direct address ${forged_address}" "${WORK_DIR}/direct-rate-limit.json"
done

printf '%s\n' 'Checking optional Tunnel and development service selection...'
grep -qx 'cloudflared' < <(compose --profile tunnel config --services) \
    || fail "Tunnel profile is missing"
DEVELOPMENT_SERVICES=$(docker compose -f "${ROOT_DIR}/docker-compose.yaml" config --services)
grep -qx 'telegram-bot' <<<"${DEVELOPMENT_SERVICES}" || fail "development Telegram service is missing"
grep -qx 'admin-panel' <<<"${DEVELOPMENT_SERVICES}" || fail "development admin panel is missing"
grep -q 'target: development' < <(docker compose -f "${ROOT_DIR}/docker-compose.yaml" config) \
    || fail "development PWA no longer uses its Vite target"

printf '%s\n' 'All production deployment checks passed.'
