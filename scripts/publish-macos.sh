#!/usr/bin/env bash
# Build a self-contained Usage HUD.app and zip it under artifacts/.
# Usage: ./scripts/publish-macos.sh [osx-arm64|osx-x64 ...]
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
if [[ "$(uname -s)" != "Darwin" ]]; then
  echo "The Mac app has to be published on macOS." >&2
  exit 1
fi

if [[ "$#" -gt 0 ]]; then
  rids=("$@")
else
  case "$(uname -m)" in
    arm64) rids=(osx-arm64) ;;
    x86_64) rids=(osx-x64) ;;
    *)
      echo "Unsupported Mac architecture: $(uname -m)" >&2
      exit 1
      ;;
  esac
fi

mkdir -p "$root/artifacts"

for rid in "${rids[@]}"; do
  case "$rid" in
    osx-arm64) target="arm64-apple-macosx14.0" ;;
    osx-x64) target="x86_64-apple-macosx14.0" ;;
    *)
      echo "Unsupported runtime: $rid" >&2
      exit 1
      ;;
  esac

  stage="$(mktemp -d "${TMPDIR:-/tmp}/usagehud.XXXXXX")"
  app="$stage/Usage HUD.app"
  echo "Publishing $rid"
  dotnet publish "$root/src/Hud.Worker/Hud.Worker.csproj" \
    -c Release \
    -r "$rid" \
    --self-contained true \
    -o "$app/Contents/MacOS"
  make -C "$root/macos" app "APP=$app" "TARGET=$target"
  ditto -c -k --keepParent "$app" "$root/artifacts/UsageHUD-$rid.zip"
  rm -rf "$stage"
  echo "Wrote artifacts/UsageHUD-$rid.zip"
done
