#!/bin/sh
set -eu

# Isolated C# build + execution entrypoint inside the Docker sandbox.
# Expects user + harness .cs files mounted in /workspace and writes build output to /tmp/out.
TIMEOUT_SECONDS="${DEVEX_TIMEOUT_SECONDS:-5}"
COMPILE_TIMEOUT_SECONDS="${DEVEX_COMPILE_TIMEOUT_SECONDS:-20}"

mkdir -p /tmp/build /tmp/out
cp /opt/runner/RunnerTemplate.csproj /tmp/build/Runner.csproj
cp -r /workspace/* /tmp/build/

# Restore using local SDK packs only (container runs with --network=none).
timeout -s KILL "$COMPILE_TIMEOUT_SECONDS" dotnet build /tmp/build/Runner.csproj \
  -c Release \
  -o /tmp/out \
  --nologo \
  --no-restore \
  -p:RestoreIgnoreFailedSources=true \
  -v quiet

BUILD_EXIT=$?
if [ "$BUILD_EXIT" -ne 0 ]; then
  exit "$BUILD_EXIT"
fi

echo "===DEVEX_RUN_START==="
timeout -s KILL "$TIMEOUT_SECONDS" dotnet /tmp/out/Runner.dll
exit $?
