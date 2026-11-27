#!/usr/bin/env bash
# PROTOTYPE - throwaway. The app run directly on the machine (as while debugging), then killed. No GPU.
cd "$(dirname "$0")"
. run/url.env; export URL
export WORKDIR=$PWD/run/host MEDIA=$PWD/run/media
app="dotnet Probe/bin/Release/net11.0/Probe.dll"
hide() { sed -E 's/(watch\?v=|\[youtube\] )[A-Za-z0-9_-]{11}/\1<id>/g'; }
tools() { ps -eo pid,ppid,stat,comm,args | awk '$4=="yt-dlp"||$4=="ffmpeg"||/\/yt-dlp /' | grep -v awk | awk '{print $1":"$4":parent "$2}' | tr '\n' ' '; }
files() { find run/host -type f -printf '%f %s; ' 2>/dev/null; }

echo "=== graceful stop (SIGTERM) during download"
rm -rf run/host
JOB=download RATE=200K $app serve > run/results/host-term.log 2>&1 & pid=$!
sleep 14; kill -TERM $pid; wait $pid; echo "exit $?"; hide < run/results/host-term.log; echo "tools: $(tools)"

echo; echo "=== kill -9 during download"
rm -rf run/host
JOB=download RATE=200K $app serve > run/results/host-kill.log 2>&1 & pid=$!
sleep 14; kill -9 $pid; wait $pid 2>/dev/null
echo "just after:  tools: $(tools)| files: $(files)"
sleep 10
echo "10 s later:  tools: $(tools)| files: $(files)"

echo; echo "=== a second download into the same folder while the orphan still runs"
timeout 200 $app download 0 0 2>&1 | hide | grep -v '  others'
echo "straight after: tools: $(tools)| files: $(files)"
for _ in $(seq 120); do [ -z "$(tools)" ] && break; sleep 1; done
echo "when all done: tools: $(tools)| files: $(files)"
for f in run/host/audio.webm; do [ -f $f ] && { sha256sum $f | cut -c1-16; ffprobe -v error -show_entries format=duration -of csv=p=0 $f; ffmpeg -v error -i $f -f null - 2>&1 | head -5; }; done

echo; echo "=== kill -9 during decoding"
rm -rf run/host
JOB=transcribe MEDIA=$PWD/run/media8 $app serve > run/results/host-decode.log 2>&1 & pid=$!
sleep 2; kill -9 $pid; wait $pid 2>/dev/null
echo "just after: tools: $(tools)| files: $(files)"
for _ in $(seq 120); do [ -z "$(tools)" ] && break; sleep 1; done
echo "when ffmpeg ends: files: $(files)"
rm -rf run/host
