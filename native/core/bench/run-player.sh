#!/bin/sh
# Runs the built IL2CPP player N times and saves the raw text per run.
#   run-player.sh <runs> <label> [--development]
# BENCH_MODE=phase2|phase5|scenarios|memory|all picks what the player runs (default all).
# Output: native/core/results/<label>/<kind>-run-<k>.txt and <kind>-summary.md
# kind is il2cpp-release or il2cpp-development.
set -eu
. "$(dirname "$0")/common.sh"
runs="${1:-5}"
label="${2:-$(date +%Y%m%d)-il2cpp}"
kind="il2cpp-release"
app="/tmp/unimetry-il2cpp/UnitySample.app"
if [ "${3:-}" = "--development" ]; then
  kind="il2cpp-development"
  app="/tmp/unimetry-il2cpp-dev/UnitySample.app"
fi
# APP overrides the player to run (used to compare two builds of the same benchmark).
app="${APP:-$app}"
out="$results_root/$label"
mkdir -p "$out"
if [ ! -x "$app/Contents/MacOS/UnitySample" ]; then
  echo "player not found: $app (run build-il2cpp.sh first)" >&2
  exit 1
fi
k=1
while [ "$k" -le "$runs" ]; do
  set +e
  "$app/Contents/MacOS/UnitySample" -batchmode -nographics -logFile /dev/null \
    --bench-mode "${BENCH_MODE:-all}" --bench-out "$out/$kind-run-$k.txt" > /dev/null 2>&1
  code=$?
  set -e
  if [ -f "$out/$kind-run-$k.txt" ]; then
    python3 "$bench_dir/bench_tool.py" sanitize "$out/$kind-run-$k.txt"
  fi
  if [ "$code" -ne 0 ]; then
    echo "run $k failed with exit code $code" >&2
    exit "$code"
  fi
  echo "run $k done"
  k=$((k + 1))
done
title="IL2CPP Release"
if [ "$kind" = "il2cpp-development" ]; then
  title="IL2CPP Development"
fi
python3 "$bench_dir/bench_tool.py" summarize "$title" "$out/$kind"-run-*.txt > "$out/$kind-summary.md"
echo "wrote $out/$kind-summary.md"
