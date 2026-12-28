#!/usr/bin/env bash
set -Eeuo pipefail

ROOT_DIR=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
WORK_DIR=$(mktemp -d "${TMPDIR:-/tmp}/mapify-script-test.XXXXXX")
trap 'rm -r -- "${WORK_DIR}"' EXIT
REAL_TAR=$(command -v tar)

fail() {
    printf 'Deployment script test failed: %s\n' "$*" >&2
    exit 1
}

assert_file_contains() {
    grep -q -- "$2" "$1" || fail "$1 does not contain $2"
}

mkdir -p "${WORK_DIR}/data/media/layouts" "${WORK_DIR}/backups" "${WORK_DIR}/fake-bin"
printf 'SQLite fixture' >"${WORK_DIR}/data/database.db"
printf 'layout fixture' >"${WORK_DIR}/data/media/layouts/layout.png"
printf 'fixture config' >"${WORK_DIR}/compose.yaml"

cat >"${WORK_DIR}/fake-bin/docker" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >>"${FAKE_DOCKER_LOG}"
EOF
cat >"${WORK_DIR}/fake-bin/tar" <<EOF
#!/usr/bin/env bash
if [[ \${FAIL_TEST_TAR:-0} == 1 ]]; then
    exit 1
fi
exec "${REAL_TAR}" "\$@"
EOF
chmod +x "${WORK_DIR}/fake-bin/docker" "${WORK_DIR}/fake-bin/tar"

cat >"${WORK_DIR}/production.env" <<EOF
ADMIN_API_KEY=test-only-key-0123456789abcdef0123456789abcdef
CORS_PUBLIC_ORIGIN=http://127.0.0.1:18080
MAPIFY_DATA_DIR=${WORK_DIR}/data
MAPIFY_BACKUP_DIR=${WORK_DIR}/backups
BACKUP_RETENTION_COUNT=2
MAPIFY_PROJECT_NAME=fixture-only
EOF

export PATH="${WORK_DIR}/fake-bin:${PATH}"
export FAKE_DOCKER_LOG="${WORK_DIR}/docker.log"
export MAPIFY_ENV_FILE="${WORK_DIR}/production.env"
export MAPIFY_COMPOSE_FILE="${WORK_DIR}/compose.yaml"

printf '%s\n' 'Testing offline backup, contents, permissions, and restart...'
"${ROOT_DIR}/deployment/scripts/backup.sh"
ARCHIVE=$(find "${WORK_DIR}/backups" -maxdepth 1 -type f -name 'mapify-*.tar.gz' | head -n 1)
[[ -n ${ARCHIVE} ]] || fail "backup archive was not created"
if [[ ${OSTYPE} != msys* && ${OSTYPE} != cygwin* ]]; then
    [[ $(stat -c '%a' "${ARCHIVE}") == 600 ]] || fail "backup archive is not private"
fi
tar -tzf "${ARCHIVE}" >"${WORK_DIR}/archive-contents.txt"
assert_file_contains "${WORK_DIR}/archive-contents.txt" '^database.db$'
assert_file_contains "${WORK_DIR}/archive-contents.txt" 'media/layouts/layout.png'
assert_file_contains "${FAKE_DOCKER_LOG}" 'stop backend'
assert_file_contains "${FAKE_DOCKER_LOG}" 'up -d --no-deps backend'

mkdir "${WORK_DIR}/verify-backup"
tar -xzf "${ARCHIVE}" -C "${WORK_DIR}/verify-backup"
cmp "${WORK_DIR}/data/database.db" "${WORK_DIR}/verify-backup/database.db"
cmp "${WORK_DIR}/data/media/layouts/layout.png" "${WORK_DIR}/verify-backup/media/layouts/layout.png"

printf '%s\n' 'Testing backup restart after an archiving error...'
: >"${FAKE_DOCKER_LOG}"
if FAIL_TEST_TAR=1 "${ROOT_DIR}/deployment/scripts/backup.sh" >/dev/null 2>&1; then
    fail "backup unexpectedly succeeded with a failing archiver"
fi
assert_file_contains "${FAKE_DOCKER_LOG}" 'stop backend'
assert_file_contains "${FAKE_DOCKER_LOG}" 'up -d --no-deps backend'

