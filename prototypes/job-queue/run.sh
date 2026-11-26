#!/usr/bin/env bash
# PROTOTYPE: throwaway. ./run.sh all | order long crash crash3 shutdown blocking fail note http pause-naive pause-patient pause-long steal
# Needs only Podman and the .NET 11 SDK. No GPU. Logs land in out/<scenario>/.
cd "$(dirname "$0")"
PG=videomatic-proto-queue-pg
APP=Host/bin/Release/net11.0/Host.dll

up() {
  podman container exists $PG || podman run -d --name $PG -e POSTGRES_PASSWORD=prototype -p 127.0.0.1:55433:5432 docker.io/library/postgres:18.6 >/dev/null
  podman unpause $PG >/dev/null 2>&1; podman start $PG >/dev/null
  until podman exec $PG pg_isready -h 127.0.0.1 -q; do sleep 1; done
}
q()     { podman exec $PG psql -U postgres -d "$DB" -Atc "$1" 2>/dev/null; }
app()   { dotnet $APP "$@" 2>&1; }
start() { dotnet $APP work >>"$OUT/log.txt" 2>&1 & W=$!; }
stop()  { local t=$SECONDS; kill -TERM $W; wait $W; echo "worker stopped in $((SECONDS-t))s"; }
crash() { kill -9 $W; wait $W 2>/dev/null; echo "worker killed (-9)"; }
until_sql() { # sql wanted seconds
  local end=$((SECONDS+$3))
  until [ "$(q "$1")" = "$2" ]; do ((SECONDS>end)) && { echo "TIMEOUT waiting for: $1 = $2"; return 1; }; sleep 1; done
}
settled() { until_sql "select count(*) from videos where \"State\"='Importing'" 0 "$1"; }
transcribing() { until_sql "select count(*) from runs where \"Command\"='TranscribeVideo' and \"Attempt\"=$1 and \"Ended\" is null" 1 "${2:-120}"; }
show()  { app show; }

order() {
  for v in a b c; do app submit $v download=8 transcribe=12; done; start; settled 150; show
  echo "-- traces (one per import expected)"
  cut -f1 "$OUT/spans.tsv" | sort | uniq -c
  echo "-- root spans (only submit expected)"
  awk -F'\t' '$2=="root"{print $3": "$4}' "$OUT/spans.tsv" | sort | uniq -c
  echo "-- wrappers seen"; grep -oE '(BEHAVIOR|PUBLISHER) wraps [A-Za-z]+' "$OUT/log.txt" | sort | uniq -c
  echo "-- deliver every event again, submit a again"
  app redeliver; app submit a; until_sql 'select count(*) from outbox where "DeliveredAt" is null' 0 30; sleep 3; show; stop
}
long() {
  app submit long download=2 transcribe=300 blocking=1; start; first=$W; transcribing 1
  start; echo "second worker process started alongside"; settled 400; show
  echo "renewals: $(grep -c 'lease renewed' "$OUT/log.txt")  lost: $(grep -c 'lease lost\|lost its lease' "$OUT/log.txt")"
  stop; W=$first; stop
}
crash_() {
  app submit k download=2 transcribe=90; start; transcribing 1; sleep 30; crash; t=$SECONDS; start
  transcribing 2 100; echo "picked up again $((SECONDS-t))s after the restart"; settled 200; show; stop
}
crash3() {
  app submit t download=2 transcribe=40
  for n in 1 2 3; do start; transcribing $n 150; sleep 5; crash; done
  start; settled 150; show; echo "-- person retries"; app retry t; settled 150; show
  echo "-- retry trace links to the earlier one"; awk -F'\t' '$5!=""{print $4" in "$1" links to "$5}' "$OUT/spans.tsv"; stop
}
shutdown_() {
  app submit s download=2 transcribe=40; start; transcribing 1; sleep 10; stop; show; start; settled 100; show; stop
}
blocking() {
  app submit b download=2 transcribe=60 blocking=1; start; transcribing 1; sleep 10; stop; show; start; settled 200; show; stop
}
fail() {
  app submit twice download=1 transcribe=2 fail=2; app submit always download=1 transcribe=2 fail=99; app submit private download=1 transcribe=2 permanent=1
  start; settled 150; show; stop
}
note() {
  app submit n download=2 transcribe=5; CRASH_AT=after-note start; wait $W; echo "worker died after writing the note"; show
  start; settled 150; show; echo "transcript headings in the note: $(grep -c '## Transcript' "$OUT/notes/n.md")"; stop
}
http() { app http; }
pause_() { # transcribe-seconds
  app submit p download=2 transcribe=$1; start; transcribing 1; sleep 20
  podman pause $PG >/dev/null; echo "database paused"; sleep 90; podman unpause $PG >/dev/null; echo "database resumed"
  settled 400; show; echo "worker alive: $(kill -0 $W && echo yes || echo NO)"; stop
  grep -E 'cannot save|renewal failed|check failed|JOB|lease' "$OUT/log.txt" | grep -v 'lease renewed' | cut -c1-220
}
# A frozen worker loses its job to a second one, then wakes up and must not save.
steal() {
  app submit f download=2 transcribe=100; start; first=$W; transcribing 1; sleep 5
  start; kill -STOP $first; echo "first worker frozen"; transcribing 2 100 ; sleep 5; kill -CONT $first; echo "first worker resumed"
  settled 250; sleep 5; show; grep -E 'lease lost|lost its lease|taking it over' "$OUT/log.txt" | cut -c1-200
  stop; W=$first; stop
}
pause-naive()   { pause_ 40; }
pause-patient() { export SAVE=patient; pause_ 40; }
pause-long()    { pause_ 200; }

one() {
  export DB="q_${1//-/_}" OUT="out/$1"; rm -rf "$OUT"; mkdir -p "$OUT"
  [ "$1" = http ] || app reset
  case $1 in crash) crash_;; shutdown) shutdown_;; *) "$1";; esac >"$OUT/result.txt" 2>&1
  echo "done: $1 (out/$1/result.txt)"
}

dotnet build Host -c Release -v q >/dev/null || exit 1
up
if [ "$1" = all ]; then
  for s in order long crash crash3 shutdown blocking fail note http; do one $s & sleep 2; done; wait
  # These freeze the database for everyone, so they run alone.
  for s in pause-naive pause-patient pause-long steal; do (one $s); done
else
  for s in "$@"; do (one $s); done
fi
