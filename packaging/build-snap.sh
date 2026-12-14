#!/bin/sh
# Builds the snap for the host architecture; needs snapcraft and the .NET SDK.
# Usage: packaging/build-snap.sh [amd64|arm64] [version]
set -eu
cd "$(dirname "$0")/.."
arch="${1:-amd64}"
version="${2:-0.1.0}"
case "$arch" in
  amd64) rid=linux-x64 ;;
  arm64) rid=linux-arm64 ;;
  *) echo "unknown architecture: $arch" >&2; exit 2 ;;
esac
rm -rf build/snap-app
dotnet publish src/Uploader -c Release -r "$rid" --self-contained true \
  -p:DebugType=none -p:Version="$version" -o build/snap-app
sed -i "s/^version: .*/version: \"$version\"/" snap/snapcraft.yaml
sudo snapcraft pack --destructive-mode --output "build/commons-diversified-uploader_${arch}.snap"
