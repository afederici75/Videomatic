#!/usr/bin/env bash
# PROTOTYPE - throwaway. One Whisper run on the GPU, stopped if video memory runs low.
# Usage: ./bench.sh <file in run/bench> <cuda|vulkan> <beam, 0 = greedy>
set -u
cd "$(dirname "$0")"
audio=$1 runtime=$2 beam=$3 image=localhost/proto-probe:latest
out=run/results; mkdir -p $out run/bench
tag=${audio%.*}-$runtime-$beam
used() { nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits; }
free_mib() { nvidia-smi --query-gpu=memory.free --format=csv,noheader,nounits; }

before=$(used)
if [ "$before" -gt 1500 ]; then echo "STOP: $before MiB already in use"; exit 2; fi
if pgrep -x qemu-system-x86 >/dev/null; then echo "STOP: a virtual machine is running"; exit 2; fi

echo "time,used_mib,free_mib,temp_c,power_w" > $out/$tag.csv
podman run --rm --name proto-bench --security-opt label=disable --device nvidia.com/gpu=all \
  -v "$PWD/run/bench:/media" -v "$PWD/$out:/out" $image \
  bench /media/$audio $runtime /media/models $beam /out/$tag.txt > $out/$tag.log 2>&1 &
run=$!
start=$SECONDS
while kill -0 $run 2>/dev/null; do
  line=$(nvidia-smi --query-gpu=timestamp,memory.used,memory.free,temperature.gpu,power.draw --format=csv,noheader,nounits)
  echo "$line" >> $out/$tag.csv; sync $out/$tag.csv
  if [ "$(free_mib)" -lt 3072 ]; then echo "STOP: under 3 GiB free"; podman kill proto-bench >/dev/null; break; fi
  if [ $((SECONDS - start)) -gt 600 ]; then echo "STOP: over 10 minutes"; podman kill proto-bench >/dev/null; break; fi
  sleep 0.5
done
wait $run; code=$?
grep '^{"requested"' $out/$tag.log > $out/$tag.json
awk -F', *' -v b=$before 'NR>1{if($2>m)m=$2; if($4>t)t=$4; if($5>p)p=$5} END{printf "exit '$code' | MiB before %d peak %d | max %d C %.0f W\n", b, m, t, p}' $out/$tag.csv
python3 -I -c 'import json,sys
d=json.load(open(sys.argv[1])); d.pop("native"); print(d)' $out/$tag.json 2>/dev/null || tail -5 $out/$tag.log
