# Mapify production operations

This guide covers the first small production beta. It uses Docker Compose on one VPS, Caddy, SQLite, media files, and an optional Cloudflare Tunnel.

## Architecture and availability

```text
Internet
  -> Cloudflare Tunnel
  -> Caddy gateway (compiled Vue PWA and /api proxy)
  -> ASP.NET Core backend
  -> SQLite and media on the same host data directory
```

The default production services are `gateway` and `backend`. `cloudflared` starts only with the `tunnel` profile. Caddy serves the compiled PWA, supports SPA deep links, caches hashed assets, revalidates `index.html` and the service worker, and preserves `/api` paths. An unknown API route returns the backend's JSON 404 response.

The admin panel is intentionally excluded from production. It runs on the administrator's computer and connects through SSH. The Telegram and Discord bots are unfinished and unavailable in this deployment. No bot tokens are needed to build, validate, or start the production beta. They can be prepared and deployed separately in a future change; their development configuration remains in `docker-compose.yaml`.

Cloudflare Containers and automatic deployment on every push are outside this setup. Updates are manual. Public admin-panel exposure is intentionally unsupported because `VITE_API_KEY` is embedded in the browser application and is not a user authentication system.

## Server requirements

For a small beta, start with approximately:

- 2 GB RAM and 2 GB swap for frontend/backend build peaks;
- 20 GB or more of disk space, adjusted for media and retained backups;
- a supported 64-bit Ubuntu Server release;
- Docker Engine with the Compose plugin;
- outbound HTTPS access to Cloudflare and container registries.

Monitor disk space and memory during the first builds. Builds can be moved to a larger machine later if the VPS is too small.

## Local production smoke test

This uses the real production images without a domain, VPS, Cloudflare credentials, or bot tokens.

1. Copy `production.env.example` to `.env.production.local`.
2. Set a random `ADMIN_API_KEY`, set `CORS_PUBLIC_ORIGIN=http://127.0.0.1:8080`, and use these paths:

   ```text
   MAPIFY_DATA_DIR=./.local/production-data
   MAPIFY_BACKUP_DIR=./.local/production-backups
   ```

3. Create the directories. On Linux, give the non-root backend user access to the data directory:

   ```bash
   mkdir -p .local/production-data .local/production-backups
   sudo chown -R 1654:1654 .local/production-data
   ```

4. Start the local production instance:

   ```bash
   docker compose --env-file .env.production.local -f docker-compose.production.yaml up --build -d --wait
   ```

5. Open `http://127.0.0.1:8080` and run:

   ```bash
   MAPIFY_SMOKE_BASE_URL=http://127.0.0.1:8080 deployment/scripts/smoke-test.sh
   ```

Stop it with `docker compose --env-file .env.production.local -f docker-compose.production.yaml down`. This preserves `.local/production-data`; do not use `down -v` or delete that directory unless the test data is intentionally disposable.

The complete automated test creates its own empty temporary directory, builds both images, rejects a development key, checks the PWA/API, verifies database and media persistence across restart, completes a submit–pending–approve–public workflow, verifies request limits and proxy rate-limit partitions, and removes its test containers after success or failure:

```bash
deployment/scripts/production-test.sh
```

## Fresh VPS preparation

### Access and firewall

Create a non-root administrator with sudo access. Install your SSH public key and confirm a second successful login before changing SSH settings. Disable password authentication and direct root SSH login in the server's SSH configuration, then reload SSH. Keep the current session open while testing.

Allow SSH in the host firewall. Public inbound HTTP and HTTPS ports are unnecessary when Cloudflare Tunnel is used; the tunnel makes outbound connections. Do not add firewall rules that publish backend port 5000 or gateway port 8080. Both are bound to `127.0.0.1` by Compose.

Install Docker Engine and the Compose plugin using Docker's official Ubuntu instructions: <https://docs.docker.com/engine/install/ubuntu/>. Add the administrator to the `docker` group only if that level of Docker control is intended, then start a new login session. Verify:

```bash
docker version
docker compose version
```

### Directory layout and environment

Use this layout:

```text
/srv/mapify/app       application checkout
/srv/mapify/data      live SQLite database and media
/srv/mapify/backups   local backup archives
```

Prepare the checkout and directories:

```bash
sudo install -d -o "$USER" -g "$USER" /srv/mapify /srv/mapify/backups
git clone https://github.com/SlpPan4/Mapify.git /srv/mapify/app
sudo install -d -o 1654 -g 1654 -m 750 /srv/mapify/data
sudo chmod 700 /srv/mapify/backups
cd /srv/mapify/app
cp production.env.example .env.production
chmod 600 .env.production
```

