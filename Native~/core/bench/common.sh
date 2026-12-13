#!/bin/sh
# Shared settings for the native-core benchmark scripts. Source this file.
bench_dir=$(CDPATH= cd -- "$(dirname "$0")" && pwd)
repo_root=$(CDPATH= cd -- "$bench_dir/../../.." && pwd)
project="$repo_root/samples~/UnitySample"
unity_version="${UNITY_VERSION:-2021.3.12f1}"
unity="${UNITY:-/Applications/Unity/Hub/Editor/$unity_version/Unity.app/Contents/MacOS/Unity}"
results_root="$bench_dir/../results"
