#!/usr/bin/env bash
set -Eeuo pipefail

ROOT_DIR=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
MAPIFY_ENV_FILE=${MAPIFY_ENV_FILE:-"${ROOT_DIR}/.env.production"}
MAPIFY_COMPOSE_FILE=${MAPIFY_COMPOSE_FILE:-"${ROOT_DIR}/docker-compose.production.yaml"}
ARCHIVE=""
CONFIRMED=0
TUNNEL_MODE=0

fail() {
    printf 'Restore failed: %s\n' "$*" >&2
    exit 1
}

while (( $# > 0 )); do
    case "$1" in
        --archive)
            (( $# >= 2 )) || fail "--archive requires a file path"
            ARCHIVE=$2
            shift 2
            ;;
        --yes)
            CONFIRMED=1
            shift
            ;;
        --tunnel)
            TUNNEL_MODE=1
            shift
            ;;
        *)
            fail "usage: restore.sh --archive BACKUP.tar.gz --yes [--tunnel]"
            ;;
    esac
done

(( CONFIRMED == 1 )) || fail "re-run with --yes to confirm this restore"
[[ -f ${ARCHIVE} ]] || fail "backup archive is missing"
[[ -r ${MAPIFY_ENV_FILE} ]] || fail "environment file ${MAPIFY_ENV_FILE} is missing or unreadable"
[[ -r ${MAPIFY_COMPOSE_FILE} ]] || fail "Compose file ${MAPIFY_COMPOSE_FILE} is missing or unreadable"

set -a
# shellcheck source=/dev/null
source "${MAPIFY_ENV_FILE}"
set +a

: "${MAPIFY_DATA_DIR:?Set MAPIFY_DATA_DIR in the production environment file}"
[[ ${MAPIFY_DATA_DIR} = /* ]] || MAPIFY_DATA_DIR="${ROOT_DIR}/${MAPIFY_DATA_DIR}"
MAPIFY_DATA_DIR=$(realpath -m -- "${MAPIFY_DATA_DIR}")
[[ ! -L ${MAPIFY_DATA_DIR} ]] || fail "the production data directory must not be a symbolic link"

if [[ -d ${MAPIFY_DATA_DIR} ]] && [[ -n $(find "${MAPIFY_DATA_DIR}" -mindepth 1 -maxdepth 1 -print -quit) ]]; then
    fail "${MAPIFY_DATA_DIR} is not empty; move it aside manually after verifying a safety backup"
fi

compose() {
    local command=(docker compose --env-file "${MAPIFY_ENV_FILE}" -f "${MAPIFY_COMPOSE_FILE}")
    if [[ -n ${MAPIFY_PROJECT_NAME:-} ]]; then
        command+=(--project-name "${MAPIFY_PROJECT_NAME}")
    fi
    "${command[@]}" "$@"
}

restart_services() {
    if (( TUNNEL_MODE == 1 )); then
        compose --profile tunnel up -d
    else
        compose up -d backend gateway
    fi
}

umask 077
STAGING_DIR=$(mktemp -d "${TMPDIR:-/tmp}/mapify-restore.XXXXXX")
STOP_ATTEMPTED=0
cleanup() {
    status=$?
    rm -r -- "${STAGING_DIR}"
    if (( STOP_ATTEMPTED == 1 )); then
        restart_services || status=$?
    fi
    exit "${status}"
}
trap cleanup EXIT

while IFS= read -r entry; do
    case "${entry}" in
        /*|..|../*|*/../*|*/..)
            fail "archive contains an unsafe path: ${entry}"
            ;;
        database.db|media|media/|media/*)
            ;;
        *)
            fail "archive contains an unexpected path: ${entry}"
            ;;
    esac
done < <(tar -tzf "${ARCHIVE}")

tar -xzf "${ARCHIVE}" -C "${STAGING_DIR}" --no-same-permissions
[[ -f ${STAGING_DIR}/database.db ]] || fail "archive does not contain database.db"
[[ -d ${STAGING_DIR}/media ]] || fail "archive does not contain the media directory"

mkdir -p -- "${MAPIFY_DATA_DIR}"
STOP_ATTEMPTED=1
compose stop gateway backend
cp -a -- "${STAGING_DIR}/database.db" "${MAPIFY_DATA_DIR}/database.db"
cp -a -- "${STAGING_DIR}/media" "${MAPIFY_DATA_DIR}/media"
chmod 600 "${MAPIFY_DATA_DIR}/database.db"
if (( EUID == 0 )); then
    chown -R "${MAPIFY_BACKEND_UID:-1654}:${MAPIFY_BACKEND_GID:-1654}" "${MAPIFY_DATA_DIR}"
fi

printf 'Restored database and media into %s\n' "${MAPIFY_DATA_DIR}"
printf 'Verify /api/reference and uploaded asset URLs before reopening the installation to users.\n'
