#!/usr/bin/env bash
# Validate the UPM package under Packages/com.konnta0.unimetry.
set -euo pipefail

repo_root="$(CDPATH= cd -- "$(dirname "$0")/../.." && pwd)"
cd "$repo_root"

pkg="Packages/com.konnta0.unimetry"
if [[ ! -f "$pkg/package.json" ]]; then
  echo "Missing $pkg/package.json" >&2
  exit 1
fi

package_name="$(jq -er '.name' "$pkg/package.json")"
package_version="$(jq -er '.version' "$pkg/package.json")"
unity_version="$(jq -er '.unity' "$pkg/package.json")"

if [[ "$package_name" != "com.konnta0.unimetry" ]]; then
  echo "Unexpected package name: $package_name" >&2
  exit 1
fi

if [[ ! "$package_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+([+-][0-9A-Za-z.-]+)?$ ]]; then
  echo "Invalid package version: $package_version" >&2
  exit 1
fi

if [[ ! "$unity_version" =~ ^[0-9]{4}\.[0-9]+$ ]]; then
  echo "Invalid minimum Unity version: $unity_version" >&2
  exit 1
fi

grep -Fq "Current scope (v$package_version)" README.md
grep -Fq "現状のスコープ (v$package_version)" README.ja.md

scope_version_count="$(grep -Fc "version\\\":\\\"$package_version" "$pkg/Runtime/Internal/OtlpJsonWriter.cs")"
if [[ "$scope_version_count" -ne 3 ]]; then
  echo "Expected three OTLP scope version entries for $package_version, found $scope_version_count" >&2
  exit 1
fi

grep -Fq "[\"telemetry.sdk.version\"] = \"$package_version\"" "$pkg/Runtime/Internal/ResourceSnapshot.cs"

missing_meta=0
while IFS= read -r asset; do
  if [[ "$asset" == *.meta ]]; then
    continue
  fi

  if [[ ! -f "$asset.meta" ]]; then
    echo "Missing Unity meta file: $asset.meta" >&2
    missing_meta=1
  fi
done < <(git ls-files --cached --others --exclude-standard \
  "$pkg/Runtime" "$pkg/Editor" "$pkg/Plugins" | sort -u)

if [[ "$missing_meta" -ne 0 ]]; then
  exit 1
fi

duplicate_guids="$(git ls-files --cached --others --exclude-standard -z -- "$pkg" \
  | tr '\0' '\n' | grep '\.meta$' | tr '\n' '\0' \
  | xargs -0 awk '/^guid: / { print $2 }' | sort | uniq -d)"
if [[ -n "$duplicate_guids" ]]; then
  echo "Duplicate Unity meta GUIDs:" >&2
  echo "$duplicate_guids" >&2
  exit 1
fi

if [[ ! -x native/core/package-plugins.sh ]]; then
  echo "Missing executable native/core/package-plugins.sh" >&2
  exit 1
fi

# Required sole-Native shipping plugins (multi-OS).
required=(
  "$pkg/Plugins/macOS/libunimetry_core.dylib"
  "$pkg/Plugins/Windows/unimetry_core.dll"
  "$pkg/Plugins/Android/libs/arm64-v8a/libunimetry_core.so"
  "$pkg/Plugins/Android/libs/armeabi-v7a/libunimetry_core.so"
  "$pkg/Plugins/Android/libs/x86_64/libunimetry_core.so"
  "$pkg/Plugins/iOS/libunimetry_core.a"
)

echo "Packaged unimetry_core plugin sizes:"
missing_plugin=0
for plugin in "${required[@]}"; do
  if [[ ! -f "$plugin" ]]; then
    echo "  MISSING $plugin" >&2
    missing_plugin=1
    continue
  fi
  bytes="$(wc -c <"$plugin" | tr -d ' ')"
  if [[ "$bytes" -le 0 ]]; then
    echo "  EMPTY $plugin" >&2
    missing_plugin=1
    continue
  fi
  printf '  %10s  %s\n' "$bytes" "$plugin"
done

if [[ "$missing_plugin" -ne 0 ]]; then
  echo "Required unimetry_core plugins are missing. Run native/core/package-plugins.sh --build/--cross" >&2
  exit 1
fi

python3 native/core/platform/validate-windows.py \
  "$pkg/Plugins/Windows/unimetry_core.dll" \
  --meta "$pkg/Plugins/Windows/unimetry_core.dll.meta"

# Repo root must not still look like a UPM package (avoid double installs).
if [[ -f package.json ]]; then
  echo "Root package.json must not exist after the Packages/ split" >&2
  exit 1
fi

echo "Validated $package_name $package_version (Unity $unity_version) at $pkg."
