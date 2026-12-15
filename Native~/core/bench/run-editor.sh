#!/bin/sh
# Runs the Editor Mono benchmarks N times and saves the raw text per run.
#   run-editor.sh <runs> <label>
# Output: Native~/core/results/<label>/editor-run-<k>.txt and editor-summary.md
# TESTS overrides the semicolon-separated test filter.
# Needs the dylib from Native~/core/build.sh. Close any other Unity that has the sample open.
set -eu
. "$(dirname "$0")/common.sh"
runs="${1:-5}"
label="${2:-$(date +%Y%m%d)-editor}"
out="$results_root/$label"
mkdir -p "$out"
tests="${TESTS:-NativeCore_RecordsCounterAndSpanWithoutManagedAllocation;NativeCore_ScenarioBenchmark;NativeCore_Phase2Benchmark}"
k=1
while [ "$k" -le "$runs" ]; do
  xml="$out/editor-run-$k.xml"
  set +e
  "$unity" -batchmode -nographics -projectPath "$project" -runTests -testPlatform EditMode \
    -assemblyNames Unimetry.Tests.Editor -testFilter "$tests" \
    -testResults "$xml" -logFile "$out/editor-run-$k.log"
  code=$?
  set -e
  if [ "$code" -ne 0 ]; then
    echo "run $k failed with exit code $code; see $out/editor-run-$k.log" >&2
    exit "$code"
  fi
  python3 "$bench_dir/bench_tool.py" extract "$xml" > "$out/editor-run-$k.txt"
  rm -f "$xml" "$out/editor-run-$k.log"
  echo "run $k done"
  k=$((k + 1))
done
python3 "$bench_dir/bench_tool.py" summarize "Editor Mono" "$out"/editor-run-*.txt > "$out/editor-summary.md"
echo "wrote $out/editor-summary.md"
