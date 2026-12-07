#!/usr/bin/env bash
#
# Builds a Native AOT binary of TUITorrent for Linux inside a Docker container.
#
# The build runs on Debian 13 (trixie), so the binary links against glibc 2.41 and
# runs on Debian 13 and any distro with the same or a newer glibc. The official
# .NET SDK image is based on a newer Ubuntu whose glibc is too new for Debian 13.
#
# The result is a single native executable (~16 MB) that needs neither the .NET
# runtime nor libicu: it only depends on libc/libm.
#
# Usage (from anywhere, Docker required):
#   scripts/build-linux-aot.sh [rid] [output-dir]
#
#   rid          linux-x64 (default) or linux-arm64
#   output-dir   default: dist/<rid>-aot (relative to the repository root)
#
# On a machine with a different CPU architecture than the target (e.g. an Apple
# Silicon Mac building linux-x64), Docker emulates it: slower, but it works.

set -euo pipefail

RID="${1:-linux-x64}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_DIR="${2:-$REPO_ROOT/dist/$RID-aot}"
SDK_VERSION="11.0.100"
BASE_IMAGE="debian:trixie"

case "$RID" in
  linux-x64)   PLATFORM="linux/amd64" ;;
  linux-arm64) PLATFORM="linux/arm64" ;;
  *) echo "Unsupported RID '$RID' (use linux-x64 or linux-arm64)" >&2; exit 1 ;;
esac

command -v docker >/dev/null || { echo "Docker is required" >&2; exit 1; }

mkdir -p "$OUT_DIR"
OUT_DIR="$(cd "$OUT_DIR" && pwd)"

echo "Building $RID Native AOT on $BASE_IMAGE ($PLATFORM) -> $OUT_DIR"

# The repository is mounted read-only and copied inside the container, so the
# host's bin/ and obj/ folders are left untouched.
docker run --rm --platform "$PLATFORM" \
  -v "$REPO_ROOT":/src:ro \
  -v "$OUT_DIR":/out \
  -e RID="$RID" -e SDK_VERSION="$SDK_VERSION" \
  -e HOST_UID="$(id -u)" -e HOST_GID="$(id -g)" \
  "$BASE_IMAGE" bash -euo pipefail -c '
    apt-get update -qq >/dev/null
    apt-get install -y -qq --no-install-recommends \
      curl ca-certificates clang zlib1g-dev libicu76 git >/dev/null

    curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
    bash /tmp/dotnet-install.sh --version "$SDK_VERSION" --install-dir /opt/dotnet >/dev/null
    export PATH=/opt/dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

    echo "glibc $(ldd --version | head -1 | grep -oE "[0-9.]+$"), .NET SDK $(dotnet --version), $(clang --version | head -1)"

    # MinVer reads the version from git tags; the copied repo belongs to the host user.
    git config --global --add safe.directory "*"

    cp -r /src /work
    rm -rf /work/TUITorrent/bin /work/TUITorrent/obj
    cd /work

    dotnet publish TUITorrent -c Release -r "$RID" \
      -p:PublishAot=true -p:DebugType=none -o /out

    chown -R "$HOST_UID:$HOST_GID" /out
  '

echo
ls -lh "$OUT_DIR/tuitorrent"
