#!/usr/bin/env bash
set -Eeuo pipefail

BASE_URL=${MAPIFY_SMOKE_BASE_URL:-http://127.0.0.1:8080}
TIMEOUT_SECONDS=${MAPIFY_SMOKE_TIMEOUT_SECONDS:-120}
WORK_DIR=$(mktemp -d "${TMPDIR:-/tmp}/mapify-smoke.XXXXXX")
trap 'rm -r -- "${WORK_DIR}"' EXIT

fail() {
    printf 'Smoke test failed: %s\n' "$*" >&2
    exit 1
}

wait_until_ready() {
    local deadline=$((SECONDS + TIMEOUT_SECONDS))
    until curl -fsS "${BASE_URL}/api/strats" -o "${WORK_DIR}/ready.json" \
        && curl -fsS "${BASE_URL}/" -o "${WORK_DIR}/index.html"; do
        (( SECONDS < deadline )) || fail "services did not become ready within ${TIMEOUT_SECONDS} seconds"
        sleep 2
    done
}

wait_until_ready
grep -qi '<title>.*Mapify.*</title>' "${WORK_DIR}/index.html" || fail "homepage did not return the PWA"

curl -fsS -D "${WORK_DIR}/deep-link-headers.txt" "${BASE_URL}/strats/1" -o "${WORK_DIR}/deep-link.html"
if ! grep -qi '<title>.*Mapify.*</title>' "${WORK_DIR}/deep-link.html"; then
    cat "${WORK_DIR}/deep-link-headers.txt" "${WORK_DIR}/deep-link.html" >&2
    fail "SPA deep link did not return the PWA"
fi

if [[ ${MAPIFY_SMOKE_EXPECT_EMPTY_DATABASE:-false} == true ]]; then
    if ! grep -Eiq '"data"[[:space:]]*:[[:space:]]*\[\]' "${WORK_DIR}/ready.json"; then
        cat "${WORK_DIR}/ready.json" >&2
        fail "a clean production database contains demo strategies"
    fi
fi

mapfile -t API_404 < <(curl -sS -o "${WORK_DIR}/api-404.txt" -w '%{http_code}\n%{content_type}' \
    "${BASE_URL}/api/this-endpoint-does-not-exist")
API_STATUS=${API_404[0]%$'\r'}
API_CONTENT_TYPE=${API_404[1]:-}
API_CONTENT_TYPE=${API_CONTENT_TYPE%$'\r'}
[[ ${API_STATUS} == 404 ]] || fail "unknown API route returned HTTP ${API_STATUS}"
[[ ${API_CONTENT_TYPE} != text/html* ]] || fail "unknown API route returned HTML"
! grep -qi '<!doctype html' "${WORK_DIR}/api-404.txt" || fail "unknown API route returned the SPA"

ASSET_PATH=$(grep -oE '(src|href)="/assets/[^"]+\.js"' "${WORK_DIR}/index.html" \
    | head -n 1 | cut -d'"' -f2)
[[ -n ${ASSET_PATH} ]] || fail "homepage has no compiled JavaScript asset"
curl -fsS "${BASE_URL}${ASSET_PATH}" -o "${WORK_DIR}/asset.js"
[[ -s ${WORK_DIR}/asset.js ]] || fail "compiled JavaScript asset is empty"
curl -fsSI "${BASE_URL}${ASSET_PATH}" -o "${WORK_DIR}/asset-headers.txt"
grep -Eiq '^cache-control:.*immutable' "${WORK_DIR}/asset-headers.txt" \
    || fail "hashed asset does not have immutable caching"

curl -fsSI "${BASE_URL}/index.html" -o "${WORK_DIR}/index-headers.txt"
grep -Eiq '^cache-control:.*no-cache' "${WORK_DIR}/index-headers.txt" \
    || fail "index.html must be revalidated"
curl -fsSI "${BASE_URL}/sw.js" -o "${WORK_DIR}/worker-headers.txt"
grep -Eiq '^cache-control:.*no-cache' "${WORK_DIR}/worker-headers.txt" \
    || fail "service worker must be revalidated"

printf 'Production smoke checks passed at %s\n' "${BASE_URL}"
