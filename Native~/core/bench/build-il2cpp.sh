#!/bin/sh
# Builds the macOS arm64 IL2CPP benchmark player.
#   build-il2cpp.sh            Release player   -> /tmp/unimetry-il2cpp/UnitySample.app
#   build-il2cpp.sh --development  Development  -> /tmp/unimetry-il2cpp-dev/UnitySample.app
# Needs the Mac IL2CPP module and the dylib from Native~/core/build.sh.
#
# Known problem on macOS 26 SDKs with Unity 2021.3: IL2CPP's bundled zlib defines
# fdopen() as NULL on Apple targets and breaks stdio.h. If the build stops in zlib,
# apply the one-line workaround described in Native~/core/BENCHMARKS.md for the duration
# of the build only. This script never edits the Unity installation.
set -eu
. "$(dirname "$0")/common.sh"
extra=""
if [ "${1:-}" = "--development" ]; then
  extra="-nativeCoreDevelopment"
fi
settings="$project/ProjectSettings/ProjectSettings.asset"
backup=$(mktemp)
cp "$settings" "$backup"
log=$(mktemp -t unimetry-il2cpp-build)
set +e
"$unity" -batchmode -nographics -projectPath "$project" \
  -executeMethod Unimetry.NativeCore.EditorTools.NativeCoreIl2CppBuild.Build $extra -logFile "$log"
code=$?
set -e
# The build leaves the scripting backend in ProjectSettings. Put the file back exactly as it was.
cp "$backup" "$settings"
rm -f "$backup"
if [ "$code" -ne 0 ]; then
  echo "build failed with exit code $code; log: $log" >&2
  exit "$code"
fi
rm -f "$log"
echo "build done"