The ASP.NET image's non-root `app` user uses UID/GID 1654. Confirm this after building if the base image changes with `docker compose ... run --rm --entrypoint id backend`. Never switch the backend to root to solve a mount permission problem. Correct host ownership instead.

Generate a strong key with `openssl rand -hex 32` and place it in `ADMIN_API_KEY`. Production startup rejects a missing key, `mapify-dev-admin-key`, and keys shorter than 32 characters. Edit `.env.production` and replace every required placeholder.

Required variables:

- `ADMIN_API_KEY`: random administration key, at least 32 characters;
- `CORS_PUBLIC_ORIGIN`: exact public PWA origin, such as `https://mapify.example.com`;
- `MAPIFY_DATA_DIR`: persistent host directory containing `database.db` and `media`.

Optional variables:

- `CORS_ADMIN_ORIGIN`: defaults to `http://localhost:5173` for the local admin panel;
- `MAPIFY_BACKUP_DIR` and `BACKUP_RETENTION_COUNT`: backup location and recent archive count;
- `MAPIFY_HTTP_PORT` and `MAPIFY_BACKEND_PORT`: loopback host ports, default 8080 and 5000;
- `MAPIFY_DOCKER_SUBNET` and `MAPIFY_GATEWAY_IP`: change together if the default Docker subnet conflicts with an existing network;
- `MEDIA_*`: upload and layout limits documented in `production.env.example`;
- `TUNNEL_TOKEN`: needed only with the `tunnel` profile;
- `MAPIFY_BACKEND_UID` and `MAPIFY_BACKEND_GID`: ownership applied by a root-run restore, default 1654.

Demo seeding is explicitly disabled in production. Reference maps/operators and default media still initialize. Existing data is never deleted or reset by a deployment.

## Public submission cost limits

Public strategy and category submission bodies are limited to 512 KiB (524,288 bytes) at the application endpoint. Kestrel rejects larger bodies with `413 Payload Too Large` before JSON deserialization. The size accommodates the existing 256 KiB serialized sketch limit, normal strategy fields and relation IDs, and limited JSON overhead. An exactly 512 KiB valid request remains accepted.

Strategy submissions accept at most 64 category IDs and 64 operator IDs, including duplicates. Excess entries return `400 Bad Request` before deduplication or relation database queries. Existing field, sketch, side, and per-IP rate-limit validation remains in place. The production integration test exercises the exact byte boundary, both oversize endpoints, both relation caps, and independent client/forged-header behavior through the real containers.

## Frontend dependency security

The lockfiles resolve Vite 8.4.6 and patched Vue/build-tool dependencies. The PWA keeps `vite-plugin-pwa` 2.0.0 and uses a targeted Workbox override for `glob` 14.0.9, whose dependency resolves patched `minimatch` versions. This avoids npm's proposed breaking plugin downgrade. The PWA production image serves static compiled files; Vite and Workbox are build tooling. The admin Vite server runs locally on the administrator's computer, so its development-server patches are operationally required.

After dependency updates, run `npm audit` and `npm audit --omit=dev` in both frontend application directories. The current lockfiles report zero findings in all four checks. Re-run the normal unit, browser, lint/type-check, and production-build suites after updates.

## Cloudflare Tunnel and domain

Add the domain to Cloudflare and follow its nameserver instructions. In Cloudflare Zero Trust, create a Tunnel and choose the Docker connector. Copy the generated token into `TUNNEL_TOKEN` in `.env.production`; do not commit it.

Add a public hostname for the PWA domain and set its service URL to:

```text
http://gateway:80
```

Cloudflare manages the tunnel DNS record. The tunnel container reaches Caddy by its Compose service name. No Cloudflare Access policy is required for the public PWA.

Start the production stack with Tunnel enabled:

```bash
docker compose --env-file .env.production -f docker-compose.production.yaml --profile tunnel up --build -d --wait
```

To run only the PWA and backend without Tunnel, omit `--profile tunnel`. A missing tunnel token does not affect that local mode. Validate before every start:

```bash
docker compose --env-file .env.production -f docker-compose.production.yaml config --quiet
```

Check `docker compose ... ps`, tunnel status in Cloudflare, and `https://your-domain`. Cloudflare provides the public HTTPS connection; Caddy listens on HTTP only inside the private Docker network.

## Trusted proxy and network exposure

Caddy has the fixed Docker address configured by `MAPIFY_GATEWAY_IP`. For tunnel traffic, Caddy forwards Cloudflare's validated `CF-Connecting-IP` value as the client address. The backend accepts `X-Forwarded-For` and `X-Forwarded-Proto` only from that gateway address. This preserves the client IP used to partition submission rate limits. Direct requests with forged forwarding headers do not get separate rate-limit partitions.

