#!/usr/bin/env bash
# PROTOTYPE - throwaway. Stop during the preparation of a 9.5 hour recording.
# Usage: AFTER=<seconds after decoding> ./guard.sh compose-long ./compose-long.sh
cd "$(dirname "$0")"
c() { podman compose -p cancelproto "$@" 2>/dev/null; }
rm -rf run/work/*
export MEDIADIR=media8 JOB=transcribe
c up -d --force-recreate
id=$(c ps -aq api)
for _ in $(seq 600); do podman logs $id 2>&1 | grep -q decoded && break; sleep 0.1; done
sleep ${AFTER:-10}
t=$(date +%s.%N)
c stop api >/dev/null
echo "stop returned after $(echo "$(date +%s.%N) - $t" | bc) s, exit code $(podman inspect -f '{{.State.ExitCode}}' $id)"
podman logs $id 2>&1
echo "files left: $(find run/work -type f -printf '%f %s; ')"
c down >/dev/null
rm -rf run/work/*
