#!/usr/bin/env bash
# PROTOTYPE, wipe me. Does a Chromium with only this authority added accept the app's address?
# Uses a throwaway home folder, so nothing already trusted on this computer is involved.
#   ./check-trust.sh <ca.crt> <url>
set -uo pipefail
ca=$(realpath "$1")
home=$(mktemp -d "$(dirname "$(realpath "$0")")/trust-home.XXXXXX")
trap 'rm -rf "$home"' EXIT
for db in "$home/.pki/nssdb" "$home/data/pki/nssdb"; do
  mkdir -p "$db"
  certutil -d "sql:$db" -N --empty-password
  "$(dirname "$0")/trust-cert.sh" "$ca" "$db"
done
# Flatpak resets XDG_DATA_HOME, so both folders are set inside the sandbox.
out=$(timeout 40 flatpak run --filesystem="$home" --command=sh com.google.Chrome -c \
  'export HOME="$1" XDG_DATA_HOME="$1/data"
   exec /app/bin/chrome --headless=new --disable-gpu --disable-background-networking --user-data-dir="$1/profile" --dump-dom "$2"' \
  sh "$home" "$2" 2>&1)
status=$?
grep -oE 'net::ERR_[A-Z_]+' <<<"$out" | sort -u
grep -oE '<pre[^<]*</pre>|\{"error"[^}]*\}' <<<"$out" | head -1
grep -q 'net::ERR_' <<<"$out" || echo "no certificate error (exit $status)"