Caddy's reverse proxy normally replaces `X-Forwarded-Proto` with the scheme of its own incoming connection, which is HTTP from `cloudflared`. The API route therefore maps a validated incoming `http` or `https` value through unchanged instead of allowing that default replacement. Requests without that header, including local production smoke tests, use their own incoming scheme (`http`). No HTTPS redirect or absolute-link requirement is introduced. The backend continues to trust only the fixed gateway; broad proxy networks and unconditional forwarded-header trust are not enabled.

The local production test validates the Caddy configuration and backend trusted/untrusted protocol handling, but it cannot validate Cloudflare's actual header injection without the owner's Tunnel and public hostname. Confirm public HTTPS behavior in the manual acceptance checklist after Cloudflare setup.

This trust model depends on the backend remaining inaccessible from the internet. Its host port is loopback-only for SSH administration, and only Caddy is on the expected proxy path. Do not publish the backend on `0.0.0.0`, add broad trusted networks, or bypass Caddy.

## Administration over SSH

On the administrator's computer:

```bash
ssh -N -L 5000:127.0.0.1:5000 user@server
```

Keep that session open. In a second terminal on the same computer:

```bash
cd Front/Admin-panel/admin-panel
npm ci
printf 'VITE_API_BASE_URL=http://localhost:5000\nVITE_API_KEY=replace-with-the-production-admin-key\n' > .env.local
npm run dev
```

Open `http://localhost:5173`. The SSH tunnel forwards the API to the VPS loopback backend, and production CORS allows the local panel origin. The key remains in the local Vite environment and browser; never publish this panel or its bundle.

## Updates and health checks

Use this manual deployment sequence from `/srv/mapify/app`:

1. Verify `.env.production` has the intended values and permissions.
2. Validate Compose with `docker compose --env-file .env.production -f docker-compose.production.yaml config --quiet`.
3. Create a backup:

   ```bash
   sudo env MAPIFY_ENV_FILE=/srv/mapify/app/.env.production deployment/scripts/backup.sh
   ```

4. Update the checkout:

   ```bash
   git pull --ff-only
   ```

5. Build and start the services, including Tunnel if it is used:

   ```bash
   docker compose --env-file .env.production -f docker-compose.production.yaml --profile tunnel up --build -d --wait --wait-timeout 180
   ```

6. Confirm health:

   ```bash
   docker compose --env-file .env.production -f docker-compose.production.yaml ps
   MAPIFY_SMOKE_BASE_URL=https://mapify.example.com deployment/scripts/smoke-test.sh
   ```

7. If anything fails, inspect logs before retrying:

   ```bash
   docker compose --env-file .env.production -f docker-compose.production.yaml logs --tail=100 backend gateway cloudflared
   ```

The scripts never pull code or hide a data reset. Rebuilding and restarting containers preserve the host data directory.

## Backup and off-site copies

`deployment/scripts/backup.sh` stops only the backend, archives `database.db` and the complete `media` directory together, and restarts the backend through an exit trap even after an error. The controlled stop ensures SQLite/WAL consistency. Archives use UTC timestamps, mode 0600, a configurable retention count, and a backup directory outside runtime data.

Run it manually or from an administrator-managed scheduler:

```bash
sudo env MAPIFY_ENV_FILE=/srv/mapify/app/.env.production /srv/mapify/app/deployment/scripts/backup.sh
```

The script fails clearly for missing configuration, database, or media. It does not include earlier backups recursively. Review retention before lowering it.

Copy archives off the VPS regularly. One option that does not change archive permissions is to stream through sudo and SSH to a local machine:

```bash
ssh user@server "sudo cat /srv/mapify/backups/mapify-YYYYMMDDTHHMMSSZ-PID.tar.gz" > mapify-backup.tar.gz
```

Keep at least one copy on separate storage and test restoration before relying on the backup schedule.

## Restore on the same or a fresh VPS

Restoring an older database can discard newer strategies and submissions. First make and copy off a current backup. Prepare Docker, the application checkout, `.env.production`, `/srv/mapify/data`, and `/srv/mapify/backups` on a fresh machine using the setup above.

The restore script requires `--yes` and refuses a nonempty data directory. Move an existing directory aside only after verifying its safety backup; do not delete it as part of the restore:

