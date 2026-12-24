#!/usr/bin/env bash
set -Eeuo pipefail

ROOT_DIR=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
MAPIFY_ENV_FILE=${MAPIFY_ENV_FILE:-"${ROOT_DIR}/.env.production"}
MAPIFY_COMPOSE_FILE=${MAPIFY_COMPOSE_FILE:-"${ROOT_DIR}/docker-compose.production.yaml"}

fail() {
    printf 'Backup failed: %s\n' "$*" >&2
    exit 1
}

[[ -r ${MAPIFY_ENV_FILE} ]] || fail "environment file ${MAPIFY_ENV_FILE} is missing or unreadable"
[[ -r ${MAPIFY_COMPOSE_FILE} ]] || fail "Compose file ${MAPIFY_COMPOSE_FILE} is missing or unreadable"

set -a
# shellcheck source=/dev/null
source "${MAPIFY_ENV_FILE}"
set +a

: "${MAPIFY_DATA_DIR:?Set MAPIFY_DATA_DIR in the production environment file}"
MAPIFY_BACKUP_DIR=${MAPIFY_BACKUP_DIR:-"${ROOT_DIR}/backups"}
BACKUP_RETENTION_COUNT=${BACKUP_RETENTION_COUNT:-7}
[[ ${BACKUP_RETENTION_COUNT} =~ ^[1-9][0-9]*$ ]] || fail "BACKUP_RETENTION_COUNT must be a positive integer"

[[ ${MAPIFY_DATA_DIR} = /* ]] || MAPIFY_DATA_DIR="${ROOT_DIR}/${MAPIFY_DATA_DIR}"
[[ ${MAPIFY_BACKUP_DIR} = /* ]] || MAPIFY_BACKUP_DIR="${ROOT_DIR}/${MAPIFY_BACKUP_DIR}"
MAPIFY_DATA_DIR=$(realpath -m -- "${MAPIFY_DATA_DIR}")
MAPIFY_BACKUP_DIR=$(realpath -m -- "${MAPIFY_BACKUP_DIR}")
case "${MAPIFY_BACKUP_DIR}/" in
    "${MAPIFY_DATA_DIR}/"*) fail "the backup directory must be outside the runtime data directory" ;;
esac

[[ -f ${MAPIFY_DATA_DIR}/database.db ]] || fail "${MAPIFY_DATA_DIR}/database.db is missing"
[[ -d ${MAPIFY_DATA_DIR}/media ]] || fail "${MAPIFY_DATA_DIR}/media is missing"

compose() {
    local command=(docker compose --env-file "${MAPIFY_ENV_FILE}" -f "${MAPIFY_COMPOSE_FILE}")
    if [[ -n ${MAPIFY_PROJECT_NAME:-} ]]; then
        command+=(--project-name "${MAPIFY_PROJECT_NAME}")
    fi
    "${command[@]}" "$@"
}

umask 077
mkdir -p -- "${MAPIFY_BACKUP_DIR}"
STAGING_DIR=$(mktemp -d "${MAPIFY_BACKUP_DIR}/.mapify-backup.XXXXXX")
STOP_ATTEMPTED=0
cleanup() {
    status=$?
    rm -r -- "${STAGING_DIR}"
    if (( STOP_ATTEMPTED == 1 )); then
        # The backend must be restarted even when copying, archiving, or retention fails.
        compose up -d --no-deps backend || status=$?
    fi
    exit "${status}"
}
trap cleanup EXIT

STOP_ATTEMPTED=1
compose stop backend

TIMESTAMP=$(date -u +%Y%m%dT%H%M%SZ)
ARCHIVE="${MAPIFY_BACKUP_DIR}/mapify-${TIMESTAMP}-$$.tar.gz"
# Stopping SQLite first closes WAL state; database and media are archived as one unit.
tar -C "${MAPIFY_DATA_DIR}" -czf "${STAGING_DIR}/archive.tar.gz" database.db media
chmod 600 "${STAGING_DIR}/archive.tar.gz"
mv -- "${STAGING_DIR}/archive.tar.gz" "${ARCHIVE}"

mapfile -t BACKUPS < <(
    find "${MAPIFY_BACKUP_DIR}" -maxdepth 1 -type f -name 'mapify-*.tar.gz' -printf '%T@ %p\n' \
        | sort -rn | cut -d' ' -f2-
)
for ((index = BACKUP_RETENTION_COUNT; index < ${#BACKUPS[@]}; index++)); do
    rm -- "${BACKUPS[index]}"
done

printf 'Created backup %s\n' "${ARCHIVE}"
