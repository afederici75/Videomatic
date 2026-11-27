#!/usr/bin/env bash
# PROTOTYPE, wipe me. Marks an authority as trusted in a certificate folder an app reads.
# NSS 3.133 on this computer writes trust records that older apps (Obsidian has NSS 3.112) ignore,
# so the record is written by the older certutil in the proto-nss-tools image.
#   ./trust-cert.sh <ca.crt> <nssdb folder>...
set -euo pipefail
here=$(dirname "$(realpath "$0")")
ca=$(realpath "$1")
shift
podman image exists proto-nss-tools ||
  podman build -q -t proto-nss-tools -f "$here/nss-tools.Containerfile" "$here"
for db in "$@"; do
  podman run --rm --network=none --security-opt label=disable \
    -v "$(realpath "$db"):/db" -v "$ca:/ca.crt:ro" proto-nss-tools \
    certutil -d sql:/db -A -t "C,," -n videomatic-prototype -i /ca.crt
done