printf '%s\n' 'Testing backup retention...'
printf 'old' >"${WORK_DIR}/backups/mapify-20000101T000000Z-old.tar.gz"
printf 'older' >"${WORK_DIR}/backups/mapify-20000102T000000Z-older.tar.gz"
touch -d '2020-01-01 UTC' "${WORK_DIR}/backups/mapify-20000101T000000Z-old.tar.gz"
touch -d '2020-01-02 UTC' "${WORK_DIR}/backups/mapify-20000102T000000Z-older.tar.gz"
FAIL_TEST_TAR='' "${ROOT_DIR}/deployment/scripts/backup.sh"
BACKUP_COUNT=$(find "${WORK_DIR}/backups" -maxdepth 1 -type f -name 'mapify-*.tar.gz' | wc -l)
[[ ${BACKUP_COUNT} -le 2 ]] || fail "retention left ${BACKUP_COUNT} archives"

printf '%s\n' 'Testing explicit restore confirmation and nonempty-directory refusal...'
if "${ROOT_DIR}/deployment/scripts/restore.sh" --archive "${ARCHIVE}" >/dev/null 2>&1; then
    fail "restore ran without explicit confirmation"
fi
if "${ROOT_DIR}/deployment/scripts/restore.sh" --archive "${ARCHIVE}" --yes >/dev/null 2>&1; then
    fail "restore overwrote a nonempty data directory"
fi

printf '%s\n' 'Testing database and media restore into an empty fixture...'
RESTORE_DIR="${WORK_DIR}/restored-data"
mkdir "${RESTORE_DIR}"
sed -i "s|^MAPIFY_DATA_DIR=.*|MAPIFY_DATA_DIR=${RESTORE_DIR}|" "${WORK_DIR}/production.env"
: >"${FAKE_DOCKER_LOG}"
"${ROOT_DIR}/deployment/scripts/restore.sh" --archive "${ARCHIVE}" --yes
cmp "${WORK_DIR}/verify-backup/database.db" "${RESTORE_DIR}/database.db"
cmp "${WORK_DIR}/verify-backup/media/layouts/layout.png" "${RESTORE_DIR}/media/layouts/layout.png"
assert_file_contains "${FAKE_DOCKER_LOG}" 'stop gateway backend'
assert_file_contains "${FAKE_DOCKER_LOG}" 'up -d backend gateway'
if grep -q -- '--profile tunnel' "${FAKE_DOCKER_LOG}"; then
    fail "non-Tunnel restore enabled the Tunnel profile"
fi

printf '%s\n' 'Testing full-stack restart after a Tunnel-based restore...'
TUNNEL_RESTORE_DIR="${WORK_DIR}/restored-tunnel-data"
mkdir "${TUNNEL_RESTORE_DIR}"
sed -i "s|^MAPIFY_DATA_DIR=.*|MAPIFY_DATA_DIR=${TUNNEL_RESTORE_DIR}|" "${WORK_DIR}/production.env"
: >"${FAKE_DOCKER_LOG}"
"${ROOT_DIR}/deployment/scripts/restore.sh" --archive "${ARCHIVE}" --yes --tunnel
cmp "${WORK_DIR}/verify-backup/database.db" "${TUNNEL_RESTORE_DIR}/database.db"
cmp "${WORK_DIR}/verify-backup/media/layouts/layout.png" "${TUNNEL_RESTORE_DIR}/media/layouts/layout.png"
assert_file_contains "${FAKE_DOCKER_LOG}" 'stop gateway backend'
assert_file_contains "${FAKE_DOCKER_LOG}" '--profile tunnel up -d'

printf '%s\n' 'Checking preservation of the original request protocol in Caddy...'
CADDYFILE="${ROOT_DIR}/Front/Mapify-pwa/Caddyfile"
assert_file_contains "${CADDYFILE}" 'map {http.request.header.X-Forwarded-Proto} {original_protocol}'
assert_file_contains "${CADDYFILE}" 'default {http.request.scheme}'
assert_file_contains "${CADDYFILE}" 'header_up X-Forwarded-Proto {original_protocol}'

printf '%s\n' 'All deployment script tests passed with temporary fixtures.'
