#!/usr/bin/env bash
# PROTOTYPE - throwaway. Stop and kill the app through Compose during each kind of work.
# Usage: ./guard.sh compose ./compose.sh      (URL comes from run/url.env)
set -u
cd "$(dirname "$0")"
. run/url.env; export URL
c() { podman compose -p cancelproto "$@" 2>/dev/null; }
logs() { podman logs "$id" 2>&1 | sed -E 's/(watch\?v=|\[youtube\] )[A-Za-z0-9_-]{11}/\1<id>/g'; }
now() { date +%s.%N; }
wait_for() { for _ in $(seq 600); do logs | grep -q "$1" && return; sleep 0.1; done; echo "never saw: $1"; }
files() { find run/work -type f -printf '%f %s; '; echo; }

# scenario <name> <job> <line to wait for> <seconds more> <stop|kill> [keep files]
scenario() {
  echo; echo "=== $1"
  [ "${6:-}" = keep ] || rm -rf run/work/*
  export JOB=$2
  c up -d --force-recreate
  id=$(c ps -aq api)
  wait_for "$3"; sleep "$4"
  t=$(now)
  if [ "$5" = none ]; then timeout 300 podman wait "$id" >/dev/null
  else c "$5" api >/dev/null; fi
  echo "$5 returned after $(echo "$(now) - $t" | bc) s, exit code $(podman inspect -f '{{.State.ExitCode}}' "$id")"
  logs
  echo "files left: $(files)"
  c down >/dev/null
}

scenario "stop while decoding"                  transcribe "transcribe start" 1   stop
scenario "stop during preparation (no segment)" transcribe "decoded"          3   stop
scenario "stop mid transcription"               transcribe "at 00:"           5   stop
scenario "kill mid transcription"               transcribe "at 00:"           5   kill
scenario "start again after the kill"           transcribe "transcribe start" 1   stop keep

export RATE=200K
scenario "stop mid download"                    download   "download start"   14  stop
export RATE=0
scenario "resume after the stop"                download   "download start"   1   none keep
sha256sum run/work/audio.* | cut -c1-16 > run/results/resumed.sha
export RATE=200K
scenario "kill mid download"                    download   "download start"   14  kill
export RATE=0
scenario "resume after the kill"                download   "download start"   1   none keep
sha256sum run/work/audio.* | cut -c1-16 > run/results/resumed2.sha
scenario "clean download, to compare"           download   "download start"   1   none
echo "sha256: after stop $(cat run/results/resumed.sha), after kill $(cat run/results/resumed2.sha), clean $(sha256sum run/work/audio.* | cut -c1-16)"
ffmpeg -v error -i run/work/audio.* -f null - && echo "clean file decodes without errors"
rm -rf run/work/*
