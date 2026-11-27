#!/usr/bin/env bash
# PROTOTYPE - throwaway. Runs a command while watching the card; kills the probe containers if memory runs low.
# Usage: ./guard.sh <log name> <command...>
set -u
cd "$(dirname "$0")"
log=run/results/$1.log csv=run/results/$1.csv; shift
used() { nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits; }
before=$(used)
if [ "$before" -gt 1500 ]; then echo "STOP: $before MiB already in use"; exit 2; fi
if pgrep -x qemu-system-x86 >/dev/null; then echo "STOP: a virtual machine is running"; exit 2; fi
stop() { podman ps -q --filter ancestor=localhost/proto-cancel:latest | xargs -r podman kill >/dev/null; }
echo "time,used_mib,free_mib,temp_c" > "$csv"
"$@" > "$log" 2>&1 &
run=$! start=$SECONDS
while kill -0 $run 2>/dev/null; do
  line=$(nvidia-smi --query-gpu=timestamp,memory.used,memory.free,temperature.gpu --format=csv,noheader,nounits)
  echo "$line" >> "$csv"; sync "$csv"
  free=$(echo "$line" | awk -F', *' '{print $3}')
  if [ "$free" -lt 3072 ]; then echo "STOP: under 3 GiB free" | tee -a "$log"; stop; break; fi
  if [ $((SECONDS - start)) -gt 600 ]; then echo "STOP: over 10 minutes" | tee -a "$log"; stop; break; fi
  sleep 0.5
done
wait $run; code=$?
cat "$log"
awk -F', *' -v b=$before -v c=$code 'NR>1{if($2>m)m=$2; if($4>t)t=$4} END{printf "exit %s | MiB before %d peak %d | max %d C\n", c, b, m, t}' "$csv"
echo "MiB now $(used)"
