#!/usr/bin/env bash
# PROTOTYPE - throwaway. Two follow-ups on the machine itself: overlapping writers, and tying children to the app.
cd "$(dirname "$0")"
. run/url.env; export URL
export WORKDIR=$PWD/run/host MEDIA=$PWD/run/media
app="dotnet Probe/bin/Release/net11.0/Probe.dll"
hide() { sed -E 's/(watch\?v=|\[youtube\] )[A-Za-z0-9_-]{11}/\1<id>/g'; }
tools() { ps -eo pid,ppid,stat,comm,args | awk '$4=="yt-dlp"||$4=="ffmpeg"||/\/yt-dlp /' | grep -v awk | awk '{print $1":"$4":parent "$2}' | tr '\n' ' '; }
files() { find run/host -type f -printf '%f %s; ' 2>/dev/null; }
check() { for f in run/host/audio.webm; do [ -f $f ] && { echo "sha256 $(sha256sum $f | cut -c1-16) (clean bcb62beedb2c7ec2), $(stat -c %s $f) bytes"; echo "decode errors: $(ffmpeg -v error -i $f -f null - 2>&1 | wc -l) lines"; }; done; }

echo "=== orphan that was itself resuming (appending), then a second download beside it"
rm -rf run/host
timeout 60 $app download 12 200K >/dev/null 2>&1
echo "partial: $(files)"
JOB=download RATE=200K $app serve > run/results/host-append.log 2>&1 & pid=$!
sleep 14; kill -9 $pid; wait $pid 2>/dev/null
echo "orphan: $(tools)| $(files)"
timeout 200 $app download 0 0 2>&1 | hide | grep -v '  others'
echo "straight after:"; check
for _ in $(seq 150); do [ -z "$(tools)" ] && break; sleep 1; done
echo "when all done: $(files)"; check

echo; echo "=== TIE=1: run to the end"
rm -rf run/host
TIE=1 timeout 200 $app download 0 200K 2>&1 | hide | grep -v '  others'; check

echo; echo "=== TIE=1: kill -9 during download"
rm -rf run/host
TIE=1 JOB=download RATE=200K $app serve > run/results/host-tie.log 2>&1 & pid=$!
sleep 14; echo "before: $(tools)"; kill -9 $pid; wait $pid 2>/dev/null; sleep 1
echo "after: tools: $(tools)| $(files)"

echo; echo "=== TIE=1: kill -9 during decoding"
rm -rf run/host
TIE=1 JOB=transcribe MEDIA=$PWD/run/media8 $app serve > run/results/host-tie2.log 2>&1 & pid=$!
sleep 2; echo "before: $(tools)"; kill -9 $pid; wait $pid 2>/dev/null; sleep 1
echo "after: tools: $(tools)| $(files)"
rm -rf run/host
