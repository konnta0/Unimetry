#!/bin/sh
# Stages the optional ActivitySource comparison into the Unity sample, or removes it again.
#   activity-bench.sh fetch     Download System.Diagnostics.DiagnosticSource and Unsafe from NuGet (pinned, hash checked)
#   activity-bench.sh stage     Copy the scenarios, the asmdef and the DLLs into Assets/NativeCorePoC/ActivityBench
#   activity-bench.sh unstage   Remove them (and Unity's .meta files for them)
#
# Unity does not ship System.Diagnostics.DiagnosticSource. With the DLL in Assets, the managed Unimetry runtime
# finds System.Diagnostics.Activity and reads Activity.Current on every span, so the default sample does not
# contain it. Stage, build the player, unstage. Run the player with
#   BENCH_MODE=activity APP=<built player> bench/run-player.sh <runs> <label> [--development]
set -eu
. "$(dirname "$0")/common.sh"
source_dir="$project/ActivityBench~"
plugin_dir="$source_dir/Plugins"
target="$project/Assets/NativeCorePoC/ActivityBench"
diag_version="8.0.1"
diag_sha="989b1797b5cacdf19e7130eddd8ae51f0d79595d6020cbaf51910c1c3637cec9"
unsafe_version="6.0.0"
unsafe_sha="01748200f2400c742aa689f1f5101bd6298efdfd92c00c18f4fa473847235ba9"

fetch_one() {
  id="$1"; version="$2"; sha="$3"; dll="$4"
  [ -f "$plugin_dir/$dll" ] && return 0
  tmp=$(mktemp -d)
  curl -fsSL -o "$tmp/pkg.nupkg" "https://www.nuget.org/api/v2/package/$id/$version"
  unzip -q -o "$tmp/pkg.nupkg" "lib/netstandard2.0/$dll" -d "$tmp"
  actual=$(shasum -a 256 "$tmp/lib/netstandard2.0/$dll" | cut -d' ' -f1)
  if [ "$actual" != "$sha" ]; then
    echo "hash mismatch for $dll: $actual" >&2
    rm -rf "$tmp"
    exit 1
  fi
  mkdir -p "$plugin_dir"
  cp "$tmp/lib/netstandard2.0/$dll" "$plugin_dir/$dll"
  rm -rf "$tmp"
}

case "${1:-}" in
  fetch)
    fetch_one System.Diagnostics.DiagnosticSource "$diag_version" "$diag_sha" System.Diagnostics.DiagnosticSource.dll
    fetch_one System.Runtime.CompilerServices.Unsafe "$unsafe_version" "$unsafe_sha" System.Runtime.CompilerServices.Unsafe.dll
    echo "fetched into $plugin_dir"
    ;;
  stage)
    sh "$0" fetch
    rm -rf "$target"
    mkdir -p "$target"
    cp "$source_dir/NativeCoreActivityScenarios.cs" "$source_dir/Unimetry.NativeCore.ActivityBench.asmdef" "$target/"
    cp "$plugin_dir/"*.dll "$target/"
    echo "staged into $target"
    ;;
  unstage)
    rm -rf "$target" "$target.meta"
    echo "removed $target"
    ;;
  *)
    echo "usage: $0 fetch|stage|unstage" >&2
    exit 2
    ;;
esac

# Typical sequence (Release player, 5 runs):
#   Native~/core/build.sh
#   Native~/core/bench/activity-bench.sh stage
#   # apply the temporary zutil.h patch if needed (see BENCHMARKS.md)
#   Native~/core/bench/build-il2cpp.sh
#   Native~/core/bench/build-il2cpp.sh --development
#   # restore zutil.h
#   Native~/core/bench/activity-bench.sh unstage
#   BENCH_MODE=activity APP=/tmp/unimetry-il2cpp/UnitySample.app \
#     Native~/core/bench/run-player.sh 5 activity-source
#   BENCH_MODE=activity APP=/tmp/unimetry-il2cpp-dev/UnitySample.app \
#     Native~/core/bench/run-player.sh 5 activity-source --development