```bash
cd /srv/mapify/app
docker compose --env-file .env.production -f docker-compose.production.yaml down
sudo mv /srv/mapify/data "/srv/mapify/data.before-restore-$(date -u +%Y%m%dT%H%M%SZ)"
sudo install -d -o 1654 -g 1654 -m 750 /srv/mapify/data
sudo env MAPIFY_ENV_FILE=/srv/mapify/app/.env.production \
  deployment/scripts/restore.sh --archive /path/to/mapify-backup.tar.gz --yes --tunnel
```

The `--tunnel` flag makes the script restart the selected full stack, including `cloudflared`, after the preceding `down`. For a local or otherwise non-Tunnel installation, omit `--tunnel`; the script starts only `backend` and `gateway` and requires no Tunnel credentials. The same selected startup mode runs from the exit trap after a post-stop error.

The script stops gateway/backend, checks archive paths, requires explicit `--yes` confirmation, refuses a nonempty target, restores database and media together, applies non-root ownership when run as root, and starts the selected services. If extraction or copying fails, inspect the partial target and services before retrying; the script intentionally will not overwrite that target automatically.

Verify the restored installation:

```bash
docker compose --env-file .env.production -f docker-compose.production.yaml ps
curl -fsS http://127.0.0.1:5000/api/reference
MAPIFY_SMOKE_BASE_URL=https://mapify.example.com deployment/scripts/smoke-test.sh
```

Check expected maps/strategies, open several uploaded asset URLs, and confirm admin moderation over SSH before reopening the site. On a new VPS, update the Tunnel connector or DNS configuration and confirm HTTPS. Move the environment file securely; it is not included in backups.

## Rollback

Application rollback and data rollback are separate:

- **Application only:** record the current revision, check out a known-good commit with `git switch --detach COMMIT_SHA`, then rebuild with the normal Compose command and run smoke checks. Keep the current data if it remains compatible. Return to the deployment branch before the next `git pull --ff-only`.
- **Application and data:** use this only when the new revision changed or damaged data, or the old application cannot use the current schema/media. Check out the known-good application and follow the full restore procedure with its matching backup. Restoring an older database can discard newer strategies and submissions.

Do not routinely restore data for a failed frontend or container build.

## Troubleshooting

- **Backend exits with an admin-key error:** set a random value of at least 32 characters and recreate the backend. Do not reuse the development key.
- **SQLite/media permission denied:** inspect `docker compose ... logs backend` and host ownership. Set the data tree to UID/GID 1654 with `sudo chown -R 1654:1654 /srv/mapify/data`; keep the container non-root.
- **All submissions share one rate limit or forwarded headers are ignored:** confirm Caddy has `MAPIFY_GATEWAY_IP`, the backend trusts that exact address, and requests pass through Caddy. Keep the backend private.
- **Admin CORS error:** keep the SSH tunnel open, use `http://localhost:5000` in the local panel, and set `CORS_ADMIN_ORIGIN` to the exact panel origin.
- **Tunnel is disconnected:** inspect `cloudflared` logs, the token, outbound network access, and the `http://gateway:80` public-hostname service setting.
- **API route returns HTML or assets fail:** run `smoke-test.sh`, inspect Caddy logs, and rebuild the gateway so its static output matches the checkout.
- **Updates are not visible:** check `index.html` and `sw.js` return `Cache-Control: no-cache`, then reload the PWA. Hashed assets are intentionally cached for one year.
- **Disk pressure:** inspect `df -h`, `docker system df`, backup retention, media size, and rotated container logs. Do not delete the live database or media to free space.
- **Service did not recover after reboot:** verify Docker is enabled with `sudo systemctl enable --now docker`, then inspect `restart` status and logs with `docker compose ... ps` and `logs`.

## Production acceptance checklist

- [ ] Public HTTPS opens the intended Cloudflare domain.
- [ ] Library, strategy, and constructor deep links load directly and after refresh.
- [ ] A constructor submission reaches pending moderation.
- [ ] Admin moderation works through the SSH tunnel with no public admin service.
- [ ] An approved public sketch displays correctly with its layout and icons.
- [ ] Compiled JavaScript, CSS, images, fonts, and service-worker assets load.
- [ ] PWA installation and an update/reload work on supported browsers.
- [ ] Submission limits are separate for different client IPs and forged direct headers do not bypass them.
- [ ] Oversized public submissions return 413 and excessive relation IDs return a validation error.
- [ ] Cloudflare Tunnel preserves the original HTTPS protocol through Caddy to the backend.
- [ ] All selected services recover after a VPS reboot.
- [ ] Backup creation produces a private archive containing SQLite and all media.
- [ ] A test restore on empty temporary/server storage passes API and asset verification.
- [ ] Disk space, Docker disk usage, logs, and log rotation have been checked.
