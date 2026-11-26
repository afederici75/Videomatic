# PROTOTYPE: can Aspire run our setup?

Throwaway. Checked on 2026-11-26: .NET 11, Aspire 17.0.0, rootless Podman 5.8.9, SELinux enforcing.

## Run

Set `Parameters__db-password`, then from this folder:

- Development: `aspire run --apphost AppHost` (add `-- --Probe:Api=project` to run the API on the host)
- Compose: `ASPIRE_CONTAINER_RUNTIME=podman aspire deploy --apphost AppHost -o aspire-output`

Only the scratch folders in `run/` are mounted. Nothing here gives a container the GPU.

## Passed

| Check | Development | Compose |
|---|---|---|
| API in a container, vault and media mounted | yes | yes |
| Files written to the vault owned by the host user | yes | yes |
| PostgreSQL on its own volume, data kept across restarts | yes | yes |
| PostgreSQL reachable from the host (127.0.0.1:15432) | yes | yes |
| Traces in the dashboard | yes | yes (login token) |
| LM Studio model list from the container | yes | yes |
| Settings file change noticed (edit in place and replace) | yes | file read; change not tried |
| Environment variable overrides the settings file | yes | not tried |
| Caddy with a DNS plugin, HTTPS to the API, API not published | not in this mode | yes, with `tls internal` |

The API also ran on the host in development (health and database checked).

## Needed to make it work

- `--security-opt label=disable` for the mounts (and, from an earlier check, for the GPU).
- The container runs as root, which rootless Podman maps to the host user. The image's app user could not write without `keep-id`.
- The health endpoint is mapped only in Development by default; the container runs as Production.
- Compose: set `POSTGRES_DB`. The database is created for us only in development.
- Compose: the dashboard image defaults to a nightly one; name the release image with its registry.
- Compose: publish the database port by hand and set restart policies.
- `AddProject` is obsolete; use `AddDotnetProject`.

## Limits found

- Rootless Podman cannot publish port 443 while `net.ipv4.ip_unprivileged_port_start` is 1024.
- `host.containers.internal` does not resolve on the host, so an API run on the host needs another model server address.
- Compose waits only for the database to start, not to be ready.
- The Compose dashboard is published on every network interface.
- Start at boot is off: `podman-restart.service` is disabled and lingering is off.

## Not checked

- GPU: passthrough in Compose, and the choice of Whisper library.
- A real certificate by DNS challenge (needs a domain and the DNS provider's token).
- The real vault open in desktop Obsidian.
- Access from a second device.
- Start after a reboot.
